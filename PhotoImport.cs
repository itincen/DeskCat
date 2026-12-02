using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PocketCat
{
    internal static class PhotoImport
    {
        public const string ImageFilter = "照片文件（PNG、JPG、BMP、GIF、TIFF）|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff";
        private const int CanvasSize = 640;
        private const int PreviewSourceLimit = 1440;
        private const int OrientationTag = 0x0112;
        private const int BackgroundTolerance = 44;

        public static Bitmap PickAndEdit(IWin32Window owner)
        {
            using (var picker = new OpenFileDialog())
            {
                picker.Title = "选择宠物照片";
                picker.Filter = ImageFilter;
                picker.CheckFileExists = true;
                return picker.ShowDialog(owner) == DialogResult.OK ? Edit(owner, picker.FileName) : null;
            }
        }

        public static Bitmap Edit(IWin32Window owner, string path)
        {
            Bitmap original;
            try
            {
                original = LoadPhoto(path);
            }
            catch (Exception error)
            {
                if (!(error is ArgumentException || error is InvalidOperationException || error is ExternalException ||
                    error is IOException || error is UnauthorizedAccessException || error is OutOfMemoryException))
                    throw;

                MessageBox.Show(owner, "无法读取这张照片。请试试另存为 PNG 或 JPG 后重新导入。", "无法导入照片",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            using (original)
            using (var editor = new EditForm(original, Path.GetFileName(path)))
            {
                if (editor.ShowDialog(owner) == DialogResult.OK)
                    return editor.Result;
            }

            return null;
        }

        private static Bitmap LoadPhoto(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var decoded = Image.FromStream(stream, true, true))
            {
                ApplyOrientation(decoded);
                float scale = Math.Min(1f, (float)PreviewSourceLimit / Math.Max(decoded.Width, decoded.Height));
                var result = new Bitmap(Math.Max(1, (int)Math.Round(decoded.Width * scale)),
                    Math.Max(1, (int)Math.Round(decoded.Height * scale)), PixelFormat.Format32bppArgb);
                try
                {
                    using (Graphics graphics = Graphics.FromImage(result))
                        DrawPhoto(graphics, decoded, new RectangleF(0, 0, result.Width, result.Height));
                    return result;
                }
                catch
                {
                    result.Dispose();
                    throw;
                }
            }
        }

        private static void ApplyOrientation(Image photo)
        {
            if (Array.IndexOf(photo.PropertyIdList, OrientationTag) < 0)
                return;

            var property = photo.GetPropertyItem(OrientationTag);
            if (property.Value == null || property.Value.Length < 2)
                return;

            var transformations = new[]
            {
                RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipNone,
                RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone,
                RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX,
                RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX,
                RotateFlipType.Rotate270FlipNone
            };
            int orientation = property.Value[0] == 0 ? property.Value[1] : property.Value[0];
            if (orientation > 1 && orientation < transformations.Length)
                photo.RotateFlip(transformations[orientation]);
        }

        private static void DrawPhoto(Graphics graphics, Image photo, RectangleF destination)
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                var corners = new[]
                {
                    new PointF(destination.Left, destination.Top),
                    new PointF(destination.Right, destination.Top),
                    new PointF(destination.Left, destination.Bottom)
                };
                graphics.DrawImage(photo, corners, new RectangleF(0, 0, photo.Width, photo.Height), GraphicsUnit.Pixel, attributes);
            }
        }

        private sealed class EditForm : Form
        {
            private readonly Bitmap original;
            private readonly CropSurface crop;
            private readonly Label tip;
            private Bitmap withTransparentBackground;
            private bool backgroundChecked;

            public Bitmap Result { get; private set; }

            public EditForm(Bitmap original, string filename)
            {
                this.original = original;
                Text = "编辑宠物照片";
                ClientSize = new Size(682, 446);
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
                BackColor = Color.FromArgb(252, 249, 245);
                Font = new Font("Microsoft YaHei UI", 10f);

                crop = new CropSurface(original) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 18, 0) };
                var heading = MakeLabel("框住你的宠物", 17f, true);
                heading.Margin = new Padding(0, 0, 0, 5);
                var fileLabel = MakeLabel(filename, 8.5f, false);
                fileLabel.ForeColor = Color.FromArgb(114, 91, 81);
                fileLabel.AutoSize = false;
                fileLabel.AutoEllipsis = true;
                fileLabel.Width = 230;
                fileLabel.Height = 23;
                fileLabel.Margin = new Padding(0, 0, 0, 17);

                var instructions = MakeLabel("拖动照片调整位置，尽量把宠物的耳朵、脸和前爪都放进方框。", 10f, false);
                instructions.MaximumSize = new Size(232, 0);
                instructions.Margin = new Padding(0, 0, 0, 24);

                var zoomLabel = MakeLabel("缩放", 10f, true);
                zoomLabel.Margin = new Padding(0, 0, 0, 2);
                var zoom = new TrackBar
                {
                    Minimum = 10, Maximum = 40, Value = 10, SmallChange = 1, LargeChange = 5,
                    TickStyle = TickStyle.None, Width = 222, Height = 28, AutoSize = false,
                    Margin = new Padding(0, 0, 0, 7), AccessibleName = "照片缩放"
                };
                zoom.ValueChanged += delegate { crop.Zoom = zoom.Value / 10f; };
                var reset = new Button { Text = "重置位置", AutoSize = true, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 0, 23) };
                reset.Click += delegate { zoom.Value = 10; crop.ResetPosition(); };

                var removeBackground = new CheckBox
                {
                    Text = "去掉纯色背景", AutoSize = true, Cursor = Cursors.Hand,
                    Margin = new Padding(0, 0, 0, 6)
                };
                removeBackground.CheckedChanged += delegate { ChangeBackground(removeBackground.Checked); };
                tip = MakeLabel("背景颜色比较单一时效果更好。透明 PNG 会保留透明区域。", 9f, false);
                tip.MaximumSize = new Size(222, 0);
                tip.ForeColor = Color.FromArgb(114, 91, 81);

                var settings = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.TopDown, WrapContents = false,
                    Padding = new Padding(10, 5, 0, 0), Dock = DockStyle.Fill, Margin = new Padding(0)
                };
                settings.Controls.AddRange(new Control[] { heading, fileLabel, instructions, zoomLabel, zoom, reset, removeBackground, tip });

                var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 83, Height = 35, Cursor = Cursors.Hand, Margin = new Padding(8, 0, 0, 0) };
                var accept = new Button
                {
                    Text = "使用这张照片", Width = 126, Height = 35, Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(111, 57, 39), ForeColor = Color.White, Margin = new Padding(8, 0, 0, 0)
                };
                accept.FlatAppearance.BorderSize = 0;
                accept.Click += AcceptCrop;
                AcceptButton = accept;
                CancelButton = cancel;
                var buttons = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Dock = DockStyle.Fill,
                    Padding = new Padding(0, 12, 0, 0), Margin = new Padding(0)
                };
                buttons.Controls.AddRange(new Control[] { accept, cancel });

                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(18) };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 246));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
                layout.Controls.Add(crop, 0, 0);
                layout.Controls.Add(settings, 1, 0);
                layout.Controls.Add(buttons, 0, 1);
                layout.SetColumnSpan(buttons, 2);
                Controls.Add(layout);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && withTransparentBackground != null)
                    withTransparentBackground.Dispose();
                base.Dispose(disposing);
            }

            private static Label MakeLabel(string text, float size, bool bold)
            {
                return new Label
                {
                    Text = text, AutoSize = true,
                    Font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                    ForeColor = Color.FromArgb(55, 39, 32)
                };
            }

            private void ChangeBackground(bool remove)
            {
                if (remove && !backgroundChecked)
                {
                    backgroundChecked = true;
                    UseWaitCursor = true;
                    try
                    {
                        withTransparentBackground = TryRemovePlainBackground(original);
                    }
                    finally
                    {
                        UseWaitCursor = false;
                    }
                }

                crop.Photo = remove && withTransparentBackground != null ? withTransparentBackground : original;
                tip.Text = !remove ? "背景颜色比较单一时效果更好。透明 PNG 会保留透明区域。"
                    : withTransparentBackground == null ? "没有找到足够一致的边缘底色，已保留原图。"
                    : "已处理与照片边缘连通的底色。如果宠物轮廓有缺失，可以取消勾选。";
            }

            private void AcceptCrop(object sender, EventArgs e)
            {
                var result = crop.Render();
                if (!HasVisiblePixels(result))
                {
                    result.Dispose();
                    MessageBox.Show(this, "方框里没有可见内容。请移动照片，或取消去背景后再试。", "检查照片范围",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Result = result;
                DialogResult = DialogResult.OK;
            }
        }

        private sealed class CropSurface : Control
        {
            private static readonly Color SurfaceColor = Color.FromArgb(239, 231, 220);
            private static readonly Color LightTile = Color.FromArgb(250, 246, 241);
            private static readonly Color DarkTile = Color.FromArgb(232, 224, 214);
            private static readonly Color BorderColor = Color.FromArgb(158, 117, 99);
            private Bitmap photo;
            private PointF offset;
            private Point previousMouse;
            private float zoom = 1f;
            private bool dragging;

            public CropSurface(Bitmap photo)
            {
                this.photo = photo;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.UserPaint, true);
                AccessibleName = "照片裁切预览，可拖动或使用方向键调整位置";
                TabStop = true;
                Cursor = Cursors.Hand;
            }

            public Bitmap Photo
            {
                set
                {
                    photo = value;
                    Invalidate();
                }
            }

            public float Zoom
            {
                set
                {
                    zoom = value;
                    MovePhoto(0, 0);
                }
            }

            public void ResetPosition()
            {
                offset = PointF.Empty;
                Invalidate();
            }

            public Bitmap Render()
            {
                var result = new Bitmap(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
                try
                {
                    using (Graphics graphics = Graphics.FromImage(result))
                        DrawPhoto(graphics, photo, ImageBounds(new RectangleF(0, 0, CanvasSize, CanvasSize)));
                    return result;
                }
                catch
                {
                    result.Dispose();
                    throw;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.Clear(SurfaceColor);
                Rectangle area = PhotoArea();
                if (area.Width < 2)
                    return;

                GraphicsState state = e.Graphics.Save();
                e.Graphics.SetClip(area);
                using (var checker = new HatchBrush(HatchStyle.LargeCheckerBoard, LightTile, DarkTile))
                    e.Graphics.FillRectangle(checker, area);
                DrawPhoto(e.Graphics, photo, ImageBounds(area));
                e.Graphics.Restore(state);
                using (var border = new Pen(BorderColor, Focused ? 2f : 1f))
                    e.Graphics.DrawRectangle(border, area);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || !PhotoArea().Contains(e.Location))
                    return;

                Focus();
                Capture = true;
                dragging = true;
                previousMouse = e.Location;
                Cursor = Cursors.SizeAll;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!dragging)
                    return;

                float size = Math.Max(1, PhotoArea().Width);
                MovePhoto((e.X - previousMouse.X) / size, (e.Y - previousMouse.Y) / size);
                previousMouse = e.Location;
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button == MouseButtons.Left)
                    Capture = false;
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (!Capture)
                {
                    dragging = false;
                    Cursor = Cursors.Hand;
                }
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Invalidate();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Invalidate();
            }

            protected override bool IsInputKey(Keys keyData)
            {
                Keys key = keyData & Keys.KeyCode;
                return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                float step = e.Shift ? 0.035f : 0.01f;
                switch (e.KeyCode)
                {
                    case Keys.Left: MovePhoto(-step, 0); break;
                    case Keys.Right: MovePhoto(step, 0); break;
                    case Keys.Up: MovePhoto(0, -step); break;
                    case Keys.Down: MovePhoto(0, step); break;
                    default: return;
                }
                e.Handled = true;
            }

            private Rectangle PhotoArea()
            {
                int size = Math.Max(0, Math.Min(ClientSize.Width, ClientSize.Height) - 14);
                return new Rectangle((ClientSize.Width - size) / 2, (ClientSize.Height - size) / 2, size, size);
            }

            private RectangleF ImageBounds(RectangleF area)
            {
                float scale = area.Width * zoom / Math.Max(photo.Width, photo.Height);
                float width = photo.Width * scale;
                float height = photo.Height * scale;
                return new RectangleF(area.Left + (area.Width - width) / 2 + offset.X * area.Width,
                    area.Top + (area.Height - height) / 2 + offset.Y * area.Height, width, height);
            }

            private void MovePhoto(float dx, float dy)
            {
                float scale = zoom / Math.Max(photo.Width, photo.Height);
                float horizontalLimit = photo.Width * scale / 2 + 0.36f;
                float verticalLimit = photo.Height * scale / 2 + 0.36f;
                offset.X = Math.Max(-horizontalLimit, Math.Min(horizontalLimit, offset.X + dx));
                offset.Y = Math.Max(-verticalLimit, Math.Min(verticalLimit, offset.Y + dy));
                Invalidate();
            }
        }

        private static bool HasVisiblePixels(Bitmap photo)
        {
            for (int y = 0; y < photo.Height; y += 4)
                for (int x = 0; x < photo.Width; x += 4)
                    if (photo.GetPixel(x, y).A > 16)
                        return true;
            return false;
        }

        private static Bitmap TryRemovePlainBackground(Bitmap source)
        {
            if (source.Width < 4 || source.Height < 4)
                return null;

            Color background;
            if (!TryFindBackground(source, out background))
                return null;

            var result = (Bitmap)source.Clone();
            bool keep = false;
            try
            {
                int width = result.Width;
                int height = result.Height;
                int pixelCount = width * height;
                var bounds = new Rectangle(0, 0, width, height);
                BitmapData data = result.LockBits(bounds, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] pixels = new byte[pixelCount * 4];
                    int rowLength = width * 4;
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * rowLength, rowLength);

                    var flood = new BackgroundFlood(pixels, width, height, background);
                    int removed = flood.Run();
                    if (removed == 0 || removed > pixelCount * 0.97)
                        return null;

                    for (int y = 0; y < height; y++)
                        Marshal.Copy(pixels, y * rowLength, IntPtr.Add(data.Scan0, y * data.Stride), rowLength);
                }
                finally
                {
                    result.UnlockBits(data);
                }

                keep = true;
                return result;
            }
            finally
            {
                if (!keep)
                    result.Dispose();
            }
        }

        private static bool TryFindBackground(Bitmap photo, out Color background)
        {
            var edge = new List<Color>();
            const int SamplesPerSide = 25;
            for (int i = 0; i < SamplesPerSide; i++)
            {
                int x = i * (photo.Width - 1) / (SamplesPerSide - 1);
                int y = i * (photo.Height - 1) / (SamplesPerSide - 1);
                edge.Add(photo.GetPixel(x, 0));
                edge.Add(photo.GetPixel(x, photo.Height - 1));
                edge.Add(photo.GetPixel(0, y));
                edge.Add(photo.GetPixel(photo.Width - 1, y));
            }

            int bestCount = 0;
            background = Color.Empty;
            foreach (Color candidate in edge)
            {
                if (candidate.A < 225)
                    continue;

                int count = 0;
                foreach (Color other in edge)
                    if (other.A >= 225 && Distance(other.R, other.G, other.B, candidate) <= 27)
                        count++;

                if (count > bestCount)
                {
                    bestCount = count;
                    background = candidate;
                }
            }

            return bestCount >= 55;
        }

        private static int Distance(int red, int green, int blue, Color background)
        {
            return Math.Max(Math.Abs(red - background.R),
                Math.Max(Math.Abs(green - background.G), Math.Abs(blue - background.B)));
        }

        private sealed class BackgroundFlood
        {
            private readonly byte[] pixels;
            private readonly int width;
            private readonly int height;
            private readonly Color color;
            private readonly int[] queue;
            private readonly bool[] visited;
            private int tail;
            private int removed;

            public BackgroundFlood(byte[] pixels, int width, int height, Color color)
            {
                this.pixels = pixels;
                this.width = width;
                this.height = height;
                this.color = color;
                queue = new int[width * height];
                visited = new bool[queue.Length];
            }

            public int Run()
            {
                for (int x = 0; x < width; x++)
                {
                    Visit(x);
                    Visit((height - 1) * width + x);
                }
                for (int y = 1; y < height - 1; y++)
                {
                    Visit(y * width);
                    Visit(y * width + width - 1);
                }

                for (int next = 0; next < tail; next++)
                {
                    int index = queue[next];
                    int x = index % width;
                    int y = index / width;
                    if (x > 0) Visit(index - 1);
                    if (x < width - 1) Visit(index + 1);
                    if (y > 0) Visit(index - width);
                    if (y < height - 1) Visit(index + width);
                }
                return removed;
            }

            private void Visit(int index)
            {
                if (visited[index])
                    return;

                visited[index] = true;
                int position = index * 4;
                int distance = Distance(pixels[position + 2], pixels[position + 1], pixels[position], color);
                byte alpha = pixels[position + 3];
                if (alpha != 0 && distance > BackgroundTolerance)
                    return;

                queue[tail++] = index;
                if (alpha != 0)
                {
                    int edge = Math.Max(0, distance - 27);
                    pixels[position + 3] = (byte)(alpha * edge / (BackgroundTolerance - 26));
                    removed++;
                }
            }
        }
    }
}
