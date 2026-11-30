using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using LittleCapture;

internal static class RenderPreview
{
    [STAThread] private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        string output = args[0]; Directory.CreateDirectory(output);
        using (var overlay = new CaptureOverlay(new Bitmap(1000, 600), new Rectangle(0, 0, 1000, 600), output, delegate { }, delegate { }))
        {
            typeof(CaptureOverlay).GetMethod("SetTool", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(overlay, new object[] { Tool.Text });
            var toolbar = (Panel)typeof(CaptureOverlay).GetField("toolbar", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(overlay);
            using (var ui = new Bitmap(toolbar.Width, toolbar.Height))
            using (var canvas = new Bitmap(1000, 530))
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.FromArgb(241, 237, 228));
                using (var f = new Font("Segoe UI", 10, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString("L I T T L E   C A P T U R E    /    0 1", f, b, 148, 54);
                using (var f = new Font("Microsoft YaHei UI", 23, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.Ink)) g.DrawString("轻轻一截，刚刚好。", f, b, 144, 99);
                using (var f = new Font("Microsoft YaHei UI", 10))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString("奶油白 · 鼠尾草绿 · 细线图标", f, b, 148, 157);
                for (int i = 10; i >= 1; i--)
                    using (var p = Art.Round(new RectangleF(148 - i, 234 - i + 5, 704 + i * 2, 100 + i * 2), 18 + i))
                    using (var b = new SolidBrush(Color.FromArgb(3, 40, 42, 32))) g.FillPath(b, p);
                // DrawToBitmap renders the actual native controls, including their current selection.
                toolbar.DrawToBitmap(ui, new Rectangle(0, 0, ui.Width, ui.Height));
                foreach (Control child in toolbar.Controls) child.DrawToBitmap(ui, child.Bounds);
                using (var clip = Art.Round(new RectangleF(148, 234, 704, 100), 18))
                {
                    var state = g.Save(); g.SetClip(clip); g.DrawImageUnscaled(ui, 148, 234); g.Restore(state);
                }
                using (var icon = new Icon(Path.Combine(output, "app.ico"), 64, 64))
                using (var iconBitmap = icon.ToBitmap())
                    g.DrawImage(iconBitmap, new Rectangle(148, 396, 56, 56));
                using (var f = new Font("Microsoft YaHei UI", 10))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString("应用与托盘图标", f, b, 225, 414);
                canvas.Save(Path.Combine(output, "toolbar-preview.png"), ImageFormat.Png);
            }
        }
    }
}
