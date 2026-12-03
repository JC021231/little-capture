using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LittleCapture;

internal static class RenderPreview
{
    [STAThread] private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        string output = args[0]; Directory.CreateDirectory(output);
        bool english = Array.IndexOf(args, "--english") >= 0;
        using (var overlay = new CaptureOverlay(new Bitmap(1000, 600), new Rectangle(0, 0, 1000, 600), delegate { }, delegate { }))
        {
            typeof(CaptureOverlay).GetMethod("SetTool", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(overlay, new object[] { Tool.Text });
            var toolbar = (Panel)typeof(CaptureOverlay).GetField("toolbar", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(overlay);
            if (english) TranslateToolbar(toolbar);
            int canvasWidth = Math.Max(1000, toolbar.Width + 120);
            int left = (canvasWidth - toolbar.Width) / 2;
            var toolbarBounds = new Rectangle(left, 234, toolbar.Width, toolbar.Height);
            string fontName = english ? "Segoe UI" : "Microsoft YaHei UI";
            using (var ui = new Bitmap(toolbar.Width, toolbar.Height))
            using (var canvas = new Bitmap(canvasWidth, 530))
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.FromArgb(241, 237, 228));
                using (var f = new Font("Segoe UI", 10, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString(english ? "L I T T L E   C A P T U R E" : "L I T T L E   C A P T U R E    /    0 1", f, b, left, 54);
                using (var f = new Font(fontName, 23, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.Ink)) g.DrawString(english ? "Capture, mark up, and move on." : "轻轻一截，刚刚好。", f, b, left - 4, 99);
                using (var f = new Font(fontName, 10))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString(english ? "Region capture and annotation for Windows" : "奶油白 · 鼠尾草绿 · 细线图标", f, b, left, 157);
                for (int i = 10; i >= 1; i--)
                    using (var p = Art.Round(new RectangleF(left - i, toolbarBounds.Top - i + 5, toolbarBounds.Width + i * 2, toolbarBounds.Height + i * 2), 18 + i))
                    using (var b = new SolidBrush(Color.FromArgb(3, 40, 42, 32))) g.FillPath(b, p);
                // DrawToBitmap renders the actual native controls, including their current selection.
                toolbar.DrawToBitmap(ui, new Rectangle(0, 0, ui.Width, ui.Height));
                foreach (Control child in toolbar.Controls) child.DrawToBitmap(ui, child.Bounds);
                using (var clip = Art.Round(toolbarBounds, 18))
                {
                    var state = g.Save(); g.SetClip(clip); g.DrawImageUnscaled(ui, toolbarBounds.Location); g.Restore(state);
                }
                using (var icon = new Icon(Path.Combine(output, "app.ico"), 64, 64))
                using (var iconBitmap = icon.ToBitmap())
                    g.DrawImage(iconBitmap, new Rectangle(left, 396, 56, 56));
                using (var f = new Font(fontName, 10))
                using (var b = new SolidBrush(Theme.Muted)) g.DrawString(english ? "App and tray icon" : "应用与托盘图标", f, b, left + 77, 414);
                canvas.Save(Path.Combine(output, english ? "toolbar-preview-en.png" : "toolbar-preview.png"), ImageFormat.Png);
            }
        }
    }

    private static void TranslateToolbar(Panel toolbar)
    {
        var labels = new Dictionary<string, string>
        {
            { "选择", "Select" }, { "矩形", "Rectangle" }, { "椭圆", "Ellipse" },
            { "箭头", "Arrow" }, { "画笔", "Pen" }, { "文字", "Text" },
            { "撤销", "Undo" }, { "旋转", "Rotate" }, { "钉住", "Pin" }, { "重新框选", "Reselect" },
            { "字号", "Size" }, { "编辑文字", "Edit text" }, { "删除", "Delete" },
            { "取消", "Cancel" }, { "保存", "Save" }, { "复制", "Copy" }
        };
        foreach (Control control in toolbar.Controls)
        {
            string caption;
            if (labels.TryGetValue(control.Text, out caption)) control.Text = caption;
        }

        var buttons = toolbar.Controls.OfType<SoftButton>();
        int upperGrowth = FitButtons(buttons.Where(button => button.Top == 8));
        var lowerActions = buttons.Where(button => button.Top == 54).ToArray();
        int lowerGrowth = FitButtons(lowerActions);
        int growth = Math.Max(upperGrowth, lowerGrowth);
        foreach (var button in lowerActions.Skip(2)) button.Left += growth - lowerGrowth;
        toolbar.Width += growth;
    }

    private static int FitButtons(IEnumerable<SoftButton> buttons)
    {
        int growth = 0;
        foreach (var button in buttons.OrderBy(item => item.Left))
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            int textWidth = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, flags).Width;
            int width = Math.Max(button.Width, textWidth + (button.GlyphName == null ? 16 : 42));
            button.Left += growth;
            growth += width - button.Width;
            button.Width = width;
        }
        return growth;
    }
}
