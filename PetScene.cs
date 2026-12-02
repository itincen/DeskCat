using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace PocketCat
{
    internal static class Art
    {
        public static readonly Color Ink = Color.FromArgb(32, 53, 51);
        public static readonly Color Muted = Color.FromArgb(82, 106, 102);
        public static readonly Color Green = Color.FromArgb(20, 107, 95);
        public static readonly Color Pale = Color.FromArgb(225, 240, 236);
        public static readonly Color Canvas = Color.FromArgb(249, 247, 240);
        public static readonly Color Paper = Color.FromArgb(255, 254, 250);
        public static readonly Color Line = Color.FromArgb(222, 229, 221);

        public static GraphicsPath Rounded(RectangleF rectangle, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
            if (d <= 0) return path;
            path.AddArc(rectangle.Left, rectangle.Top, d, d, 180, 90);
            path.AddArc(rectangle.Right - d, rectangle.Top, d, d, 270, 90);
            path.AddArc(rectangle.Right - d, rectangle.Bottom - d, d, d, 0, 90);
            path.AddArc(rectangle.Left, rectangle.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }

        public static Bitmap PhotoSide(int size, int pose, Color coat, Color? accent)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Smooth(g);
                g.ScaleTransform(size / 200f, size / 200f);
                PaintPhotoSide(g, pose, coat, accent);
            }
            return bitmap;
        }

        private static void PaintPhotoSide(Graphics g, int pose, Color coat, Color? accent)
        {
            bool hiss = pose == 5;
            int phase = pose == 7 ? -1 : 1;
            Color outline = Blend(coat, Color.FromArgb(33, 27, 32), .75f);
            Color blush = Blend(Color.FromArgb(234, 155, 151), coat, .28f);
            Color patch = Blend(coat, outline, .27f);
            Color back = Blend(coat, outline, .17f);
            Color paw = Blend(coat, Color.White, .08f);
            Color cream = accent ?? Blend(coat, Color.White, .28f);
            Color highlight = Blend(coat, Color.White, .15f);
            Color farPaw = Blend(coat, outline, .20f);
            float tilt = hiss ? 7 : 0;
            using (var line = new Pen(outline, 3.0f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var tailEdge = new Pen(outline, 19) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var tail = new Pen(back, 14) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var marks = new Pen(patch, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var fur = new LinearGradientBrush(new PointF(36, 91), new PointF(131, 187), highlight, back))
            using (var pale = new SolidBrush(cream))
            using (var ear = new SolidBrush(blush))
            using (var ink = new SolidBrush(outline))
            using (var backFoot = new SolidBrush(farPaw))
            using (var frontFoot = new SolidBrush(paw))
            using (var whiskers = new Pen(Blend(outline, cream, .28f), 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawBezier(tailEdge, 49, 133, 18, 132, 13, hiss ? 57 : 111 - 6 * phase, hiss ? 34 : 11, hiss ? 66 : 108 - 6 * phase);
                g.DrawBezier(tail, 49, 133, 18, 132, 13, hiss ? 57 : 111 - 6 * phase, hiss ? 34 : 11, hiss ? 66 : 108 - 6 * phase);

                PaintSideLeg(g, line, backFoot, 61, 147, 54 - 12 * phase, 188 - (phase == 1 ? 0 : 9), hiss);
                PaintSideLeg(g, line, backFoot, 117, 149, 118 + 15 * phase, 189 - (phase == 1 ? 8 : 0), hiss);
                using (var body = new GraphicsPath())
                {
                    body.AddBezier(38, 142, 37, hiss ? 89 : 111, 64, hiss ? 84 : 107, 81, hiss ? 91 : 111);
                    body.AddBezier(81, hiss ? 91 : 111, 111, 110, 149, 109, 151, 142);
                    body.AddBezier(151, 142, 162, 176, 65, 177, 48, 160);
                    body.AddBezier(48, 160, 45, 157, 40, 152, 38, 142);
                    body.CloseFigure();
                    g.FillPath(fur, body);
                    g.DrawPath(line, body);
                }
                if (accent.HasValue)
                    g.FillEllipse(pale, 130, 135, 13, 22);
                g.DrawBezier(marks, 71, hiss ? 102 : 120, 74, 125, 75, 130, 72, 134);
                g.DrawBezier(marks, 86, hiss ? 105 : 119, 90, 126, 89, 134, 87, 138);
                PaintSideLeg(g, line, frontFoot, 57, 151, 50 + 15 * phase, 196 - (phase == 1 ? 7 : 0), hiss);
                PaintSideLeg(g, line, frontFoot, 122, 149, 133 - 15 * phase, 195 - (phase == 1 ? 0 : 6), hiss);

                using (var head = new GraphicsPath())
                {
                    head.AddBezier(118, 124 + tilt, 106, 113 + tilt, 107, 98 + tilt, 112, 91 + tilt);
                    head.AddBezier(112, 91 + tilt, 108, 79 + tilt, 105, hiss ? 84 : 59, 108, hiss ? 76 : 55);
                    head.AddBezier(108, hiss ? 76 : 55, 116, hiss ? 78 : 52, 127, 72 + tilt, 135, 82 + tilt);
                    head.AddBezier(135, 82 + tilt, 146, 77 + tilt, 157, 84 + tilt, 163, 93 + tilt);
                    head.AddBezier(163, 93 + tilt, 171, 103 + tilt, 181, 105 + tilt, 183, 111 + tilt);
                    head.AddBezier(183, 111 + tilt, 185, 124 + tilt, 168, 132 + tilt, 154, 138 + tilt);
                    head.AddBezier(154, 138 + tilt, 136, 144 + tilt, 123, 138 + tilt, 118, 124 + tilt);
                    head.CloseFigure();
                    g.FillPath(fur, head);
                    g.DrawPath(line, head);
                }
                g.FillPolygon(ear, new[] { new PointF(112, hiss ? 82 : 62), new PointF(116, 88 + tilt), new PointF(128, 82 + tilt) });
                g.FillEllipse(pale, 153, 108 + tilt, 27, 21);
                g.DrawBezier(marks, 137, 87 + tilt, 136, 91 + tilt, 139, 94 + tilt, 139, 97 + tilt);
                g.FillEllipse(ear, 176, 108 + tilt, 8, 6);
                if (hiss)
                {
                    g.DrawLine(line, 143, 105 + tilt, 156, 109 + tilt);
                    g.FillEllipse(ink, 161, 115 + tilt, 20, 14);
                    g.FillPolygon(Brushes.White, new[] { new PointF(167, 116 + tilt), new PointF(172, 117 + tilt), new PointF(170, 122 + tilt) });
                }
                else
                {
                    g.FillEllipse(ink, 147, 99, 9, 12);
                    g.FillEllipse(Brushes.White, 150, 101, 3, 4);
                    g.DrawBezier(line, 171, 119, 174, 122, 177, 120, 179, 117);
                }
                g.DrawLine(whiskers, 163, 113 + tilt, 189, 111 + tilt);
                g.DrawLine(whiskers, 162, 116 + tilt, 185, 119 + tilt);
            }
        }

        private static Color Blend(Color from, Color to, float amount)
        {
            return Color.FromArgb((int)(from.R + (to.R - from.R) * amount),
                (int)(from.G + (to.G - from.G) * amount), (int)(from.B + (to.B - from.B) * amount));
        }

        private static void PaintSideLeg(Graphics g, Pen edge, Brush fill, int hip, int upperY, int foot, int floor, bool hiss)
        {
            if (hiss) { foot = hip + 7; floor = hip > 90 ? 194 : 190; }
            using (var leg = new GraphicsPath())
            {
                leg.AddBezier(hip - 7, upperY, hip - 6, upperY + 12, foot - 7, floor - 14, foot - 8, floor - 8);
                leg.AddBezier(foot - 8, floor - 8, foot - 8, floor + 2, foot + 17, floor + 1, foot + 14, floor - 6);
                leg.AddBezier(foot + 14, floor - 6, foot + 11, floor - 11, foot + 3, floor - 10, foot + 7, floor - 16);
                leg.AddBezier(foot + 7, floor - 16, foot + 8, upperY + 12, hip + 7, upperY + 4, hip + 6, upperY - 1);
                leg.CloseFigure();
                g.FillPath(fill, leg);
                g.DrawPath(edge, leg);
            }
        }

        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);

        public static Bitmap PawIconBitmap(int size)
        {
            var icon = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(icon))
            using (GraphicsPath tile = Rounded(new RectangleF(2, 2, 60, 60), 15))
            using (var background = new SolidBrush(Green))
            using (var print = new SolidBrush(Paper))
            using (var pad = new GraphicsPath())
            {
                Smooth(g);
                g.ScaleTransform(size / 64f, size / 64f);
                g.FillPath(background, tile);
                PaintToe(g, print, 17.7f, 28.4f, -29, 11);
                PaintToe(g, print, 27.4f, 21, -12, 13);
                PaintToe(g, print, 37.8f, 21.1f, 12, 13);
                PaintToe(g, print, 47.2f, 28.5f, 29, 11);

                pad.AddBezier(19.7f, 42.5f, 21.5f, 38.8f, 25.4f, 38, 27, 34.7f);
                pad.AddBezier(27, 34.7f, 29.1f, 30.6f, 34.9f, 30.6f, 37, 34.7f);
                pad.AddBezier(37, 34.7f, 38.7f, 38, 42.5f, 38.8f, 44.3f, 42.5f);
                pad.AddBezier(44.3f, 42.5f, 47.1f, 48.4f, 42.1f, 52, 37.4f, 49.8f);
                pad.AddBezier(37.4f, 49.8f, 33.9f, 48.3f, 30.1f, 48.3f, 26.6f, 49.8f);
                pad.AddBezier(26.6f, 49.8f, 21.9f, 52, 16.9f, 48.4f, 19.7f, 42.5f);
                pad.CloseFigure();
                g.FillPath(print, pad);
            }
            return icon;
        }

        private static void PaintToe(Graphics g, Brush brush, float x, float y, float angle, float length)
        {
            var previous = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            g.FillEllipse(brush, -4.2f, -length / 2, 8.4f, length);
            g.Restore(previous);
        }

        public static Icon AppIcon()
        {
            using (Bitmap iconBitmap = PawIconBitmap(48))
            {
                IntPtr rawIcon = iconBitmap.GetHicon();
                try
                {
                    using (Icon wrapper = Icon.FromHandle(rawIcon))
                        return (Icon)wrapper.Clone();
                }
                finally { DestroyIcon(rawIcon); }
            }
        }
    }

    internal sealed class PetScene : IDisposable
    {
        public const int Width = 400;
        public const int Height = 310;
        private static readonly RectangleF Square = new RectangleF(100, 24, 200, 200);
        private const double EntranceEnd = .91;
        private const double ConfrontationEnd = 1.86;
        private const double ExitEnd = 2.88;
        private const double End = 3.43;
        private const float SideSize = 167;
        private RectangleF paws;
        private Character current;
        private Character outgoing;
        private double handover = -1;

        public readonly PetMotion Motion = new PetMotion();
        public bool HasCharacter { get { return current != null; } }
        public bool IsHandingOver { get { return handover >= 0; } }

        public void SetPicture(Bitmap newPicture, bool animate)
        {
            SetCharacter(newPicture, null, animate);
        }

        public void SetCharacter(Bitmap fallbackPicture, Bitmap[] poses, bool animate)
        {
            if (fallbackPicture == null && (poses == null || poses.Length == 0 || poses[0] == null))
            {
                Character.ReleaseImages(null, poses, null);
                ClearCharacters();
                return;
            }

            var next = new Character(fallbackPicture, poses);
            if (animate && HasCharacter)
            {
                if (IsHandingOver && handover < EntranceEnd * .65 && outgoing != null)
                    current.Dispose();
                else
                {
                    ClearOutgoing();
                    outgoing = current;
                }
                handover = 0;
            }
            else
                ClearCharacters();
            current = next;
            UpdatePhotoAnchors(next.Fallback);
        }

        private void UpdatePhotoAnchors(Bitmap picture)
        {
            paws = new RectangleF(119, 24, 162, 200);
            Motion.PawTone = current.Coat;
            if (picture == null || current.HasSprites)
                return;

            // Find where a procedural foreleg should emerge from a legacy photo.
            int widest = 0;
            for (int percentage = 74; percentage <= 86; percentage += 3)
            {
                int y = picture.Height * percentage / 100;
                int left = picture.Width;
                int right = 0;
                for (int x = picture.Width / 12; x < picture.Width * 11 / 12; x += Math.Max(1, picture.Width / 60))
                {
                    if (picture.GetPixel(x, y).A < 215) continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }

                int width = right - left;
                if (width <= widest) continue;
                widest = width;
                float center = Square.X + Square.Width * (left + right) / (2 * picture.Width);
                float span = Math.Min(168, Square.Width * width / picture.Width);
                paws = new RectangleF(center - span / 2, Square.Top + Square.Height * percentage / 100f -
                    Square.Height * .82f, span, Square.Height);
            }
        }

        public void Update(double seconds)
        {
            if (IsHandingOver)
            {
                handover += Math.Max(0, seconds);
                if (handover >= End)
                {
                    ClearOutgoing();
                    handover = -1;
                }
            }
            Motion.Update(seconds);
        }

        public void Paint(Graphics g, float scale)
        {
            if (!HasCharacter) return;

            Art.Smooth(g);
            var original = g.Save();
            g.ScaleTransform(scale, scale);
            g.SetClip(new Rectangle(0, 0, Width, Height), CombineMode.Intersect);

            using (var shadow = new SolidBrush(Color.FromArgb(42, 30, 47, 38)))
                g.FillEllipse(shadow, 49, 257, 307, 27);

            if (IsHandingOver)
            {
                PaintHandover(g);
                var props = g.Save();
                float clearSpace = Ease(Progress(handover, .1, .6)) * (1f - Ease(Progress(handover, 2.75, End)));
                g.TranslateTransform(0, clearSpace * 19);
                Motion.DrawForeground(g, paws, false, false, 0, true);
                g.Restore(props);
            }
            else
            {
                int pose = Motion.CharacterPose;
                float motion = current.HasSprites ? .55f : 1f;
                float center = 200 + Motion.BodyShiftX * motion;
                float floor = current.FrontFloor + Motion.BodyShiftY * motion;
                float angle = Motion.BodyAngle * motion;
                if (current.HasSprites)
                {
                    if (pose == 1 || pose == 2)
                    {
                        floor += 3.5f;
                        if (pose == 2)
                        {
                            const float rightKeyCenter = 247f;
                            PointF? paw = current.Contact(pose, center, floor, angle);
                            if (paw.HasValue && paw.Value.X > rightKeyCenter)
                            {
                                angle += Math.Min(10, (paw.Value.X - rightKeyCenter) * .38f);
                                PointF tilted = current.Contact(pose, center, floor, angle).Value;
                                center -= Math.Max(0, Math.Min(30, tilted.X - rightKeyCenter));
                            }
                        }
                    }
                    else if (pose == 3 || pose == 4)
                    {
                        PointF mouse = Motion.MousePosition;
                        PointF target = new PointF(mouse.X - 2, mouse.Y - (pose == 4 ? 9 : 12));
                        PointF? paw = current.Contact(pose, center, floor, angle);
                        if (paw.HasValue)
                        {
                            angle += Math.Max(0, Math.Min(15, (target.Y - paw.Value.Y) * .56f));
                            PointF tilted = current.Contact(pose, center, floor, angle).Value;
                            center += Math.Max(-13, Math.Min(36, target.X - tilted.X));
                            floor += Math.Max(-6, Math.Min(13, target.Y - tilted.Y));
                        }
                    }
                    Motion.DrawForeground(g, paws, false, false, pose, false, current.Contact(pose, center, floor, angle));
                }
                PaintActor(g, current, pose, center, floor, current.FrontSize, false, angle);
                if (!current.HasSprites)
                    Motion.DrawForeground(g, paws, false);
            }

            g.Restore(original);
        }

        private void PaintHandover(Graphics g)
        {
            float previousX = 199 + outgoing.NoseOffset(SideSize) + 7;
            float incomingX = 201 - current.NoseOffset(SideSize) - 7;
            const float sideFloor = 235;
            if (handover < EntranceEnd)
            {
                float walkthrough = Progress(handover, .01, EntranceEnd);
                float reverse = Ease(Progress(handover, .18, EntranceEnd));
                int outgoingPose = handover < .25 ? 0 : WalkPose(handover - .2);
                float previousFloor = Lerp(outgoing.FrontFloor, sideFloor, reverse);
                float previousSize = Lerp(outgoing.FrontSize, SideSize, reverse);
                PaintActor(g, outgoing, outgoingPose, Lerp(200, previousX, reverse), previousFloor,
                    previousSize, outgoingPose != 0, outgoingPose == 0 ? 0 : -WalkTilt(handover));
                PaintActor(g, current, WalkPose(handover), Lerp(-93, incomingX, EaseOut(walkthrough)),
                    sideFloor + WalkLift(handover) * (1 - walkthrough), SideSize, false, WalkTilt(handover));
                return;
            }

            if (handover < ConfrontationEnd)
            {
                float challenge = Progress(handover, EntranceEnd, ConfrontationEnd);
                float push = (float)Math.Sin(challenge * Math.PI) * 3;
                float shudder = (float)Math.Sin(challenge * 35) * 1.2f;
                PaintActor(g, outgoing, 5, previousX - push + shudder, sideFloor, SideSize, true, -shudder);
                PaintActor(g, current, 5, incomingX + push - shudder, sideFloor, SideSize, false, shudder);
                DrawHissMarks(g, challenge);
                return;
            }

            if (handover < ExitEnd)
            {
                double stride = handover - ConfrontationEnd;
                float leave = Ease(Progress(handover, ConfrontationEnd + .06, ExitEnd - .12));
                if (leave < 1)
                    PaintActor(g, outgoing, WalkPose(stride), Lerp(previousX, 498, leave),
                        sideFloor + WalkLift(stride), SideSize, false, WalkTilt(stride));

                float takeSeat = Ease(Progress(handover, ConfrontationEnd + .26, ExitEnd));
                PaintActor(g, current, takeSeat > 0 ? WalkPose(handover + .1) : 5, Lerp(incomingX, 200, takeSeat),
                    sideFloor + WalkLift(handover + .1) * (float)Math.Sin(takeSeat * Math.PI), SideSize, false,
                    takeSeat > 0 ? WalkTilt(handover + .1) * (1 - takeSeat) : 0);
                return;
            }

            float settle = Ease(Progress(handover, ExitEnd, End - .08));
            PaintActor(g, current, handover > End - .22 && handover < End - .05 ? 8 : 0, 200,
                Lerp(sideFloor, current.FrontFloor, settle), Lerp(185, current.FrontSize, settle), false, 0);
        }

        private void PaintActor(Graphics g, Character character, int pose, float center, float floor,
            float size, bool facingLeft, float angle)
        {
            var before = g.Save();
            g.TranslateTransform(center, floor - size * .25f);
            g.RotateTransform(angle);
            if (facingLeft) g.ScaleTransform(-1, 1);
            var bounds = new RectangleF(-size / 2, -size * .75f, size, size);
            bool side = pose >= 5 && pose <= 7;
            Bitmap body = side ? character.Side(pose) : character.Pose(pose);
            if (body == null)
            {
                body = character.Pose(0) ?? character.Fallback;
                if (character.Pose(0) == null)
                {
                    using (GraphicsPath mask = Art.Rounded(bounds, size * .095f))
                        g.SetClip(mask, CombineMode.Intersect);
                }
            }
            if (body != null)
                g.DrawImage(body, bounds, new RectangleF(0, 0, body.Width, body.Height), GraphicsUnit.Pixel);
            g.Restore(before);
        }

        private static void DrawHissMarks(Graphics g, float elapsed)
        {
            float pulse = (float)Math.Sin(elapsed * Math.PI) * (.7f + .3f * (float)Math.Sin(elapsed * 28));
            using (var ink = new Pen(Color.FromArgb((int)(255 * pulse), 196, 88, 51), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var outline = new Pen(Color.FromArgb((int)(250 * pulse), 255, 236, 186), 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                PointF[] center = { new PointF(200, 145), new PointF(196, 133), new PointF(202, 134), new PointF(200, 120) };
                g.DrawLines(outline, center);
                g.DrawLine(outline, 188, 145, 182, 136);
                g.DrawLine(outline, 212, 145, 218, 136);
                g.DrawLines(ink, center);
                g.DrawLine(ink, 188, 145, 182, 136);
                g.DrawLine(ink, 212, 145, 218, 136);
            }
        }

        private static float Progress(double now, double start, double end)
        {
            return (float)Math.Max(0, Math.Min(1, (now - start) / (end - start)));
        }

        private static float Ease(float t) { return t * t * (3 - 2 * t); }
        private static float EaseOut(float t) { return t * (2 - t); }
        private static float Lerp(float from, float to, float t) { return from + (to - from) * t; }
        private static int WalkPose(double seconds) { return 6 + ((int)(seconds * 9) & 1); }
        private static float WalkLift(double seconds) { return -3 * (float)Math.Abs(Math.Sin(seconds * 9 * Math.PI)); }
        private static float WalkTilt(double seconds) { return 1.45f * (float)Math.Sin(seconds * 9 * Math.PI); }

        private void ClearOutgoing()
        {
            if (outgoing == null) return;
            outgoing.Dispose();
            outgoing = null;
        }

        private void ClearCharacters()
        {
            ClearOutgoing();
            if (current != null) { current.Dispose(); current = null; }
            handover = -1;
        }

        public void Dispose() { ClearCharacters(); }

        private sealed class Character : IDisposable
        {
            public readonly Bitmap Fallback;
            private readonly Bitmap[] poses;
            private readonly Bitmap[] legacySides = new Bitmap[3];
            private readonly float nose;
            private readonly PointF?[] contacts = new PointF?[5];
            public readonly Color Coat;

            public Character(Bitmap picture, Bitmap[] poses)
            {
                Fallback = picture;
                this.poses = poses;
                Coat = FindCoat(picture ?? Pose(0));
                Color? accent = FindLightAccent(picture ?? Pose(0), Coat);
                for (int i = 0; i < legacySides.Length; i++)
                    if (Pose(5 + i) == null) legacySides[i] = Art.PhotoSide(300, 5 + i, Coat, accent);
                nose = FindNose(Side(5));
                if (HasSprites)
                {
                    contacts[1] = FindTypingPaw(Pose(1), Pose(0), false);
                    contacts[2] = FindTypingPaw(Pose(2), Pose(0), true);
                    contacts[3] = FindMousePaw(Pose(3));
                    contacts[4] = FindMousePaw(Pose(4));
                }
            }

            public bool HasSprites { get { return Pose(0) != null; } }
            public float FrontSize { get { return HasSprites ? 228 : 200; } }
            public float FrontFloor { get { return HasSprites ? 239 : 224; } }

            public Bitmap Pose(int index)
            {
                return poses != null && index < poses.Length ? poses[index] : null;
            }

            public Bitmap Side(int index) { return Pose(index) ?? legacySides[index - 5]; }

            public float NoseOffset(float size) { return size * nose; }

            public PointF? Contact(int pose, float center, float floor, float angle)
            {
                if (pose >= contacts.Length || !contacts[pose].HasValue) return null;
                PointF contact = contacts[pose].Value;
                float x = (contact.X - .5f) * FrontSize;
                float y = (contact.Y - .75f) * FrontSize;
                float cosine = (float)Math.Cos(angle * Math.PI / 180);
                float sine = (float)Math.Sin(angle * Math.PI / 180);
                return new PointF(center + x * cosine - y * sine, floor - FrontSize * .25f + x * sine + y * cosine);
            }

            private static PointF? FindTypingPaw(Bitmap frame, Bitmap idle, bool right)
            {
                if (frame == null) return null;
                int width = frame.Width;
                int height = frame.Height;
                int stride = Math.Max(1, Math.Min(width, height) / 90);
                int begin = (int)(width * (right ? .50f : .19f));
                int end = (int)(width * (right ? .94f : .54f));
                int startY = (int)(height * .85f);
                float totalX = 0, totalY = 0, totalWeight = 0;
                for (int y = startY; y < height; y += stride)
                for (int x = begin; x < end; x += stride)
                {
                    if (frame.GetPixel(x, y).A < 185 || idle.GetPixel(x * idle.Width / width, y * idle.Height / height).A > 100)
                        continue;
                    float weight = 1 + (y - startY) / (float)(height - startY);
                    totalX += x * weight;
                    totalY += y * weight;
                    totalWeight += weight;
                }
                return totalWeight > 6 ? new PointF(totalX / totalWeight / width, totalY / totalWeight / height) :
                    new PointF(right ? .67f : .32f, .94f);
            }

            private static PointF? FindMousePaw(Bitmap frame)
            {
                if (frame == null) return null;
                int width = frame.Width;
                int height = frame.Height;
                int stride = Math.Max(1, Math.Min(width, height) / 110);
                int startY = height * 47 / 100;
                for (int x = width - 1; x > width * .60f; x -= stride)
                {
                    int solid = 0;
                    for (int y = startY; y < height; y += stride)
                        if (frame.GetPixel(x, y).A >= 190) solid++;
                    if (solid < 4) continue;

                    int stripX = Math.Max(0, x - width / 24);
                    int left = Math.Max(0, stripX - width / 30);
                    int count = 0, vertical = 0;
                    for (int k = left; k < stripX; k += stride)
                    for (int j = startY; j < height; j += stride)
                    {
                        if (frame.GetPixel(k, j).A < 190) continue;
                        vertical += j;
                        count++;
                    }
                    if (count > 0) return new PointF(stripX / (float)width, vertical / (float)count / height);
                }
                return new PointF(.88f, .91f);
            }

            private static float FindNose(Bitmap side)
            {
                if (side == null) return .405f;
                int stride = Math.Max(1, side.Width / 100);
                for (int x = side.Width - 1; x > side.Width * .65f; x -= stride)
                {
                    for (int y = side.Height / 4; y < side.Height * .82f; y += stride)
                        if (side.GetPixel(x, y).A >= 150)
                            return x / (float)side.Width - .5f;
                }
                return .37f;
            }

            private static Color FindCoat(Bitmap picture)
            {
                const int steps = 12;
                int r = 0, g = 0, b = 0, count = 0;
                if (picture != null)
                {
                    for (int x = 4; x < 9; x++)
                    for (int y = 8; y < 11; y++)
                    {
                        if (x == 6 && y == 8) continue;
                        Color c = picture.GetPixel(picture.Width * x / steps, picture.Height * y / steps);
                        if (c.A < 200) continue;
                        r += c.R; g += c.G; b += c.B; count++;
                    }
                }
                return count > 0 ? Color.FromArgb(r / count, g / count, b / count) : Color.FromArgb(122, 115, 112);
            }

            private static Color? FindLightAccent(Bitmap picture, Color coat)
            {
                if (picture == null) return null;
                int total = 0, red = 0, green = 0, blue = 0;
                for (int x = 5; x <= 7; x++)
                for (int y = 6; y <= 9; y++)
                {
                    Color c = picture.GetPixel(picture.Width * x / 12, picture.Height * y / 12);
                    if (c.A < 200 || c.GetBrightness() < coat.GetBrightness() + .18f) continue;
                    total++;
                    red += c.R; green += c.G; blue += c.B;
                }
                return total >= 2 ? (Color?)Color.FromArgb(red / total, green / total, blue / total) : null;
            }

            public void Dispose()
            {
                ReleaseImages(Fallback, poses, legacySides);
            }

            public static void ReleaseImages(Bitmap picture, Bitmap[] frames, Bitmap[] sideFrames)
            {
                var images = new HashSet<Bitmap>();
                if (picture != null) images.Add(picture);
                if (frames != null)
                    foreach (Bitmap bitmap in frames)
                        if (bitmap != null) images.Add(bitmap);
                if (sideFrames != null)
                    foreach (Bitmap bitmap in sideFrames)
                        if (bitmap != null) images.Add(bitmap);
                foreach (Bitmap bitmap in images) bitmap.Dispose();
            }
        }
    }

    internal sealed class PetWindow : Form
    {
        private readonly PetScene scene;
        private bool clickThrough;
        private Point? dragStart;
        private Point windowStart;
        private bool moved;
        private Bitmap surface;
        private IntPtr memory;
        private IntPtr dib;
        private IntPtr oldBitmap;

        public event Action<Point> PositionChanged;

        public PetWindow(PetScene scene)
        {
            this.scene = scene;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Text = "猫咪陪班桌宠";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams args = base.CreateParams;
                args.ExStyle |= 0x80000 | 0x80 | 0x08000000; // Layered, tool window, no activation.
                if (clickThrough) args.ExStyle |= 0x20;
                return args;
            }
        }

        public void SetClickThrough(bool enable)
        {
            if (clickThrough == enable) return;
            clickThrough = enable;
            if (IsHandleCreated) UpdateStyles();
        }

        public void ResizePet(int width)
        {
            ClientSize = new Size(width, (int)Math.Round(width * PetScene.Height / (double)PetScene.Width));
        }

        public void KeepOnScreen()
        {
            Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
            var visible = Rectangle.Intersect(area, Bounds);
            if (visible.Width < 90 || visible.Height < 90)
            {
                Location = DefaultPosition();
                area = Screen.FromRectangle(Bounds).WorkingArea;
            }

            int rightmost = Math.Max(area.Left, area.Right - Width);
            int bottommost = Math.Max(area.Top, area.Bottom - Height);
            Location = new Point(Math.Max(area.Left, Math.Min(Left, rightmost)),
                Math.Max(area.Top, Math.Min(Top, bottommost)));
        }

        public Point DefaultPosition()
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            return new Point(area.Right - Width - 18, area.Bottom - Height - 16);
        }

        public bool Render()
        {
            if (!Visible || !IsHandleCreated) return false;
            if (surface == null || surface.Size != ClientSize)
            {
                ReleaseSurface();
                if (!CreateSurface()) return false;
            }

            using (Graphics g = Graphics.FromImage(surface))
            {
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;
                scene.Paint(g, ClientSize.Width / (float)PetScene.Width);
            }

            var destination = new XY(Left, Top);
            var size = new XY(surface.Width, surface.Height);
            var source = new XY(0, 0);
            var blend = new Blend { Opacity = 255, AlphaFormat = 1 };
            return UpdateLayeredWindow(Handle, IntPtr.Zero, ref destination, ref size, memory,
                ref source, 0, ref blend, 2);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragStart = Cursor.Position;
            windowStart = Location;
            moved = false;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragStart.HasValue || !Capture) return;
            Point cursor = Cursor.Position;
            int dx = cursor.X - dragStart.Value.X;
            int dy = cursor.Y - dragStart.Value.Y;
            moved = moved || Math.Abs(dx) + Math.Abs(dy) > 3;
            if (moved) Location = new Point(windowStart.X + dx, windowStart.Y + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            Capture = false;
            dragStart = null;
            if (moved && PositionChanged != null) PositionChanged(Location);
        }

        private bool CreateSurface()
        {
            if (ClientSize.Width == 0 || ClientSize.Height == 0) return false;
            var info = new BitmapInfo {
                HeaderSize = 40, Width = ClientSize.Width, Height = -ClientSize.Height,
                Planes = 1, BitCount = 32
            };
            IntPtr bits;
            memory = CreateCompatibleDC(IntPtr.Zero);
            dib = CreateDIBSection(memory, ref info, 0, out bits, IntPtr.Zero, 0);
            if (memory == IntPtr.Zero || dib == IntPtr.Zero || bits == IntPtr.Zero)
            {
                ReleaseSurface();
                return false;
            }

            oldBitmap = SelectObject(memory, dib);
            surface = new Bitmap(ClientSize.Width, ClientSize.Height, ClientSize.Width * 4,
                PixelFormat.Format32bppPArgb, bits);
            return true;
        }

        private void ReleaseSurface()
        {
            if (surface != null) surface.Dispose();
            if (oldBitmap != IntPtr.Zero) SelectObject(memory, oldBitmap);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (memory != IntPtr.Zero) DeleteDC(memory);
            surface = null;
            oldBitmap = dib = memory = IntPtr.Zero;
        }

        protected override void Dispose(bool disposing)
        {
            ReleaseSurface();
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)] private struct XY
        {
            public int X, Y;
            public XY(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend
        {
            public byte Operation, Flags, Opacity, AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo
        {
            public int HeaderSize, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr device);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr device, ref BitmapInfo header,
            uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr device, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr device);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr window,
            IntPtr screen, ref XY destination, ref XY size, IntPtr sourceDc, ref XY source,
            int colorKey, ref Blend blend, int flags);
    }
}
