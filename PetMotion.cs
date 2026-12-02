using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PocketCat
{
    internal sealed class PetMotion
    {
        private const float KeyDuration = 0.27f;
        private const float ClickDuration = 0.29f;
        private const int RestMouseX = 295;
        private const int RestMouseY = 217;
        private static readonly float[] DemoTimes = { .25f, .52f, .78f, 1.06f, 1.34f, 1.74f, 2.01f, 2.30f, 2.52f };
        private static readonly Color Pine = Color.FromArgb(30, 68, 63);
        private static readonly Color Teal = Color.FromArgb(15, 118, 110);
        private static readonly Color Mint = Color.FromArgb(128, 216, 189);
        private static readonly Color Ivory = Color.FromArgb(255, 247, 224);
        private static readonly Color Sand = Color.FromArgb(222, 215, 187);

        private float clock;
        private float leftKey;
        private float rightKey;
        private float mouseClick;
        private float mouseReach;
        private float mouseX;
        private float mouseY;
        private float targetX;
        private float targetY;
        private float demoClock = -1f;
        private int demoStep;
        private int leftKeyIndex;
        private int rightKeyIndex;
        private bool rightClick;

        public float BodyShiftX { get; private set; }
        public float BodyShiftY { get; private set; }
        public float BodyAngle { get; private set; }
        public float MouseShiftX { get { return mouseX; } }
        public PointF MousePosition { get { return new PointF(RestMouseX + mouseX * .64f, RestMouseY + mouseY * .62f); } }
        public Color? PawTone { get; set; }

        public int CharacterPose
        {
            get
            {
                if (mouseClick > .095f && mouseClick + .035f >= Math.Max(leftKey, rightKey)) return 4;
                if (leftKey > .09f || rightKey > .09f) return leftKey > rightKey ? 1 : 2;
                if (mouseReach > .12f) return 3;
                return clock % 4.2f > 4.025f ? 8 : 0;
            }
        }

        public void Type(bool right)
        {
            if (right)
            {
                rightKey = KeyDuration;
                rightKeyIndex = (rightKeyIndex + 7) % 20;
            }
            else
            {
                leftKey = KeyDuration;
                leftKeyIndex = (leftKeyIndex + 7) % 20;
            }
        }

        public void MoveMouse(int dx, int dy)
        {
            if (dx == 0 && dy == 0)
                return;

            targetX = Limit(targetX + dx * .23f, -13, 13);
            targetY = Limit(targetY + dy * .20f, -9, 9);
            mouseReach = .57f;
        }

        public void ClickMouse(bool right)
        {
            rightClick = right;
            mouseClick = ClickDuration;
            mouseReach = .62f;
        }

        public void PresetDemo()
        {
            demoClock = 0;
            demoStep = 0;
            leftKey = rightKey = mouseClick = mouseReach = 0;
            targetX = targetY = mouseX = mouseY = 0;
        }

        public void Update(double seconds)
        {
            float dt = (float)Math.Max(0, Math.Min(.1, seconds));
            clock = (clock + dt) % 120f;
            leftKey = Math.Max(0, leftKey - dt);
            rightKey = Math.Max(0, rightKey - dt);
            mouseClick = Math.Max(0, mouseClick - dt);
            mouseReach = Math.Max(0, mouseReach - dt);
            AdvanceDemo(dt);

            float returnRate = 1f - (float)Math.Exp(-dt * (mouseReach > .18f ? 1.5 : 7));
            targetX += (0 - targetX) * returnRate;
            targetY += (0 - targetY) * returnRate;
            float follow = 1f - (float)Math.Exp(-dt * 19);
            mouseX += (targetX - mouseX) * follow;
            mouseY += (targetY - mouseY) * follow;

            float left = Tap(leftKey);
            float right = Tap(rightKey);
            float reach = Smooth(Math.Min(mouseReach / .25f, 1));
            float breathing = (float)Math.Sin(clock * 2.0943951f);
            BodyShiftX += ((right - left) * 2.6f + reach * 5.3f - BodyShiftX) * follow;
            BodyShiftY += (breathing * 1.35f + (left + right) * 2.8f + reach * 1.4f - BodyShiftY) * follow;
            BodyAngle += ((right - left) * 2.2f + reach * 3.5f - BodyAngle) * follow;
        }

        private void AdvanceDemo(float dt)
        {
            if (demoClock < 0)
                return;

            demoClock += dt;
            while (demoStep < DemoTimes.Length && demoClock >= DemoTimes[demoStep])
            {
                switch (demoStep)
                {
                    case 0: Type(false); break;
                    case 1: Type(true); break;
                    case 2: Type(false); break;
                    case 3: Type(true); break;
                    case 4: Type(false); break;
                    case 5: MoveMouse(55, -28); break;
                    case 6: MoveMouse(-70, 45); break;
                    case 7: ClickMouse(false); break;
                    case 8: ClickMouse(true); break;
                }
                demoStep++;
            }

            if (demoStep == DemoTimes.Length)
                demoClock = -1;
        }

        public void DrawForeground(Graphics g, RectangleF photoArea, bool darkPhoto, bool drawPaws = true,
            int drawnPose = 0, bool handover = false, PointF? pawContact = null)
        {
            float left = handover ? 0 : Tap(leftKey);
            float right = handover ? 0 : Tap(rightKey);
            float reach = handover ? 0 : Smooth(Math.Min(mouseReach / .25f, 1));
            float click = handover ? 0 : Smooth(mouseClick / ClickDuration);
            PointF leftTarget = DrawKeyboard(g, left, right, drawnPose, pawContact);
            PointF rightTarget = BoardPoint((5 + rightKeyIndex % 5 + .5f) / 11, (.5f + rightKeyIndex / 5) / 4);
            PointF mouseTarget = DrawMouse(g, reach, click, handover);
            if (!drawPaws)
                return;

            float center = photoArea.Left + photoArea.Width * .5f;
            float shoulderOffset = Limit(photoArea.Width * .28f, 28, 58);
            float shoulderY = Limit(photoArea.Top + photoArea.Height * .82f, 152, 191) + BodyShiftY;
            PointF leftShoulder = new PointF(center - shoulderOffset + BodyShiftX, shoulderY);
            PointF rightShoulder = new PointF(center + shoulderOffset + BodyShiftX, shoulderY);

            DrawReachingPaw(g, leftShoulder, leftTarget, left, darkPhoto);
            float mouseWeight = reach * (1 - Smooth(Math.Min(1, right * 2)));
            float rightReach = Math.Max(right, mouseWeight);
            float balance = right + mouseWeight > 0 ? mouseWeight / (right + mouseWeight) : 0;
            PointF target = new PointF(rightTarget.X + (mouseTarget.X - rightTarget.X) * balance,
                rightTarget.Y + (mouseTarget.Y - rightTarget.Y) * balance);
            DrawReachingPaw(g, rightShoulder, target, rightReach, darkPhoto);
        }

        private PointF DrawKeyboard(Graphics g, float left, float right, int drawnPose, PointF? pawContact)
        {
            PointF[] underside = { new PointF(91, 225), new PointF(253, 220), new PointF(266, 261), new PointF(75, 271) };
            PointF[] surface = { new PointF(91, 221), new PointF(253, 216), new PointF(266, 256), new PointF(75, 265) };
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(29, Pine)))
                g.FillEllipse(shadow, 70, 249, 204, 28);
            using (SolidBrush chassis = new SolidBrush(Pine))
                g.FillPolygon(chassis, underside);
            using (LinearGradientBrush deck = new LinearGradientBrush(new RectangleF(75, 216, 191, 50), Color.FromArgb(56, 123, 113), Teal, 80))
                g.FillPolygon(deck, surface);
            using (Pen edge = new Pen(Color.FromArgb(175, 179, 231, 207), 1.1f))
                g.DrawLines(edge, new[] { surface[3], surface[0], surface[1] });

            int leftColumn = leftKeyIndex % 5;
            int leftRow = leftKeyIndex / 5;
            int rightColumn = 5 + rightKeyIndex % 5;
            int rightRow = rightKeyIndex / 5;
            if (drawnPose != 0)
            {
                leftColumn = 3;
                rightColumn = 9;
                leftRow = rightRow = 0;
                if (drawnPose != 1) left = 0;
                if (drawnPose != 2) right = 0;
                if (pawContact.HasValue && drawnPose == 1)
                    FindClosestKey(pawContact.Value, 0, 5, out leftColumn, out leftRow);
                if (pawContact.HasValue && drawnPose == 2)
                    FindClosestKey(pawContact.Value, 5, 11, out rightColumn, out rightRow);
            }
            using (SolidBrush keySide = new SolidBrush(Color.FromArgb(201, 199, 174)))
            using (SolidBrush keyTop = new SolidBrush(Ivory))
            using (SolidBrush accentKey = new SolidBrush(Color.FromArgb(206, 230, 200)))
            using (SolidBrush activeKey = new SolidBrush(Mint))
            using (SolidBrush switchKey = new SolidBrush(Color.FromArgb(248, 186, 131)))
            {
                for (int row = 0; row < 4; row++)
                {
                    for (int col = 0; col < 11; col++)
                    {
                        float depth = 0;
                        if (row == leftRow && col == leftColumn)
                            depth = left;
                        if (row == rightRow && col == rightColumn)
                            depth = right;

                        Brush face = depth > .25f ? activeKey : keyTop;
                        if ((col == 0 || col == 10 || row == 3) && depth <= .25f)
                            face = accentKey;
                        if (col == 0 && row == 0 && depth <= .25f)
                            face = switchKey;
                        DrawKey(g, keySide, face, col, row, depth);
                    }
                }
            }

            return BoardPoint((leftColumn + .5f) / 11, (leftRow + .5f) / 4);
        }

        private static void FindClosestKey(PointF contact, int start, int end, out int column, out int row)
        {
            column = start;
            row = 0;
            float closest = float.MaxValue;
            for (int j = 0; j < 4; j++)
            for (int i = start; i < end; i++)
            {
                PointF point = BoardPoint((i + .4f) / 11, (j + .37f) / 4);
                float x = point.X - contact.X;
                float y = point.Y - contact.Y;
                float distance = x * x + y * y;
                if (distance >= closest) continue;
                closest = distance;
                column = i;
                row = j;
            }
        }

        private static void DrawKey(Graphics g, Brush baseShade, Brush face, int column, int row, float press)
        {
            float u = column / 11f;
            float v = row / 4f;
            float right = u + .073f;
            float bottom = v + .177f;
            PointF[] points = { BoardPoint(u, v), BoardPoint(right, v), BoardPoint(right, bottom), BoardPoint(u, bottom) };

            for (int i = 0; i < points.Length; i++)
                points[i].Y += 2.1f;
            g.FillPolygon(baseShade, points);
            for (int i = 0; i < points.Length; i++)
                points[i].Y -= 2.0f - press * 1.7f;
            g.FillPolygon(face, points);
        }

        private static PointF BoardPoint(float u, float v)
        {
            float nearX = 100 + u * 149;
            float farX = 85 + u * 170;
            float nearY = 225 - u * 5;
            float farY = 260 - u * 8;
            return new PointF(nearX + (farX - nearX) * v, nearY + (farY - nearY) * v);
        }

        private PointF DrawMouse(Graphics g, float reach, float click, bool handover)
        {
            using (GraphicsPath pad = RoundBox(new RectangleF(268, 195, 71, 57), 15))
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(28, Pine)))
            using (SolidBrush felt = new SolidBrush(Color.FromArgb(192, 145, 198, 174)))
            using (Pen stitch = new Pen(Color.FromArgb(148, 240, 246, 217), 1.15f))
            {
                g.FillEllipse(shadow, 263, 238, 81, 19);
                g.FillPath(felt, pad);
                g.DrawPath(stitch, pad);
            }

            float shiftX = handover ? 0 : mouseX;
            PointF center = handover ? new PointF(RestMouseX, RestMouseY) : MousePosition;
            float x = center.X;
            float y = center.Y + click;
            GraphicsState state = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(-11 - shiftX * .42f);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(74, Pine)))
            using (GraphicsPath shell = RoundBox(new RectangleF(-14, -17, 28, 38), 12))
            using (LinearGradientBrush plastic = new LinearGradientBrush(new RectangleF(-14, -17, 28, 38), Ivory, Sand, 85))
            using (Pen seams = new Pen(Color.FromArgb(119, 124, 127, 97), 1.05f))
            using (SolidBrush wheel = new SolidBrush(reach > .3f ? Teal : Pine))
            {
                g.FillEllipse(shadow, -14, 9, 30, 15);
                g.FillPath(plastic, shell);
                if (click > 0)
                {
                    float side = rightClick ? 2 : -12;
                    using (GraphicsPath button = RoundBox(new RectangleF(side, -15, 10, 13), 4))
                    using (SolidBrush highlight = new SolidBrush(Color.FromArgb((int)(click * 230), Mint)))
                        g.FillPath(highlight, button);
                }

                g.DrawLine(seams, 0, -16, 0, -2);
                g.DrawArc(seams, -12, -8, 24, 10, 8, 164);
                g.FillEllipse(wheel, -2, -14, 4, 8);
            }
            g.Restore(state);

            if (click > 0)
            {
                float radius = 13 + (1 - click) * 17;
                using (Pen ripple = new Pen(Color.FromArgb((int)(click * 169), Teal), 2f))
                    g.DrawEllipse(ripple, x - radius, y - radius * .63f, radius * 2, radius * 1.26f);
            }
            return new PointF(x - 1, y - 7);
        }

        private void DrawReachingPaw(Graphics g, PointF shoulder, PointF target, float extend, bool dark)
        {
            if (extend < .035f)
                return;

            float travel = .46f + .54f * extend;
            PointF paw = new PointF(shoulder.X + (target.X - shoulder.X) * travel,
                shoulder.Y + (target.Y - shoulder.Y) * travel + 3 * extend);
            float dx = paw.X - shoulder.X;
            float dy = paw.Y - shoulder.Y;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 1)
                return;

            GraphicsState state = g.Save();
            g.TranslateTransform(shoulder.X, shoulder.Y);
            g.RotateTransform((float)(Math.Atan2(dy, dx) * 180 / Math.PI));
            int opacity = (int)(255 * Smooth(Math.Min(1, extend * 2.3f)));
            Color upper = dark ? Color.FromArgb(135, 115, 98) : Color.FromArgb(244, 226, 193);
            Color lower = dark ? Color.FromArgb(83, 69, 63) : Color.FromArgb(186, 147, 114);
            Color line = dark ? Color.FromArgb(62, 49, 45) : Color.FromArgb(158, 111, 83);
            if (PawTone.HasValue)
            {
                upper = Mix(PawTone.Value, Ivory, .18f);
                lower = Mix(PawTone.Value, Color.FromArgb(40, 29, 26), .25f);
                line = Mix(PawTone.Value, Color.FromArgb(54, 34, 25), .39f);
            }
            using (GraphicsPath silhouette = new GraphicsPath())
            using (LinearGradientBrush fur = new LinearGradientBrush(new PointF(-9, 0), new PointF(length + 14, 0), Color.FromArgb(0, upper), Color.FromArgb(opacity, upper)))
            using (LinearGradientBrush shade = new LinearGradientBrush(new PointF(-9, 0), new PointF(length + 14, 0), Color.FromArgb(0, lower), Color.FromArgb(opacity * 3 / 4, lower)))
            using (Pen border = new Pen(shade, 1.55f))
            using (Pen toeMark = new Pen(Color.FromArgb(opacity / 2, line), 1.2f))
            {
                ColorBlend coat = new ColorBlend(4);
                coat.Positions = new[] { 0f, .32f, .85f, 1f };
                coat.Colors = new[] { Color.FromArgb(0, upper), Color.FromArgb(opacity, Mix(upper, lower, .45f)),
                    Color.FromArgb(opacity, upper), Color.FromArgb(opacity, lower) };
                fur.InterpolationColors = coat;
                silhouette.StartFigure();
                silhouette.AddBezier(-5, -7, length * .30f, -6, length * .65f, -8, length - 6, -11);
                silhouette.AddBezier(length - 6, -11, length + 17, -16, length + 17, 12, length - 2, 12);
                silhouette.AddBezier(length - 2, 12, length * .61f, 12, length * .32f, 7, -5, 6);
                silhouette.AddBezier(-5, 6, -8, 6, -8, -7, -5, -7);
                silhouette.CloseFigure();
                g.FillPath(fur, silhouette);
                g.DrawPath(border, silhouette);
                g.DrawBezier(toeMark, length + 9.5f, -4.4f, length + 8.2f, -4.7f, length + 6.5f, -4.3f, length + 5.1f, -3.8f);
                g.DrawBezier(toeMark, length + 10f, 3.4f, length + 8.4f, 3.4f, length + 6.8f, 3.8f, length + 5.5f, 4.3f);
            }
            g.Restore(state);
        }

        private static GraphicsPath RoundBox(RectangleF box, float radius)
        {
            float d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(box.X, box.Y, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static float Tap(float remaining)
        {
            if (remaining <= 0)
                return 0;

            float elapsed = KeyDuration - remaining;
            if (elapsed < .047f)
                return Smooth(.42f + .58f * elapsed / .047f);
            return Smooth(remaining / (KeyDuration - .047f));
        }

        private static float Smooth(float value)
        {
            value = Limit(value, 0, 1);
            return value * value * (3 - 2 * value);
        }

        private static float Limit(float value, float minimum, float maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static Color Mix(Color color, Color goal, float amount)
        {
            return Color.FromArgb((int)(color.R + (goal.R - color.R) * amount),
                (int)(color.G + (goal.G - color.G) * amount),
                (int)(color.B + (goal.B - color.B) * amount));
        }
    }
}
