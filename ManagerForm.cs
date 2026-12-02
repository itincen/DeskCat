using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PocketCat
{
    internal sealed class ManagerForm : Form
    {
        private readonly DeskCatApp app;
        private readonly FlowLayoutPanel gallery;
        private readonly Label catCount;
        private readonly Label libraryHint;
        private readonly Label statusText;
        private readonly Label activeName;
        private readonly CheckBox cartoon;
        private readonly CheckBox pause;
        private readonly CheckBox passthrough;
        private readonly Button remove;
        private readonly Button rename;
        private readonly Button generate;
        private readonly Button tryButton;
        private readonly TrackBar size;
        private Bitmap brand;
        private bool refreshing;

        public readonly PetPreview Preview;

        public ManagerForm(DeskCatApp app, Icon icon)
        {
            this.app = app;
            Icon = icon;
            Text = "猫咪陪班";
            Font = new Font("Microsoft YaHei UI", 10f);
            BackColor = Art.Canvas;
            ForeColor = Art.Ink;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(924, 628);
            MinimumSize = new Size(786, 620);
            AutoScaleMode = AutoScaleMode.Font;
            KeyPreview = true;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(28, 18, 28, 16),
                ColumnCount = 1, RowCount = 3
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            Controls.Add(root);

            var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            root.Controls.Add(header, 0, 0);
            brand = Art.PawIconBitmap(52);
            var emblem = new PictureBox {
                Location = new Point(1, 5), Size = new Size(54, 54), Image = brand, SizeMode = PictureBoxSizeMode.CenterImage
            };
            header.Controls.Add(emblem);
            var title = LabelFor("猫咪陪班", 23, Art.Ink, true);
            title.Location = new Point(62, 0);
            title.Size = new Size(230, 40);
            header.Controls.Add(title);
            var subtitle = LabelFor("让自家宠物跟着你的键盘和鼠标一起动", 9, Art.Muted, false);
            subtitle.Location = new Point(64, 43);
            subtitle.Size = new Size(335, 21);
            header.Controls.Add(subtitle);
            Button import = ActionButton("导入照片", true);
            import.Size = new Size(118, 38);
            import.Location = new Point(header.ClientSize.Width - import.Width, 13);
            import.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            import.AccessibleName = "导入宠物照片，可多选";
            import.Click += delegate { app.Import(this); };
            header.Controls.Add(import);
            header.Resize += delegate { import.Left = header.ClientSize.Width - import.Width; };

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(body, 0, 1);

            var libraryCard = Card();
            libraryCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            libraryCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            libraryCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            body.Controls.Add(libraryCard, 0, 0);
            var libraryHeader = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var libraryTitle = LabelFor("宠物库", 14, Art.Ink, true);
            libraryTitle.Dock = DockStyle.Left;
            libraryTitle.Width = 130;
            libraryHeader.Controls.Add(libraryTitle);
            catCount = LabelFor("", 9, Art.Green, false);
            catCount.Dock = DockStyle.Right;
            catCount.Width = 90;
            catCount.TextAlign = ContentAlignment.MiddleRight;
            libraryHeader.Controls.Add(catCount);
            libraryCard.Controls.Add(libraryHeader, 0, 0);
            gallery = new FlowLayoutPanel {
                Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Margin = new Padding(0, 5, 0, 5), Padding = new Padding(0, 0, 4, 0),
                AccessibleName = "宠物列表"
            };
            gallery.Resize += delegate { ResizeRows(); };
            libraryCard.Controls.Add(gallery, 0, 1);
            libraryHint = LabelFor("点选宠物卡片，让它上桌值班。", 9, Art.Muted, false);
            libraryHint.Dock = DockStyle.Fill;
            libraryHint.TextAlign = ContentAlignment.BottomLeft;
            libraryCard.Controls.Add(libraryHint, 0, 2);

            var previewCard = Card();
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            body.Controls.Add(previewCard, 2, 0);

            var previewHeader = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            activeName = LabelFor("", 14, Art.Ink, true);
            activeName.Dock = DockStyle.Fill;
            activeName.TextAlign = ContentAlignment.MiddleLeft;
            activeName.AutoEllipsis = true;
            tryButton = ActionButton("预览动作", false);
            tryButton.Width = 94;
            tryButton.Dock = DockStyle.Right;
            tryButton.Click += delegate { app.Demo(); };
            previewHeader.Controls.Add(activeName);
            previewHeader.Controls.Add(tryButton);
            previewCard.Controls.Add(previewHeader, 0, 0);

            Preview = new PetPreview(app.Scene) { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
            previewCard.Controls.Add(Preview, 0, 1);
            cartoon = Check("使用 AI 动画形象");
            cartoon.AccessibleDescription = "取消勾选可恢复照片外观";
            cartoon.CheckedChanged += delegate { if (!refreshing) app.SetCartoon(cartoon.Checked); };
            previewCard.Controls.Add(cartoon, 0, 2);

            var sizeRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            sizeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 83));
            sizeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var sizeLabel = LabelFor("桌宠大小", 9, Art.Ink, false);
            sizeLabel.Dock = DockStyle.Fill;
            sizeRow.Controls.Add(sizeLabel, 0, 0);
            size = new TrackBar {
                Dock = DockStyle.Fill, Minimum = 180, Maximum = 520, TickStyle = TickStyle.None,
                SmallChange = 10, LargeChange = 34, AutoSize = false, BackColor = Art.Paper,
                AccessibleName = "桌宠大小", Margin = new Padding(0, 3, 0, 3)
            };
            size.ValueChanged += delegate { if (!refreshing) app.ResizeCat(size.Value); };
            sizeRow.Controls.Add(size, 1, 0);
            previewCard.Controls.Add(sizeRow, 0, 3);

            pause = Check("暂停键鼠同步");
            pause.CheckedChanged += delegate { if (!refreshing) app.SetPaused(pause.Checked); };
            previewCard.Controls.Add(pause, 0, 4);
            passthrough = Check("允许鼠标穿过桌宠");
            passthrough.AccessibleDescription = "关闭此开关即可拖动桌宠";
            passthrough.CheckedChanged += delegate { if (!refreshing) app.SetClickThrough(passthrough.Checked); };
            previewCard.Controls.Add(passthrough, 0, 5);

            var entryButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 5, 0, 0), WrapContents = false };
            generate = ActionButton("生成 AI 动作", true);
            generate.Size = new Size(119, 30);
            generate.Margin = new Padding(0, 0, 8, 0);
            generate.Click += delegate { app.GenerateSelected(this); };
            rename = ActionButton("改名", false);
            rename.Size = new Size(72, 30);
            rename.Margin = new Padding(0, 0, 8, 0);
            rename.Click += delegate { RenameCat(); };
            remove = ActionButton("移除", false);
            remove.Size = new Size(72, 30);
            remove.Margin = Padding.Empty;
            remove.Click += delegate { RemoveCat(); };
            entryButtons.Controls.Add(generate);
            entryButtons.Controls.Add(rename);
            entryButtons.Controls.Add(remove);
            previewCard.Controls.Add(entryButtons, 0, 6);

            statusText = LabelFor("拖动桌宠即可摆放，右键通知区域的爪印图标可重新打开设置。", 8.5f, Art.Muted, false);
            statusText.Dock = DockStyle.Fill;
            statusText.TextAlign = ContentAlignment.BottomLeft;
            statusText.AutoEllipsis = true;
            root.Controls.Add(statusText, 0, 2);
        }

        public void RefreshCats()
        {
            refreshing = true;
            try
            {
                Cat active = app.Library.Active;
                bool hasPet = active != null;
                activeName.Text = hasPet ? active.Name : "先导入宠物照片";
                bool hasAnimation = hasPet && app.Library.HasAnimation(active);
                Preview.HasPet = hasPet;
                Preview.AccessibleName = hasPet ? "当前桌宠的动作预览" : "暂无桌宠";
                libraryHint.Visible = hasPet;
                if (!hasPet) statusText.Text = "";
                cartoon.Enabled = hasAnimation;
                cartoon.Checked = hasAnimation && active.Cartoon;
                generate.Enabled = hasPet;
                generate.Text = hasAnimation ? "重新生成动作" : "生成 AI 动作";
                rename.Enabled = remove.Enabled = tryButton.Enabled = hasPet;
                pause.Enabled = passthrough.Enabled = size.Enabled = hasPet;
                pause.Checked = app.Library.Suspended;
                passthrough.Checked = app.Library.ClickThrough;
                size.Value = app.Library.Size;
                catCount.Text = app.Library.Cats.Count.ToString() + " 只";
                gallery.SuspendLayout();
                try
                {
                    Point scroll = gallery.AutoScrollPosition;
                    while (gallery.Controls.Count > 0)
                        gallery.Controls[0].Dispose();

                    foreach (Cat cat in app.Library.Cats)
                    {
                        var tile = new CatTile(cat, cat == active, app.Thumbnail(cat),
                            cat.Cartoon && (cat == active ? hasAnimation : app.Library.HasAnimation(cat)));
                        Cat chosen = cat;
                        tile.Click += delegate { app.Choose(chosen); };
                        gallery.Controls.Add(tile);
                    }
                    ResizeRows();
                    gallery.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
                }
                finally { gallery.ResumeLayout(); }
            }
            finally { refreshing = false; }
        }

        public void Status(string text)
        {
            statusText.Text = text;
        }

        public void RefreshOptions()
        {
            refreshing = true;
            try
            {
                pause.Checked = app.Library.Suspended;
                passthrough.Checked = app.Library.ClickThrough;
                size.Value = app.Library.Size;
            }
            finally { refreshing = false; }
        }

        private void ResizeRows()
        {
            int width = Math.Max(1, gallery.ClientSize.Width - gallery.Padding.Horizontal -
                SystemInformation.VerticalScrollBarWidth);
            foreach (Control row in gallery.Controls)
                if (row.Width != width) row.Width = width;
        }

        private void RenameCat()
        {
            Cat current = app.Library.Active;
            if (current == null) return;
            using (var dialog = new Form {
                Text = "给宠物改名", ClientSize = new Size(318, 131), Font = Font, BackColor = Art.Paper,
                ForeColor = Art.Ink, FormBorderStyle = FormBorderStyle.FixedDialog,
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
                StartPosition = FormStartPosition.CenterParent
            })
            {
                var prompt = LabelFor("宠物的名字", 9, Art.Ink, false);
                prompt.Bounds = new Rectangle(17, 12, 271, 25);
                var name = new TextBox { Text = current.Name, MaxLength = 32, Bounds = new Rectangle(17, 40, 284, 27) };
                var save = ActionButton("保存", true);
                var cancel = ActionButton("取消", false);
                save.Bounds = new Rectangle(227, 86, 74, 31);
                cancel.Bounds = new Rectangle(144, 86, 74, 31);
                save.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                dialog.Controls.AddRange(new Control[] { prompt, name, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = name;
                name.SelectAll();
                if (dialog.ShowDialog(this) == DialogResult.OK && name.Text.Trim().Length > 0)
                    app.Rename(current, name.Text.Trim());
            }
        }

        private void RemoveCat()
        {
            Cat current = app.Library.Active;
            if (current == null) return;
            if (MessageBox.Show(this, "从宠物库移除「" + current.Name + "」？照片原文件会保留。",
                "移除宠物", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                app.Remove(current);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!app.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && brand != null) { brand.Dispose(); brand = null; }
            base.Dispose(disposing);
        }

        private static TableLayoutPanel Card()
        {
            var panel = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 0, Margin = Padding.Empty,
                Padding = new Padding(16, 11, 16, 13), BackColor = Art.Paper
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return panel;
        }

        private static CheckBox Check(string text)
        {
            return new CheckBox { Text = text, Dock = DockStyle.Fill, Margin = Padding.Empty, AutoEllipsis = true };
        }

        private static Label LabelFor(string text, float size, Color color, bool bold)
        {
            return new Label {
                Text = text, Font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = color, AutoSize = false, UseMnemonic = false
            };
        }

        private static Button ActionButton(string text, bool primary)
        {
            var button = new Button {
                Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Art.Green : Art.Pale,
                ForeColor = primary ? Color.White : Art.Green, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(24, 126, 111) : Color.FromArgb(210, 234, 226);
            return button;
        }
    }

    internal sealed class PetPreview : Control
    {
        private readonly PetScene scene;
        public bool HasPet { get; set; }

        public PetPreview(PetScene scene)
        {
            this.scene = scene;
            DoubleBuffered = true;
            AccessibleName = "当前桌宠的动作预览";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Width < 2 || Height < 2) return;
            g.Clear(Art.Paper);
            Art.Smooth(g);
            using (GraphicsPath box = Art.Rounded(new RectangleF(0, 0, Width, Height), 13))
            using (var background = new LinearGradientBrush(ClientRectangle, Color.FromArgb(233, 244, 235),
                Color.FromArgb(219, 237, 231), 62))
            using (var dot = new SolidBrush(Color.FromArgb(56, 110, 145, 132)))
            {
                g.FillPath(background, box);
                for (int x = 16; x < Width - 8; x += 18)
                for (int y = 16; y < Height - 8; y += 18)
                    g.FillEllipse(dot, x, y, 2.4f, 2.4f);
                if (!HasPet) return;
                g.SetClip(box);
                float scale = Math.Min((Width - 9) / (float)PetScene.Width, (Height + 4) / (float)PetScene.Height);
                g.TranslateTransform((Width - PetScene.Width * scale) / 2, (Height - PetScene.Height * scale) / 2);
                scene.Paint(g, scale);
            }
        }
    }

    internal sealed class CatTile : Button
    {
        private readonly Cat cat;
        private readonly bool selected;
        private readonly Bitmap picture;
        private readonly bool animated;

        public CatTile(Cat cat, bool selected, Bitmap picture, bool animated)
        {
            this.cat = cat;
            this.selected = selected;
            this.picture = picture;
            this.animated = animated;
            Height = 70;
            Margin = new Padding(0, 0, 0, 7);
            Cursor = Cursors.Hand;
            AccessibleName = cat.Name;
            AccessibleDescription = selected ? "正在值班" : "点击切换为这只宠物";
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Art.Paper);
            Art.Smooth(g);
            using (GraphicsPath shape = Art.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 11))
            using (var fill = new SolidBrush(selected ? Art.Pale : Art.Canvas))
            using (var edge = new Pen(selected ? Color.FromArgb(166, 209, 195) : Art.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }

            var thumbnail = new RectangleF(9, 8, 54, 54);
            using (GraphicsPath frame = Art.Rounded(thumbnail, 9))
            using (var fill = new SolidBrush(Color.FromArgb(244, 235, 221)))
            {
                g.FillPath(fill, frame);
                if (picture != null)
                {
                    var original = g.Save();
                    g.SetClip(frame);
                    g.DrawImage(picture, thumbnail);
                    g.Restore(original);
                }
            }

            TextRenderer.DrawText(g, cat.Name, Font, new Rectangle(75, 11, Math.Max(1, Width - 89), 24),
                Art.Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            string detail = animated ? "AI 动画" : "照片";
            if (selected) detail += "  ·  值班中";
            TextRenderer.DrawText(g, detail, Font, new Rectangle(75, 36, Math.Max(1, Width - 89), 22),
                selected ? Art.Green : Art.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -5, -5));

        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && picture != null) picture.Dispose();
            base.Dispose(disposing);
        }
    }
}
