using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace PocketCat
{
    internal static class SpriteAtlas
    {
        private const int Columns = 3;
        private const int PoseCount = Columns * Columns;
        private const int TileSize = 448;
        private const int Floor = 420;
        private const int Margin = 12;
        private const int PreferredHeight = 370;
        public const int NormalizedSize = TileSize * Columns;

        private sealed class Sprite
        {
            public readonly Rectangle Bounds;
            public readonly int Area;
            public readonly int Label;
            public float Anchor;

            public Sprite(Rectangle bounds, int area, int label)
            {
                Bounds = bounds;
                Area = area;
                Label = label;
            }
        }

        public static Bitmap Normalize(Bitmap raw)
        {
            if (raw == null) throw new ArgumentNullException("raw");
            if (raw.Width < 96 || raw.Height < 96 || raw.Width > 3072 || raw.Height > 3072)
                throw new InvalidDataException("动作图集尺寸超出范围。请选择长宽为 96 至 3072 像素的动作图。");

            byte[] pixels = ReadPixels(raw);
            int transparent = 0;
            for (int i = 3; i < pixels.Length; i += 4)
                if (pixels[i] < 12) transparent++;
            int[] labels = new int[raw.Width * raw.Height];
            int[] queue = new int[labels.Length];
            if (transparent < labels.Length / 6)
            {
                int removed = ClearMagentaBackground(pixels, raw.Width, raw.Height, queue);
                if (transparent + removed < labels.Length / 6)
                    throw new InvalidDataException("动作图背景无法分离。请使用能输出透明背景或纯品红背景的生图模型。");
            }
            Sprite[] layout = FindLayout(pixels, raw.Width, raw.Height, 12, labels, queue);
            if (layout == null)
            {
                // Retry when two poses touch only through nearly transparent whiskers.
                Array.Clear(labels, 0, labels.Length);
                layout = FindLayout(pixels, raw.Width, raw.Height, 70, labels, queue);
            }
            if (layout == null)
                throw new InvalidDataException("无法识别九个独立动作。请使用三行三列、每格一只宠物且四周留有空隙的透明图集。");

            float scale = 10;
            for (int i = 0; i < PoseCount; i++)
            {
                Sprite sprite = layout[i];
                bool side = i >= 5 && i <= 7;
                sprite.Anchor = side ? (sprite.Bounds.Left + sprite.Bounds.Right) / 2f
                    : FindTorsoCenter(sprite, pixels, labels, raw.Width);
                scale = Math.Min(scale, (float)PreferredHeight / sprite.Bounds.Height);
                scale = Math.Min(scale, (TileSize / 2f - Margin) /
                    Math.Max(sprite.Anchor - sprite.Bounds.Left, sprite.Bounds.Right - sprite.Anchor));
            }

            int padding = Math.Max(4, Math.Min(raw.Width, raw.Height) / 100);
            var atlas = new Bitmap(NormalizedSize, NormalizedSize, PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(atlas))
                using (var attributes = new ImageAttributes())
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    for (int index = 0; index < PoseCount; index++)
                    {
                        Sprite sprite = layout[index];
                        Rectangle crop = Rectangle.Intersect(Rectangle.Inflate(sprite.Bounds, padding, padding),
                            new Rectangle(0, 0, raw.Width, raw.Height));
                        int x = index % Columns * TileSize;
                        int y = index / Columns * TileSize;
                        float left = x + TileSize / 2f + (crop.Left - sprite.Anchor) * scale;
                        float top = y + Floor + (crop.Top - sprite.Bounds.Bottom) * scale;
                        PointF[] destination =
                        {
                            new PointF(left, top), new PointF(left + crop.Width * scale, top),
                            new PointF(left, top + crop.Height * scale)
                        };
                        graphics.SetClip(new Rectangle(x + 1, y + 1, TileSize - 2, TileSize - 2), CombineMode.Replace);
                        using (Bitmap frame = CopySprite(sprite, crop, layout, pixels, labels, raw.Width))
                        {
                            graphics.DrawImage(frame, destination, new RectangleF(0, 0, frame.Width, frame.Height),
                                GraphicsUnit.Pixel, attributes);
                        }
                    }
                }
                return atlas;
            }
            catch
            {
                atlas.Dispose();
                throw;
            }
        }

        public static Bitmap[] Split(Bitmap normalized)
        {
            CheckNormalizedSize(normalized);

            var frames = new Bitmap[PoseCount];
            try
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    var cell = new Rectangle(i % Columns * TileSize, i / Columns * TileSize, TileSize, TileSize);
                    frames[i] = normalized.Clone(cell, PixelFormat.Format32bppArgb);
                }
                return frames;
            }
            catch
            {
                foreach (Bitmap frame in frames)
                    if (frame != null) frame.Dispose();
                throw;
            }
        }

        public static Bitmap Portrait(Bitmap normalized)
        {
            CheckNormalizedSize(normalized);
            return normalized.Clone(new Rectangle(0, 0, TileSize, TileSize), PixelFormat.Format32bppArgb);
        }

        private static void CheckNormalizedSize(Bitmap normalized)
        {
            if (normalized == null) throw new ArgumentNullException("normalized");
            if (normalized.Width != NormalizedSize || normalized.Height != NormalizedSize)
                throw new InvalidDataException("已保存的动作图集尺寸无效。请重新导入图集。");
        }

        private static int ClearMagentaBackground(byte[] pixels, int width, int height, int[] queue)
        {
            // Follow only the backdrop connected to an outside edge. A pink collar
            // or marking enclosed inside a silhouette keeps its original color.
            int tail = 0;
            for (int x = 0; x < width; x++)
            {
                AddMattePixel(pixels, x, queue, ref tail);
                AddMattePixel(pixels, (height - 1) * width + x, queue, ref tail);
            }
            for (int y = 1; y < height - 1; y++)
            {
                AddMattePixel(pixels, y * width, queue, ref tail);
                AddMattePixel(pixels, y * width + width - 1, queue, ref tail);
            }
            if (tail < (width + height) / 2) return 0;
            for (int head = 0; head < tail; head++)
            {
                int index = queue[head];
                int x = index % width;
                if (x > 0) AddMattePixel(pixels, index - 1, queue, ref tail);
                if (x + 1 < width) AddMattePixel(pixels, index + 1, queue, ref tail);
                if (index >= width) AddMattePixel(pixels, index - width, queue, ref tail);
                if (index < width * (height - 1)) AddMattePixel(pixels, index + width, queue, ref tail);
            }
            return tail;
        }

        private static void AddMattePixel(byte[] pixels, int index, int[] queue, ref int tail)
        {
            int offset = index * 4;
            int blue = pixels[offset], green = pixels[offset + 1], red = pixels[offset + 2];
            // Allow the color variation introduced by image generation and JPEG edges.
            if (pixels[offset + 3] < 12 || Math.Min(red, blue) < 135 ||
                Math.Min(red, blue) - green < 80 || Math.Abs(red - blue) > 80) return;
            pixels[offset + 3] = 0;
            queue[tail++] = index;
        }

        private static Sprite[] FindLayout(byte[] pixels, int width, int height, int threshold, int[] labels, int[] queue)
        {
            int cellArea = width * height / PoseCount;
            var components = new List<Sprite>();
            int label = 0;
            for (int start = 0; start < labels.Length; start++)
            {
                if (labels[start] != 0 || pixels[start * 4 + 3] < threshold) continue;
                int left = width, top = height, right = 0, bottom = 0;
                int tail = 1;
                queue[0] = start;
                labels[start] = ++label;
                for (int head = 0; head < tail; head++)
                {
                    int x = queue[head] % width;
                    int y = queue[head] / width;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                    for (int nearY = Math.Max(0, y - 1); nearY <= Math.Min(height - 1, y + 1); nearY++)
                    for (int nearX = Math.Max(0, x - 1); nearX <= Math.Min(width - 1, x + 1); nearX++)
                    {
                        int index = nearY * width + nearX;
                        if (labels[index] != 0 || pixels[index * 4 + 3] < threshold) continue;
                        labels[index] = label;
                        queue[tail++] = index;
                    }
                }
                if (tail >= cellArea / 160)
                    components.Add(new Sprite(Rectangle.FromLTRB(left, top, right + 1, bottom + 1), tail, label));
            }

            if (components.Count < PoseCount) return null;
            components.Sort((first, second) => second.Area.CompareTo(first.Area));
            int smallest = components[PoseCount - 1].Area;
            if (smallest < cellArea / 25 || (components.Count > PoseCount && components[PoseCount].Area * 8 >= smallest))
                return null;

            var layout = new Sprite[PoseCount];
            for (int i = 0; i < PoseCount; i++)
            {
                Sprite sprite = components[i];
                Rectangle bounds = sprite.Bounds;
                if (bounds.Width > width * .46f || bounds.Height > height * .46f ||
                    bounds.Width < width / 18 || bounds.Height < height / 15)
                    return null;

                int column = (bounds.Left + bounds.Right) * Columns / (2 * width);
                int row = (bounds.Top + bounds.Bottom) * Columns / (2 * height);
                int cell = row * Columns + column;
                if (layout[cell] != null) return null;
                layout[cell] = sprite;
            }
            return layout;
        }

        private static float FindTorsoCenter(Sprite sprite, byte[] pixels, int[] labels, int width)
        {
            Rectangle box = sprite.Bounds;
            int firstRow = box.Top + box.Height * 34 / 100;
            int lastRow = box.Top + box.Height * 66 / 100;
            long totalX = 0;
            int count = 0;
            for (int y = firstRow; y < lastRow; y++)
            for (int x = box.Left; x < box.Right; x++)
            {
                int index = y * width + x;
                if (labels[index] != sprite.Label || pixels[index * 4 + 3] < 145) continue;
                totalX += x;
                count++;
            }
            return count == 0 ? (box.Left + box.Right) / 2f : (float)totalX / count;
        }

        private static Bitmap CopySprite(Sprite sprite, Rectangle crop, Sprite[] layout, byte[] pixels, int[] labels, int width)
        {
            var keep = new byte[crop.Width * crop.Height * 4];
            for (int y = 0; y < crop.Height; y++)
                Buffer.BlockCopy(pixels, ((crop.Top + y) * width + crop.Left) * 4, keep, y * crop.Width * 4, crop.Width * 4);

            // Padding includes detached whisker tips. Clear any neighbor's silhouette
            // when generated poses extend past their nominal cell boundaries.
            foreach (Sprite neighbor in layout)
            {
                if (neighbor == sprite) continue;
                Rectangle overlap = Rectangle.Intersect(crop, neighbor.Bounds);
                for (int y = overlap.Top; y < overlap.Bottom; y++)
                for (int x = overlap.Left; x < overlap.Right; x++)
                {
                    if (labels[y * width + x] == neighbor.Label)
                        keep[((y - crop.Top) * crop.Width + x - crop.Left) * 4 + 3] = 0;
                }
            }

            var frame = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppArgb);
            try
            {
                TransferPixels(frame, keep, true);
                return frame;
            }
            catch
            {
                frame.Dispose();
                throw;
            }
        }

        private static byte[] ReadPixels(Bitmap image)
        {
            var pixels = new byte[image.Width * image.Height * 4];
            if (image.PixelFormat == PixelFormat.Format32bppArgb)
            {
                TransferPixels(image, pixels, false);
                return pixels;
            }

            using (var converted = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(converted))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImageUnscaled(image, 0, 0);
                }
                TransferPixels(converted, pixels, false);
            }
            return pixels;
        }

        private static void TransferPixels(Bitmap image, byte[] pixels, bool write)
        {
            var area = new Rectangle(0, 0, image.Width, image.Height);
            BitmapData data = image.LockBits(area, write ? ImageLockMode.WriteOnly : ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int rowBytes = image.Width * 4;
                for (int y = 0; y < image.Height; y++)
                {
                    IntPtr row = IntPtr.Add(data.Scan0, y * data.Stride);
                    if (write) Marshal.Copy(pixels, y * rowBytes, row, rowBytes);
                    else Marshal.Copy(row, pixels, y * rowBytes, rowBytes);
                }
            }
            finally { image.UnlockBits(data); }
        }
    }
}
