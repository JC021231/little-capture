using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LittleCapture
{
    internal static class Art
    {
        internal static readonly Color Paper = Color.FromArgb(255, 252, 247);
        internal static readonly Color Sage = Color.FromArgb(89, 113, 95);
        internal static readonly Color Selected = Color.FromArgb(232, 239, 228);
        internal static readonly Color Border = Color.FromArgb(225, 221, 211);
        internal const int PinFrameWidth = 5;
        private static readonly Color[] GrayFrame = {
            Color.FromArgb(210, 214, 220), Color.FromArgb(187, 193, 202), Color.FromArgb(166, 174, 185),
            Color.FromArgb(146, 154, 166), Color.FromArgb(128, 137, 150)
        };
        private static readonly Color[] BlueFrame = {
            Color.FromArgb(203, 218, 238), Color.FromArgb(169, 201, 241), Color.FromArgb(133, 182, 244),
            Color.FromArgb(97, 160, 242), Color.FromArgb(63, 135, 233)
        };

        internal static void DrawPinFrame(Graphics g, Rectangle image, bool active)
        {
            Color[] colors = active ? BlueFrame : GrayFrame;
            for (int i = 0; i < colors.Length; i++)
            {
                Rectangle edge = Rectangle.Inflate(image, PinFrameWidth - i, PinFrameWidth - i);
                using (var pen = new Pen(colors[i])) g.DrawRectangle(pen, edge.X, edge.Y, edge.Width - 1, edge.Height - 1);
            }
        }

        internal static GraphicsPath Round(RectangleF rect, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            p.AddArc(rect.X, rect.Y, d, d, 180, 90);
            p.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            p.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        internal static void Glyph(Graphics g, string name, RectangleF box, Color color)
        {
            var state = g.Save();
            g.TranslateTransform(box.X, box.Y); g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var p = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (name == "rectangle") using (var r = Round(new RectangleF(3, 5, 18, 14), 2)) g.DrawPath(p, r);
                else if (name == "ellipse") g.DrawEllipse(p, 3, 4, 18, 16);
                else if (name == "arrow") { g.DrawLine(p, 4, 20, 20, 4); g.DrawLines(p, new[] { new Point(10, 4), new Point(20, 4), new Point(20, 14) }); }
                else if (name == "pen") { g.DrawPolygon(p, new[] { new Point(4, 16), new Point(16, 4), new Point(20, 8), new Point(8, 20), new Point(3, 21) }); g.DrawLine(p, 13, 7, 17, 11); }
                else if (name == "text") { g.DrawLine(p, 4, 5, 20, 5); g.DrawLine(p, 12, 5, 12, 20); g.DrawLine(p, 8, 20, 16, 20); g.DrawLine(p, 4, 5, 4, 8); g.DrawLine(p, 20, 5, 20, 8); }
                else if (name == "undo") { g.DrawLines(p, new[] { new Point(8, 4), new Point(3, 9), new Point(8, 14) }); g.DrawLine(p, 3, 9, 14, 9); g.DrawArc(p, 9, 9, 12, 12, -90, 180); g.DrawLine(p, 15, 21, 11, 21); }
                else if (name == "rotate") { g.DrawArc(p, 4, 4, 16, 16, 0, 315); g.DrawLines(p, new[] { new Point(18, 2), new Point(18, 7), new Point(13, 7) }); }
                else if (name == "save") { g.DrawLine(p, 12, 3, 12, 15); g.DrawLines(p, new[] { new Point(7, 10), new Point(12, 15), new Point(17, 10) }); g.DrawLines(p, new[] { new Point(4, 15), new Point(4, 21), new Point(20, 21), new Point(20, 15) }); }
                else if (name == "check") g.DrawLines(p, new[] { new Point(4, 12), new Point(10, 18), new Point(20, 6) });
                else if (name == "pin")
                {
                    g.DrawPolygon(p, new[] { new Point(15, 3), new Point(21, 9), new Point(18, 10), new Point(15, 13), new Point(14, 17), new Point(7, 10), new Point(11, 9), new Point(14, 6) });
                    g.DrawLine(p, 10, 14, 3, 21);
                }
                else if (name == "close") { g.DrawLine(p, 6, 6, 18, 18); g.DrawLine(p, 6, 18, 18, 6); }
                else if (name == "select") g.DrawPolygon(p, new[] { new Point(5, 3), new Point(19, 14), new Point(13, 15), new Point(10, 21) });
                else if (name == "delete") { g.DrawLines(p, new[] { new Point(6, 8), new Point(7, 21), new Point(17, 21), new Point(18, 8) }); g.DrawLine(p, 4, 7, 20, 7); g.DrawLine(p, 9, 4, 15, 4); g.DrawLine(p, 10, 11, 10, 17); g.DrawLine(p, 14, 11, 14, 17); }
                else if (name == "capture")
                {
                    g.DrawLines(p, new[] { new Point(3, 9), new Point(3, 3), new Point(9, 3) });
                    g.DrawLines(p, new[] { new Point(15, 3), new Point(21, 3), new Point(21, 9) });
                    g.DrawLines(p, new[] { new Point(21, 15), new Point(21, 21), new Point(15, 21) });
                    g.DrawLines(p, new[] { new Point(9, 21), new Point(3, 21), new Point(3, 15) });
                }
            }
            g.Restore(state);
        }
    }

    internal sealed class SoftButton : Button
    {
        internal string GlyphName;
        internal bool Primary, Quiet;
        private bool selected, hover, pressed;
        internal bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
        internal SoftButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat; Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel); Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent == null ? Art.Paper : Parent.BackColor);
            Color fill = Primary ? (pressed ? Color.FromArgb(65, 88, 71) : hover ? Color.FromArgb(76, 100, 81) : Art.Sage) :
                selected ? Art.Selected : pressed ? Color.FromArgb(231, 227, 218) : hover ? Color.FromArgb(242, 238, 230) : Art.Paper;
            Color foreground = !Enabled ? Theme.Muted : Primary ? Art.Paper : selected ? Art.Sage : Theme.Ink;
            using (var path = Art.Round(new RectangleF(0.7f, 0.7f, Width - 1.4f, Height - 1.4f), 10))
            {
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (!Quiet || selected || (Focused && ShowFocusCues)) using (var p = new Pen(selected || (Focused && ShowFocusCues) ? Art.Sage : Primary ? fill : Art.Border, 1)) g.DrawPath(p, path);
            }
            int iconSize = 19, gap = 7;
            var textFlags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            Size textSize = TextRenderer.MeasureText(g, Text, Font, Size.Empty, textFlags);
            int contentWidth = textSize.Width + (GlyphName == null ? 0 : iconSize + gap);
            int x = Math.Max(5, (Width - contentWidth) / 2);
            if (GlyphName != null) { Art.Glyph(g, GlyphName, new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize), foreground); x += iconSize + gap; }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Math.Max(1, Width - x - 4), Height), foreground, textFlags | TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class SoftPanel : Panel
    {
        internal int Radius = 18;
        internal SoftPanel() { DoubleBuffered = true; BackColor = Art.Paper; }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width < 2 || Height < 2) return;
            using (var shape = Art.Round(new RectangleF(0, 0, Width, Height), Radius))
            {
                Region old = Region; Region = new Region(shape); if (old != null) old.Dispose();
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Art.Round(new RectangleF(.7f, .7f, Width - 1.4f, Height - 1.4f), Radius))
            using (var pen = new Pen(Art.Border)) e.Graphics.DrawPath(pen, shape);
        }
    }

    internal sealed class ColorDot : Button
    {
        internal Color Ink { get; set; }
        internal bool Selected;
        private bool hover;
        internal ColorDot() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); FlatStyle = FlatStyle.Flat; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Art.Paper);
            if (Selected || hover || (Focused && ShowFocusCues)) using (var p = new Pen(Art.Sage, Selected ? 1.7f : 1)) g.DrawEllipse(p, 1.5f, 1.5f, Width - 4, Height - 4);
            using (var b = new SolidBrush(Ink)) g.FillEllipse(b, 5, 5, Width - 11, Height - 11);
            using (var p = new Pen(Color.FromArgb(45, 60, 60, 45))) g.DrawEllipse(p, 5, 5, Width - 11, Height - 11);
        }
    }
}
