using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

[assembly: System.Reflection.AssemblyTitle(LittleCapture.Program.AppName)]
[assembly: System.Reflection.AssemblyProduct(LittleCapture.Program.AppName)]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

namespace LittleCapture
{
    internal static class Native
    {
        internal const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        internal struct WindowRect { internal int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out WindowRect value, int size);
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr dest, int x, int y, int width, int height,
            IntPtr source, int sourceX, int sourceY, int sourceWidth, int sourceHeight, int operation);

        internal static void DisableWindowTransitions(IntPtr window)
        {
            const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;
            int disabled = 1;
            DwmSetWindowAttribute(window, DWMWA_TRANSITIONS_FORCEDISABLED, ref disabled, sizeof(int));
        }

        internal static bool CanShowNotification()
        {
            const int QUNS_ACCEPTS_NOTIFICATIONS = 5;
            int state;
            if (SHQueryUserNotificationState(out state) >= 0 && state != QUNS_ACCEPTS_NOTIFICATIONS) return false;
            // Borderless browser video can cover a monitor while the shell still accepts notifications.
            return !CoversMonitor(GetForegroundWindow());
        }

        internal static bool CoversMonitor(IntPtr window)
        {
            const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
            WindowRect frame;
            if (window == IntPtr.Zero ||
                DwmGetWindowAttribute(window, DWMWA_EXTENDED_FRAME_BOUNDS, out frame, Marshal.SizeOf(typeof(WindowRect))) < 0) return false;
            Rectangle monitor = Screen.FromHandle(window).Bounds;
            return frame.Left <= monitor.Left && frame.Top <= monitor.Top && frame.Right >= monitor.Right && frame.Bottom >= monitor.Bottom;
        }

        internal static bool DrawStretchedBitmap(Graphics graphics, IntPtr bitmap, Size size, Rectangle view)
        {
            const int COLORONCOLOR = 3, SRCCOPY = 0x00CC0020;
            IntPtr dest = graphics.GetHdc();
            try
            {
                IntPtr source = CreateCompatibleDC(dest);
                if (source == IntPtr.Zero) return false;
                try
                {
                    if (SelectObject(source, bitmap) == IntPtr.Zero) return false;
                    int previousMode = SetStretchBltMode(dest, COLORONCOLOR);
                    try { return StretchBlt(dest, view.X, view.Y, view.Width, view.Height, source, 0, 0, size.Width, size.Height, SRCCOPY); }
                    finally { if (previousMode != 0) SetStretchBltMode(dest, previousMode); }
                }
                finally { DeleteDC(source); }
            }
            finally { graphics.ReleaseHdc(dest); }
        }
    }

    public class Settings
    {
        public uint Modifiers = 3;
        public int Key = (int)Keys.A;
        public static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LittleCapture", "settings.xml");
        public static Settings Load()
        {
            try { using (var stream = File.OpenRead(FilePath)) return (Settings)new XmlSerializer(typeof(Settings)).Deserialize(stream); }
            catch { return new Settings(); }
        }
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string temp = FilePath + ".tmp";
            using (var stream = File.Create(temp)) new XmlSerializer(typeof(Settings)).Serialize(stream, this);
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
        }
        public static string Hotkey(uint mods, int key)
        {
            return ((mods & 2) != 0 ? "Ctrl + " : "") + ((mods & 1) != 0 ? "Alt + " : "") + ((mods & 4) != 0 ? "Shift + " : "") + ((Keys)key).ToString();
        }
    }

    internal static class Program
    {
        internal const string AppName = "Little Capture";
        internal static Icon AppIcon { get; private set; }

        [STAThread] private static void Main(string[] args)
        {
            bool fresh;
            using (var mutex = new Mutex(true, "Local\\LittleCapture.Desktop.v1", out fresh))
            {
                if (!fresh)
                {
                    IntPtr window = Native.FindWindow(null, AppName);
                    if (window == IntPtr.Zero) window = Native.FindWindow(null, "小而美截图");
                    if (window != IntPtr.Zero) Native.PostMessage(window, 0x8001, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    AppIcon = appIcon;
                    Application.Run(new Home(Array.IndexOf(args, "--tray") >= 0));
                }
            }
        }
    }

    internal static class Theme
    {
        internal static readonly Color Ink = Color.FromArgb(55, 63, 56), Muted = Color.FromArgb(108, 116, 106), Line = Art.Border;
        internal static Button Button(string text, int x, int y, int w, bool primary, EventHandler action)
        {
            var b = new SoftButton { Text = text, Location = new Point(x, y), Size = new Size(w, 40), Primary = primary, BackColor = Art.Paper, ForeColor = primary ? Art.Paper : Ink };
            b.Click += action;
            return b;
        }
        internal static Label Label(string text, int x, int y, int w, int h, float size, Color color, bool bold)
        {
            return new Label { Text = text, Location = new Point(x, y), Size = new Size(w, h), ForeColor = color, Font = new Font("Microsoft YaHei UI", size * 1.5f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel), BackColor = Color.Transparent };
        }
    }

    internal sealed class Home : Form
    {
        private Settings settings = Settings.Load();
        private NotifyIcon tray;
        private TextBox shortcut;
        private Label settingsFeedback;
        private uint pendingMods;
        private int pendingKey;
        private bool exiting, capturing, registered, trayStart;
        private CaptureOverlay overlay;
        private readonly CaptureHistory captureHistory = new CaptureHistory(Path.Combine(Path.GetDirectoryName(Settings.FilePath), "history"));
        private HistoryWindow historyWindow;
        private readonly List<PinnedCapture> pins = new List<PinnedCapture>();
        private System.Windows.Forms.Timer delay;

        internal Home(bool startHidden)
        {
            trayStart = startHidden;
            Text = Program.AppName; ClientSize = new Size(560, 254);
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None; Font = new Font("Microsoft YaHei UI", 17f, FontStyle.Regular, GraphicsUnit.Pixel);
            BackColor = Color.FromArgb(247, 244, 237);
            Icon = Program.AppIcon;

            Controls.Add(Theme.Button("开始截图", 24, 22, 152, true, delegate { StartCapture(); }));
            Controls.Add(Theme.Button("截图历史", 188, 22, 126, false, delegate { ShowHistory(); }));
            Controls.Add(new Panel { Location = new Point(24, 82), Size = new Size(512, 1), BackColor = Theme.Line });

            Controls.Add(Theme.Label("偏好设置", 24, 97, 180, 27, 12, Theme.Ink, true));
            Controls.Add(Theme.Label("截图快捷键", 24, 136, 110, 24, 10, Theme.Ink, false));
            shortcut = new TextBox {
                Location = new Point(148, 132), Size = new Size(236, 30), ReadOnly = true, BackColor = Color.White,
                ShortcutsEnabled = false, AccessibleName = "截图快捷键"
            };
            shortcut.KeyDown += RecordHotkey;
            Controls.Add(shortcut);
            settingsFeedback = Theme.Label("点击输入框后按下新组合键", 148, 163, 388, 22, 9, Theme.Muted, false);
            Controls.Add(settingsFeedback);

            Controls.Add(new Panel { Location = new Point(24, 189), Size = new Size(512, 1), BackColor = Theme.Line });
            Controls.Add(Theme.Button("退出程序", 24, 202, 108, false, delegate { Quit(); }));
            Controls.Add(Theme.Button("保存设置", 408, 202, 128, true, delegate { SaveSettings(); }));

            var menu = new ContextMenuStrip();
            menu.Items.Add("开始截图", null, delegate { StartCapture(); });
            menu.Items.Add("截图历史", null, delegate { ShowHistory(); });
            menu.Items.Add("主页与设置", null, delegate { ShowHome(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出程序", null, delegate { Quit(); });
            tray = new NotifyIcon { Text = Program.AppName, Icon = Icon, Visible = true, ContextMenuStrip = menu };
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowHome(); };
            pendingKey = settings.Key; pendingMods = settings.Modifiers; RefreshSettings();
            Shown += delegate {
                registered = Register(settings.Modifiers, settings.Key);
                if (!registered) SetSettingsFeedback("快捷键已被占用，请换一个组合键。", true);
                if (trayStart) Hide();
            };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (!exiting) { e.Cancel = true; Hide(); } };
        }
        private void RefreshSettings() { shortcut.Text = Settings.Hotkey(pendingMods, pendingKey); }
        private void SetSettingsFeedback(string text, bool error = false)
        {
            settingsFeedback.Text = text;
            settingsFeedback.ForeColor = error ? Color.Firebrick : Theme.Muted;
        }
        private bool Register(uint mods, int key) { return Native.RegisterHotKey(Handle, 1, mods | 0x4000, (uint)key); }
        private void RecordHotkey(object sender, KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Tab) { SelectNextControl(shortcut, true, true, true, true); return; }
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) return;
            if ((!e.Control && !e.Alt) || e.KeyCode < Keys.A || e.KeyCode > Keys.Z) { SetSettingsFeedback("请使用 Ctrl / Alt 加字母键，也可以加入 Shift。", true); return; }
            pendingMods = (uint)((e.Control ? 2 : 0) | (e.Alt ? 1 : 0) | (e.Shift ? 4 : 0)); pendingKey = (int)e.KeyCode;
            shortcut.Text = Settings.Hotkey(pendingMods, pendingKey);
            SetSettingsFeedback("快捷键已录入，保存后生效。");
        }
        private void SaveSettings()
        {
            Native.UnregisterHotKey(Handle, 1);
            if (!Register(pendingMods, pendingKey)) { registered = Register(settings.Modifiers, settings.Key); SetSettingsFeedback("快捷键已被占用，请换一个组合键。", true); return; }
            registered = true;
            var next = new Settings { Key = pendingKey, Modifiers = pendingMods };
            try { next.Save(); settings = next; RefreshSettings(); SetSettingsFeedback("设置已保存。"); }
            catch (Exception ex) { Native.UnregisterHotKey(Handle, 1); registered = Register(settings.Modifiers, settings.Key); ShowError("设置保存失败", ex); }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312 && m.WParam.ToInt32() == 1) StartCapture();
            if (m.Msg == 0x8001) ShowHome();
            base.WndProc(ref m);
        }
        private void ShowHome() { if (capturing) return; Show(); WindowState = FormWindowState.Normal; Activate(); }
        private void ShowHistory()
        {
            if (capturing || exiting) return;
            try
            {
                if (historyWindow == null || historyWindow.IsDisposed) historyWindow = new HistoryWindow(EditHistory);
                historyWindow.LoadEntries(captureHistory.List());
                historyWindow.Show();
                historyWindow.WindowState = FormWindowState.Normal;
                historyWindow.Activate();
            }
            catch (Exception ex) { ShowError("无法读取截图历史", ex); }
        }

        private void EditHistory(CaptureHistoryEntry entry)
        {
            if (capturing || exiting) return;
            try
            {
                var annotations = entry.OpenAnnotations();
                Rectangle desktop = Screen.FromControl(historyWindow).WorkingArea;
                int rotation = entry.OpenRotation();
                OpenOverlay(entry.OpenOriginal(), desktop, true, annotations, rotation: rotation);
            }
            catch (Exception ex) { ShowHistory(); ShowError("无法打开历史截图", ex); }
        }

        private void StartCapture()
        {
            if (capturing) return; capturing = true; Hide();
            bool returnToHistory = historyWindow != null && historyWindow.Visible;
            if (returnToHistory) historyWindow.Hide();
            // Let the desktop compositor remove the home/tray menu before freezing pixels.
            delay = new System.Windows.Forms.Timer { Interval = 200 };
            delay.Tick += delegate {
                delay.Stop(); delay.Dispose(); delay = null;
                try {
                    Rectangle desktop = SystemInformation.VirtualScreen;
                    var image = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppArgb);
                    try { using (var g = Graphics.FromImage(image)) g.CopyFromScreen(desktop.Location, Point.Empty, desktop.Size, CopyPixelOperation.SourceCopy); }
                    catch { image.Dispose(); throw; }
                    OpenOverlay(image, desktop, returnToHistory);
                } catch (Exception ex) { capturing = false; if (returnToHistory) ShowHistory(); else ShowHome(); ShowError("无法开始截图", ex); }
            }; delay.Start();
        }

        private void OpenOverlay(Bitmap image, Rectangle desktop, bool returnToHistory, List<Mark> annotations = null, PinnedCapture pin = null, int rotation = 0)
        {
            try
            {
                overlay = new CaptureOverlay(image, desktop, Notify, ShowPinnedCapture, captureHistory);
                if (pin != null) overlay.EditPin(pin, annotations);
                else if (annotations != null) overlay.RestoreHistory(annotations, rotation);
                overlay.FormClosed += delegate {
                    overlay = null;
                    capturing = false;
                    if (returnToHistory && !exiting) ShowHistory();
                    if (pin != null && !pin.IsDisposed && !exiting) pin.Activate();
                };
                capturing = true;
                if (pin == null)
                {
                    Hide();
                    if (historyWindow != null && !historyWindow.IsDisposed) historyWindow.Hide();
                    overlay.Show();
                }
                else overlay.Show(pin);
                overlay.Activate();
            }
            catch
            {
                if (overlay != null) overlay.Dispose();
                else image.Dispose();
                overlay = null;
                capturing = false;
                throw;
            }
        }
        private void ShowPinnedCapture(PinnedCapture pin)
        {
            pin.EditRequested += delegate {
                if (capturing || exiting) return;
                try
                {
                    List<Mark> annotations = pin.OpenAnnotations();
                    OpenOverlay(pin.OpenOriginal(), pin.ImageScreenBounds, false, annotations, pin);
                }
                catch (Exception ex) { ShowError("无法编辑置顶截图", ex); }
            };
            pin.Show();
            pins.Add(pin);
            pin.FormClosed += delegate { pins.Remove(pin); };
        }
        private void Notify(string text)
        {
            if (Native.CanShowNotification()) tray.ShowBalloonTip(2200, Program.AppName, text, ToolTipIcon.Info);
        }
        private void ShowError(string title, Exception ex) { MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        private void Quit() { exiting = true; if (delay != null) { delay.Stop(); delay.Dispose(); } if (overlay != null) overlay.Close(); Close(); }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var pin in pins) pin.Dispose();
                pins.Clear();
                if (historyWindow != null) historyWindow.Dispose();
                Native.UnregisterHotKey(Handle, 1);
                if (tray != null) { tray.Visible = false; tray.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class PinnedCapture : Form
    {
        private static readonly Size ResizeCorner = new Size(52, 36);
        private readonly Bitmap original;
        private Bitmap image;
        private List<HistoryAnnotation> annotations;
        private readonly ContextMenuStrip menu;
        private bool active;
        private bool resizing, previewUnavailable;
        private IntPtr resizePreview;
        private Rectangle resizeStartBounds;
        private Point resizeStartCursor;

        internal event EventHandler EditRequested;

        internal PinnedCapture(Bitmap capture, Rectangle selection, List<HistoryAnnotation> marks = null, Bitmap composite = null, int rotation = 0)
        {
            Text = "截图置顶";
            Icon = Program.AppIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.FromArgb(220, 224, 229);
            original = capture;
            image = composite ?? capture;
            annotations = marks ?? new List<HistoryAnnotation>();
            Rotation = rotation;

            LayoutImage(selection);
            menu = new ContextMenuStrip();
            menu.Items.Add("重新编辑", null, delegate { RequestEdit(); });
            menu.Items.Add("关闭截图", null, delegate { Close(); });
        }

        private void LayoutImage(Rectangle selection)
        {
            Rectangle area = Screen.FromRectangle(selection).WorkingArea;
            int padding = Art.PinFrameWidth * 2;
            Size displaySize = FitImage(image.Size, new Size(
                Math.Min(selection.Width, area.Width - padding),
                Math.Min(selection.Height, area.Height - padding)));
            MinimumSize = new Size(Math.Min(48, displaySize.Width) + padding, Math.Min(32, displaySize.Height) + padding);
            Size windowSize = displaySize + new Size(padding, padding);
            if (IsHandleCreated) Size = windowSize;
            else ClientSize = windowSize;
            Location = new Point(
                Math.Max(area.Left, Math.Min(selection.X - Art.PinFrameWidth, area.Right - Width)),
                Math.Max(area.Top, Math.Min(selection.Y - Art.PinFrameWidth, area.Bottom - Height)));
        }

        private Rectangle ImageBounds
        {
            get
            {
                Rectangle interior = Rectangle.Inflate(ClientRectangle, -Art.PinFrameWidth, -Art.PinFrameWidth);
                Size displaySize = FitImage(image.Size, interior.Size);
                return new Rectangle(new Point((ClientSize.Width - displaySize.Width) / 2,
                    (ClientSize.Height - displaySize.Height) / 2), displaySize);
            }
        }

        internal Rectangle ImageScreenBounds { get { return RectangleToScreen(ImageBounds); } }
        internal int Rotation { get; private set; }
        internal Bitmap OpenOriginal() { return (Bitmap)original.Clone(); }
        internal List<Mark> OpenAnnotations() { return annotations.ConvertAll(mark => mark.Restore()); }

        internal void UpdateAnnotations(List<Mark> marks, Bitmap composite, int rotation)
        {
            Rectangle view = ImageScreenBounds;
            annotations = marks.ConvertAll(mark => new HistoryAnnotation(mark, Point.Empty));
            ReleaseResizePreview();
            if (image != original) image.Dispose();
            image = composite;
            if ((Rotation % 2) != (rotation % 2))
                LayoutImage(new Rectangle(view.Location, new Size(view.Height, view.Width)));
            Rotation = rotation;
            Invalidate();
        }

        private void RequestEdit()
        {
            if (EditRequested != null) EditRequested(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Rectangle view = ImageBounds;
            Size size = image.Size;
            if (size == view.Size) e.Graphics.DrawImageUnscaled(image, view.Location);
            else if (!resizing || !DrawResizePreview(e.Graphics, size, view))
            {
                e.Graphics.InterpolationMode = resizing ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(image, view, new Rectangle(Point.Empty, size), GraphicsUnit.Pixel);
            }
            Art.DrawPinFrame(e.Graphics, view, active);
        }

        private bool DrawResizePreview(Graphics graphics, Size size, Rectangle view)
        {
            if (previewUnavailable) return false;
            if (resizePreview == IntPtr.Zero)
            {
                try { resizePreview = image.GetHbitmap(BackColor); }
                catch (ExternalException) { previewUnavailable = true; return false; }
                catch (ArgumentException) { previewUnavailable = true; return false; }
            }
            return Native.DrawStretchedBitmap(graphics, resizePreview, size, view);
        }

        private void ReleaseResizePreview()
        {
            if (resizePreview != IntPtr.Zero) Native.DeleteObject(resizePreview);
            resizePreview = IntPtr.Zero;
            previewUnavailable = false;
        }

        internal static Size FitImage(Size source, Size bounds)
        {
            double scale = Math.Min((double)bounds.Width / source.Width, (double)bounds.Height / source.Height);
            return new Size(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); active = true; Invalidate(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); active = false; Invalidate(); }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.Style |= 0x00040000; // WS_THICKFRAME enables native corner resizing.
                parameters.ExStyle |= Native.WS_EX_TOOLWINDOW;
                return parameters;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCCALCSIZE = 0x0083, WM_NCHITTEST = 0x0084, WM_NCLBUTTONDBLCLK = 0x00A3, WM_NCRBUTTONUP = 0x00A5;
            const int WM_SIZING = 0x0214, WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
            const int HTCAPTION = 2, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
            if (m.Msg == WM_NCCALCSIZE) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == WM_NCLBUTTONDBLCLK) { RequestEdit(); return; }
            if (m.Msg == WM_NCRBUTTONUP) { menu.Show(this, PointToClient(Cursor.Position)); return; }
            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                resizeStartBounds = Bounds;
                resizeStartCursor = Cursor.Position;
            }
            if (m.Msg == WM_SIZING)
            {
                resizing = true;
                KeepResizeAspect(m.WParam.ToInt32(), m.LParam, Cursor.Position);
                m.Result = (IntPtr)1;
                return;
            }
            if (m.Msg == WM_EXITSIZEMOVE && resizing)
            {
                resizing = false;
                ReleaseResizePreview();
                Invalidate();
            }
            if (m.Msg != WM_NCHITTEST) { base.WndProc(ref m); return; }

            long position = m.LParam.ToInt64();
            var point = PointToClient(new Point(unchecked((short)position), unchecked((short)(position >> 16))));
            Size client = ClientSize;
            int cornerWidth = Math.Min(ResizeCorner.Width * DeviceDpi / 96, client.Width / 4);
            int cornerHeight = Math.Min(ResizeCorner.Height * DeviceDpi / 96, client.Height / 3);
            bool left = point.X < cornerWidth, right = point.X >= client.Width - cornerWidth;
            int hit = HTCAPTION;
            if (left || right)
            {
                if (point.Y < cornerHeight) hit = left ? HTTOPLEFT : HTTOPRIGHT;
                else if (point.Y >= client.Height - cornerHeight) hit = left ? HTBOTTOMLEFT : HTBOTTOMRIGHT;
            }
            m.Result = (IntPtr)hit;
        }

        private void KeepResizeAspect(int edge, IntPtr bounds, Point cursor)
        {
            const int topLeft = 4, topRight = 5, bottomLeft = 7;
            bool fromLeft = edge == topLeft || edge == bottomLeft;
            bool fromTop = edge == topLeft || edge == topRight;
            Rectangle start = resizeStartBounds;
            int padding = Art.PinFrameWidth * 2;
            int requestedWidth = start.Width - padding + (fromLeft ? resizeStartCursor.X - cursor.X : cursor.X - resizeStartCursor.X);
            int requestedHeight = start.Height - padding + (fromTop ? resizeStartCursor.Y - cursor.Y : cursor.Y - resizeStartCursor.Y);
            double sourceWidth = image.Width, sourceHeight = image.Height;
            // Project onto the image's aspect ratio from the start of the drag to avoid per-frame drift.
            double scale = (requestedWidth * sourceWidth + requestedHeight * sourceHeight)
                / (sourceWidth * sourceWidth + sourceHeight * sourceHeight);
            scale = Math.Max(scale, Math.Max((MinimumSize.Width - padding) / sourceWidth,
                (MinimumSize.Height - padding) / sourceHeight));
            int width = (int)Math.Round(sourceWidth * scale) + padding;
            int height = (int)Math.Round(sourceHeight * scale) + padding;
            var rect = new Native.WindowRect
            {
                Left = fromLeft ? start.Right - width : start.Left,
                Top = fromTop ? start.Bottom - height : start.Top,
                Right = fromLeft ? start.Right : start.Left + width,
                Bottom = fromTop ? start.Bottom : start.Top + height
            };
            Marshal.StructureToPtr(rect, bounds, false);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Delete)
            {
                // A held key should not close the next pin that receives focus.
                if ((msg.LParam.ToInt64() & (1L << 30)) == 0) Close();
                return true;
            }
            if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            Close();
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseResizePreview();
                if (menu != null) menu.Dispose();
                if (image != null && image != original) image.Dispose();
                if (original != null) original.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal enum Tool { Rectangle, Ellipse, Arrow, Pen, Text, Select }
    internal sealed class Mark
    {
        internal Tool Tool;
        internal Color Color;
        internal Point Start, End;
        internal List<Point> Points = new List<Point>();
        internal string Text;
        internal const int DefaultTextSize = 24;
        internal int TextSize = DefaultTextSize;
        internal int TextRotation;
        internal float Width;
        internal static Font CreateTextFont(int size) { return new Font("Microsoft YaHei UI", size, FontStyle.Bold, GraphicsUnit.Pixel); }

        internal RectangleF Bounds(Graphics graphics)
        {
            if (Tool == Tool.Text)
            {
                using (var font = CreateTextFont(TextSize))
                {
                    SizeF size = graphics.MeasureString(Text, font, PointF.Empty, StringFormat.GenericTypographic);
                    switch (TextRotation)
                    {
                        case 1: return new RectangleF(Start.X - size.Height, Start.Y, size.Height, size.Width);
                        case 2: return new RectangleF(Start.X - size.Width, Start.Y - size.Height, size.Width, size.Height);
                        case 3: return new RectangleF(Start.X, Start.Y - size.Width, size.Height, size.Width);
                        default: return new RectangleF(Start, size);
                    }
                }
            }

            RectangleF bounds = CaptureOverlay.Normalize(Start, End);
            if (Tool == Tool.Pen)
                foreach (Point point in Points)
                    bounds = RectangleF.Union(bounds, new RectangleF(point, SizeF.Empty));
            float padding = Tool == Tool.Arrow ? Width * 4 : Width;
            bounds.Inflate(padding, padding);
            return bounds;
        }

        internal bool HitTest(Graphics graphics, Point point, bool interior)
        {
            var rect = CaptureOverlay.Normalize(Start, End);
            if (interior && Tool != Tool.Rectangle && Tool != Tool.Ellipse) return false;
            if (Tool == Tool.Text) return Bounds(graphics).Contains(point);
            using (var path = new GraphicsPath())
            using (var hitPen = new Pen(Color.Black, Width + 12))
            {
                switch (Tool)
                {
                    case Tool.Rectangle: path.AddRectangle(rect); break;
                    case Tool.Ellipse: path.AddEllipse(rect); break;
                    case Tool.Arrow:
                        path.AddLine(Start, End);
                        if (PointDistanceSquared(End, point) <= Width * Width * 16) return true;
                        break;
                    case Tool.Pen:
                        if (Points.Count < 2) return PointDistanceSquared(Start, point) <= 64;
                        path.AddLines(Points.ToArray());
                        break;
                }
                return interior ? path.IsVisible(point) : path.IsOutlineVisible(point, hitPen);
            }
        }

        private static float PointDistanceSquared(Point a, Point b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        internal void Move(int dx, int dy)
        {
            Start.Offset(dx, dy);
            if (Tool == Tool.Text) return;
            End.Offset(dx, dy);
            for (int i = 0; i < Points.Count; i++) Points[i] = new Point(Points[i].X + dx, Points[i].Y + dy);
        }

        internal void Draw(Graphics g)
        {
            using (var p = new Pen(Color, Width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                var r = CaptureOverlay.Normalize(Start, End);
                if (Tool == Tool.Rectangle && r.Width > 0 && r.Height > 0) g.DrawRectangle(p, r);
                else if (Tool == Tool.Ellipse && r.Width > 0 && r.Height > 0) g.DrawEllipse(p, r);
                else if (Tool == Tool.Arrow && Start != End) { using (var cap = new AdjustableArrowCap(4, 5)) { p.CustomEndCap = cap; g.DrawLine(p, Start, End); } }
                else if (Tool == Tool.Pen) { if (Points.Count > 1) g.DrawLines(p, Points.ToArray()); else using (var brush = new SolidBrush(Color)) g.FillEllipse(brush, Start.X, Start.Y, Width, Width); }
                else if (Tool == Tool.Text && !String.IsNullOrEmpty(Text))
                {
                    var state = g.Save();
                    g.TranslateTransform(Start.X, Start.Y);
                    g.RotateTransform(TextRotation * 90);
                    using (var font = CreateTextFont(TextSize))
                    using (var brush = new SolidBrush(Color))
                        g.DrawString(Text, font, brush, PointF.Empty, StringFormat.GenericTypographic);
                    g.Restore(state);
                }
            }
        }
    }

    internal sealed class CaptureOverlay : Form
    {
        private static readonly Color DesktopShade = Color.FromArgb(110, 8, 17, 16);
        private readonly Bitmap screen;
        private Bitmap shadedScreen;
        private BufferedGraphicsContext canvasBuffer;
        private readonly Func<IWin32Window, string> chooseSavePath;
        private readonly Action<string> notify;
        private readonly Action<PinnedCapture> showPin;
        private readonly CaptureHistory captureHistory;
        private readonly List<Mark> marks = new List<Mark>();
        private readonly Stack<Action> history = new Stack<Action>();
        private Rectangle selection;
        private Rectangle imageView, compactView, compactArea;
        private int rotation, compactRotation;
        private bool compact, active;
        private PinnedCapture editedPin;
        private Point anchor;
        private bool selecting, editing, drawing, finishing;
        private Tool tool = Tool.Rectangle;
        private Color ink = Color.FromArgb(228, 61, 61);
        private Mark current;
        private Mark selectedMark;
        private Point dragOrigin, dragOffset;
        private RectangleF dragBounds;
        private bool moving;
        private SoftButton deleteButton, editTextButton, fontSizeButton;
        private ContextMenuStrip fontSizeMenu;
        private int newTextSize = Mark.DefaultTextSize, draftTextSize;
        private Mark editingTextMark;
        private Panel toolbar;
        private SoftButton pinButton, reselectButton;
        private TextBox textInput;
        private Point textOrigin;
        private readonly Dictionary<Tool, Button> toolButtons = new Dictionary<Tool, Button>();
        private ToolTip tips = new ToolTip();

        internal CaptureOverlay(Bitmap image, Rectangle desktop, Action<string> callback, Action<PinnedCapture> showPin,
            CaptureHistory captureHistory = null, Func<IWin32Window, string> chooseSavePath = null)
        {
            screen = image; notify = callback;
            this.showPin = showPin;
            this.captureHistory = captureHistory;
            this.chooseSavePath = chooseSavePath ?? ShowSaveDialog;
            Text = Program.AppName + " · 框选与标注"; AutoScaleMode = AutoScaleMode.None;
            Icon = Program.AppIcon;
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = desktop;
            TopMost = true; ShowInTaskbar = false; KeyPreview = true; Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            BuildToolbar();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                // Chromium excludes tool windows when deciding whether to suspend an occluded window.
                parameters.ExStyle |= Native.WS_EX_TOOLWINDOW;
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DisableWindowTransitions(Handle);
        }

        internal void RestoreHistory(List<Mark> annotations, int savedRotation = 0)
        {
            rotation = savedRotation;
            Rectangle area = Bounds;
            Size imageSize = OrientedSize(screen.Size, rotation);
            int padding = Art.PinFrameWidth * 2;
            int height = area.Height - padding;
            if (imageSize.Height + padding + toolbar.Height + 6 > area.Height)
                height = Math.Max(1, height - toolbar.Height - 6);
            Size size = PinnedCapture.FitImage(imageSize, new Size(Math.Min(imageSize.Width, area.Width - padding), Math.Min(imageSize.Height, height)));
            var view = new Rectangle(new Point(area.Left + (area.Width - size.Width) / 2,
                area.Top + (area.Height - size.Height - toolbar.Height - 6) / 2), size);
            OpenCompactEditor(annotations, view, area);
        }

        internal void EditPin(PinnedCapture pin, List<Mark> annotations)
        {
            editedPin = pin;
            rotation = pin.Rotation;
            Rectangle view = pin.ImageScreenBounds;
            pinButton.Text = "完成";
            pinButton.GlyphName = "check";
            tips.SetToolTip(pinButton, "将修改应用到置顶截图");
            OpenCompactEditor(annotations, view, Screen.FromRectangle(view).WorkingArea);
        }

        private void OpenCompactEditor(List<Mark> annotations, Rectangle view, Rectangle area)
        {
            compact = true;
            DoubleBuffered = true;
            Text = Program.AppName + " · 编辑截图";
            reselectButton.Hide();
            compactView = view;
            compactArea = area;
            compactRotation = rotation;
            selection = new Rectangle(Point.Empty, screen.Size);
            marks.AddRange(annotations);
            editing = true;
            PositionCompactEditor();
            SetTool(Tool.Select);
        }

        private void PositionCompactEditor()
        {
            Rectangle area = compactArea;
            Rectangle view = compactView;
            Rectangle frame = Rectangle.Inflate(view, Art.PinFrameWidth, Art.PinFrameWidth);
            const int gap = 6;
            var tools = new Rectangle(
                Math.Max(area.Left, Math.Min(frame.Right - toolbar.Width, area.Right - toolbar.Width)),
                frame.Bottom + gap, toolbar.Width, toolbar.Height);
            if (tools.Bottom > area.Bottom)
            {
                tools.Y = frame.Top - tools.Height - gap;
                if (tools.Top < area.Top)
                {
                    tools.Y = Math.Max(area.Top, Math.Min(frame.Bottom - tools.Height, area.Bottom - tools.Height));
                    if (frame.Right + gap + tools.Width <= area.Right) tools.X = frame.Right + gap;
                    else if (frame.Left - gap - tools.Width >= area.Left) tools.X = frame.Left - gap - tools.Width;
                }
            }

            if (rotation % 2 != compactRotation % 2)
            {
                view = FitRotatedView(compactView, area, tools, gap, Art.PinFrameWidth);
                frame = Rectangle.Inflate(view, Art.PinFrameWidth, Art.PinFrameWidth);
            }
            Bounds = Rectangle.Union(frame, tools);
            imageView = new Rectangle(view.Left - Left, view.Top - Top, view.Width, view.Height);
            toolbar.Location = new Point(tools.Left - Left, tools.Top - Top);
            toolbar.Show();
            toolbar.BringToFront();
            UpdateCompactRegion();
        }

        private void UpdateCompactRegion()
        {
            if (!compact) return;
            var region = new Region(Rectangle.Inflate(SelectionView, Art.PinFrameWidth, Art.PinFrameWidth));
            using (var shape = Art.Round(toolbar.Bounds, 18)) region.Union(shape);
            if (textInput != null) region.Union(textInput.Bounds);
            Region previous = Region;
            Region = region;
            if (previous != null) previous.Dispose();
        }

        private Rectangle SelectionView { get { return compact || rotation % 2 != 0 ? imageView : selection; } }

        private static Size OrientedSize(Size size, int quarterTurns)
        {
            return quarterTurns % 2 == 0 ? size : new Size(size.Height, size.Width);
        }

        private static Rectangle FitView(Rectangle anchor, Rectangle area, Size size, int padding)
        {
            area.Inflate(-padding, -padding);
            size = PinnedCapture.FitImage(size, new Size(Math.Min(size.Width, area.Width), Math.Min(size.Height, area.Height)));
            int x = anchor.Left + (anchor.Width - size.Width) / 2;
            int y = anchor.Top + (anchor.Height - size.Height) / 2;
            return new Rectangle(Math.Max(area.Left, Math.Min(x, area.Right - size.Width)),
                Math.Max(area.Top, Math.Min(y, area.Bottom - size.Height)), size.Width, size.Height);
        }

        private static Rectangle FitRotatedView(Rectangle anchor, Rectangle area, Rectangle tools, int gap, int padding)
        {
            var size = new Size(anchor.Height, anchor.Width);
            Rectangle view = FitView(anchor, area, size, padding);
            Rectangle reserved = Rectangle.Inflate(tools, gap, gap);
            if (!reserved.IntersectsWith(Rectangle.Inflate(view, padding, padding))) return view;

            reserved.Intersect(area);
            var spaces = new[]
            {
                Rectangle.FromLTRB(area.Left, area.Top, area.Right, reserved.Top),
                Rectangle.FromLTRB(area.Left, reserved.Bottom, area.Right, area.Bottom),
                Rectangle.FromLTRB(area.Left, area.Top, reserved.Left, area.Bottom),
                Rectangle.FromLTRB(reserved.Right, area.Top, area.Right, area.Bottom)
            };
            int largest = 0;
            int nearest = Int32.MaxValue;
            foreach (Rectangle space in spaces)
            {
                if (space.Width <= padding * 2 || space.Height <= padding * 2) continue;
                Rectangle candidate = FitView(anchor, space, size, padding);
                int pixels = candidate.Width * candidate.Height;
                int distance = Math.Abs(candidate.Left + candidate.Right - anchor.Left - anchor.Right) +
                    Math.Abs(candidate.Top + candidate.Bottom - anchor.Top - anchor.Bottom);
                if (pixels < largest || (pixels == largest && distance >= nearest)) continue;
                view = candidate;
                largest = pixels;
                nearest = distance;
            }
            return view;
        }

        private Matrix ImageToView()
        {
            Rectangle view = SelectionView;
            var topLeft = new Point(view.Left, view.Top);
            var topRight = new Point(view.Right, view.Top);
            var bottomRight = new Point(view.Right, view.Bottom);
            var bottomLeft = new Point(view.Left, view.Bottom);
            // Map the source rectangle's top-left, top-right and bottom-left corners.
            switch (rotation)
            {
                case 1: return new Matrix(selection, new[] { topRight, bottomRight, topLeft });
                case 2: return new Matrix(selection, new[] { bottomRight, bottomLeft, topRight });
                case 3: return new Matrix(selection, new[] { bottomLeft, topLeft, bottomRight });
                default: return new Matrix(selection, new[] { topLeft, topRight, bottomLeft });
            }
        }

        private Point ViewPoint(Point point)
        {
            if (!compact && rotation == 0) return point;
            using (var transform = ImageToView())
            {
                var points = new[] { new PointF(point.X + .5f, point.Y + .5f) };
                transform.TransformPoints(points);
                return Point.Truncate(points[0]);
            }
        }

        private Point ImagePoint(Point point)
        {
            if (!compact && rotation == 0) return point;
            using (var transform = ImageToView())
            {
                transform.Invert();
                var points = new[] { new PointF(point.X + .5f, point.Y + .5f) };
                transform.TransformPoints(points);
                return new Point((int)Math.Floor(points[0].X), (int)Math.Floor(points[0].Y));
            }
        }

        internal static Rectangle Normalize(Point a, Point b) { return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }
        private void BuildToolbar()
        {
            toolbar = new SoftPanel { Size = new Size(778, 100), Visible = false, Cursor = Cursors.Default };
            string[] labels = { "选择", "矩形", "椭圆", "箭头", "画笔", "文字" };
            string[] glyphs = { "select", "rectangle", "ellipse", "arrow", "pen", "text" };
            Tool[] tools = { Tool.Select, Tool.Rectangle, Tool.Ellipse, Tool.Arrow, Tool.Pen, Tool.Text };
            for (int i = 0; i < labels.Length; i++)
            {
                Tool t = tools[i];
                var b = Theme.Button(labels[i], 8 + i * 74, 8, 70, false, delegate { SetTool(t); });
                ((SoftButton)b).GlyphName = glyphs[i]; ((SoftButton)b).Quiet = true;
                tips.SetToolTip(b, t == Tool.Select ? "点选标注，拖动移动，Delete 删除" : labels[i] + "标注"); toolbar.Controls.Add(b); toolButtons[t] = b;
            }
            var undo = (SoftButton)Theme.Button("撤销", 452, 8, 70, false, delegate { Undo(); }); undo.GlyphName = "undo"; undo.Quiet = true; toolbar.Controls.Add(undo); tips.SetToolTip(undo, "撤销 · Ctrl + Z");
            var rotate = (SoftButton)Theme.Button("旋转", 526, 8, 70, false, delegate { RotateSelection(); }); rotate.GlyphName = "rotate"; rotate.Quiet = true; toolbar.Controls.Add(rotate); tips.SetToolTip(rotate, "顺时针旋转 90°");
            pinButton = (SoftButton)Theme.Button("钉住", 600, 8, 68, false, delegate { PinSelection(); }); pinButton.GlyphName = "pin"; toolbar.Controls.Add(pinButton); tips.SetToolTip(pinButton, "将当前截图置顶显示");
            reselectButton = (SoftButton)Theme.Button("重新框选", 670, 8, 100, false, delegate { ResetSelection(); }); reselectButton.GlyphName = "capture"; reselectButton.Quiet = true; toolbar.Controls.Add(reselectButton);
            Color[] colors = { ink, Color.FromArgb(191, 150, 60), Color.FromArgb(101, 137, 106), Color.FromArgb(95, 132, 169), Color.White, Color.FromArgb(49, 55, 51) };
            string[] colorNames = { "红色", "姜黄色", "鼠尾草绿", "雾蓝色", "白色", "炭灰色" };
            for (int i = 0; i < colors.Length; i++)
            {
                var b = new ColorDot { Location = new Point(10 + i * 28, 61), Size = new Size(26, 26), Ink = colors[i], AccessibleName = "标注颜色 · " + colorNames[i] };
                b.Click += delegate { ChangeInk(b.Ink); };
                tips.SetToolTip(b, colorNames[i]); toolbar.Controls.Add(b);
            }
            toolbar.Controls.Add(Theme.Label("字号", 179, 65, 42, 22, 10, Theme.Ink, false));
            fontSizeMenu = new ContextMenuStrip();
            foreach (int size in new[] { 10, 12, 14, 16, 18, 20, 24, 28, 32, 36, 40, 48, 56, 64, 80, 96 })
            {
                var item = new ToolStripMenuItem(size + " px") { Tag = size };
                item.Click += delegate { ChangeTextSize(size); };
                fontSizeMenu.Items.Add(item);
            }
            fontSizeButton = (SoftButton)Theme.Button("", 222, 59, 59, false, delegate
            {
                fontSizeMenu.Show(fontSizeButton, new Point(0, fontSizeButton.Height));
            });
            fontSizeButton.Height = 30;
            tips.SetToolTip(fontSizeButton, "设置文字标注的字号（像素）");
            toolbar.Controls.Add(fontSizeButton);
            editTextButton = (SoftButton)Theme.Button("编辑文字", 287, 54, 82, false, delegate { EditSelectedText(); });
            editTextButton.Quiet = true; toolbar.Controls.Add(editTextButton); tips.SetToolTip(editTextButton, "编辑选中的文字 · F2");
            deleteButton = (SoftButton)Theme.Button("删除", 374, 54, 72, false, delegate { DeleteSelected(); }); deleteButton.GlyphName = "delete"; deleteButton.Quiet = true; toolbar.Controls.Add(deleteButton); tips.SetToolTip(deleteButton, "删除选中的标注 · Delete");
            var cancel = (SoftButton)Theme.Button("取消", 524, 54, 72, false, delegate { Close(); }); cancel.GlyphName = "close"; cancel.Quiet = true; toolbar.Controls.Add(cancel); tips.SetToolTip(cancel, "放弃截图 · Esc");
            var save = (SoftButton)Theme.Button("保存", 600, 54, 72, false, delegate { Finish(true); }); save.GlyphName = "save"; toolbar.Controls.Add(save); tips.SetToolTip(save, "保存 PNG · Ctrl + S");
            var copy = (SoftButton)Theme.Button("复制", 677, 54, 93, true, delegate { Finish(false); }); copy.GlyphName = "check"; toolbar.Controls.Add(copy); tips.SetToolTip(copy, "复制到剪贴板 · Enter / Ctrl + C");
            Controls.Add(toolbar); UpdateTools();
        }
        private void SetTool(Tool next)
        {
            CommitText();
            tool = next;
            if (tool != Tool.Select) selectedMark = null;
            Cursor = tool == Tool.Select ? Cursors.Default : Cursors.Cross;
            UpdateTools();
            Invalidate();
            Focus();
        }

        private void UpdateTools()
        {
            foreach (var item in toolButtons) ((SoftButton)item.Value).Selected = item.Key == tool;
            bool textSelected = selectedMark != null && selectedMark.Tool == Tool.Text;
            Color color = textInput != null ? textInput.ForeColor : selectedMark != null ? selectedMark.Color : ink;
            foreach (Control child in toolbar.Controls)
            {
                var dot = child as ColorDot;
                if (dot == null) continue;
                bool selected = dot.Ink.ToArgb() == color.ToArgb();
                if (dot.Selected == selected) continue;
                dot.Selected = selected;
                dot.Invalidate();
            }
            deleteButton.Enabled = selectedMark != null && textInput == null;
            editTextButton.Enabled = textSelected && textInput == null;
            fontSizeButton.Enabled = textInput != null || textSelected || tool == Tool.Text;
            int size = textInput != null ? draftTextSize : textSelected ? selectedMark.TextSize : newTextSize;
            fontSizeButton.Text = size + " ▾";
            fontSizeButton.AccessibleName = "标注字号 " + size + " 像素";
            foreach (ToolStripMenuItem item in fontSizeMenu.Items) item.Checked = (int)item.Tag == size;
        }
        private void PositionToolbar()
        {
            Rectangle monitor = Screen.FromPoint(PointToScreen(new Point(selection.Right - 1, selection.Bottom - 1))).Bounds;
            monitor.Offset(-Left, -Top);
            Rectangle view = SelectionView;
            int x = Math.Max(monitor.Left + 8, Math.Min(view.Right - toolbar.Width, monitor.Right - toolbar.Width - 8));
            int y = view.Bottom + 12;
            if (y + toolbar.Height > monitor.Bottom - 8) y = view.Top - toolbar.Height - 12;
            if (y < monitor.Top + 8) y = Math.Max(monitor.Top + 8, monitor.Bottom - toolbar.Height - 8);
            toolbar.Location = new Point(x, y); toolbar.Visible = true; toolbar.BringToFront();
        }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); active = true; if (compact) Invalidate(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); active = false; if (compact) Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (compact) base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (compact) PaintCanvas(e.Graphics, e.ClipRectangle);
            else if (e.ClipRectangle.Width > 0 && e.ClipRectangle.Height > 0)
            {
                if (canvasBuffer == null)
                    canvasBuffer = new BufferedGraphicsContext { MaximumBuffer = ClientSize + new Size(1, 1) };
                // Reuse the buffer across mouse moves and copy just the area needing paint.
                using (var buffer = canvasBuffer.Allocate(e.Graphics, e.ClipRectangle))
                {
                    PaintCanvas(buffer.Graphics, e.ClipRectangle);
                    buffer.Render();
                }
            }
            base.OnPaint(e);
        }

        private void PaintDesktop(Graphics g, Rectangle clip)
        {
            if (shadedScreen == null)
            {
                shadedScreen = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb);
                using (var background = Graphics.FromImage(shadedScreen))
                using (var shade = new SolidBrush(DesktopShade))
                {
                    background.DrawImageUnscaled(screen, Point.Empty);
                    background.FillRectangle(shade, 0, 0, screen.Width, screen.Height);
                }
            }
            clip.Intersect(new Rectangle(Point.Empty, screen.Size));
            if (clip.Width == 0 || clip.Height == 0) return;
            g.DrawImage(shadedScreen, clip, clip, GraphicsUnit.Pixel);
            if (rotation == 0)
            {
                Rectangle selected = Rectangle.Intersect(selection, clip);
                if (selected.Width > 0 && selected.Height > 0)
                    g.DrawImage(screen, selected, selected, GraphicsUnit.Pixel);
            }
        }

        private void PaintCanvas(Graphics g, Rectangle clip)
        {
            if (!compact) PaintDesktop(g, clip);
            if (selection.Width > 0 && selection.Height > 0)
            {
                Rectangle view = SelectionView;
                if (compact) Art.DrawPinFrame(g, view, active);
                var state = g.Save();
                if (compact || rotation != 0)
                {
                    using (var transform = ImageToView()) g.MultiplyTransform(transform);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(screen, selection, selection, GraphicsUnit.Pixel);
                }
                g.SetClip(selection, CombineMode.Intersect);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var mark in marks) if (mark != editingTextMark) mark.Draw(g);
                if (current != null) current.Draw(g);
                if (selectedMark != null && textInput == null)
                {
                    var bounds = selectedMark.Bounds(g);
                    bounds.Inflate(3, 3);
                    using (var halo = new Pen(Color.White, 3)) g.DrawRectangle(halo, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                    using (var outline = new Pen(Art.Sage, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(outline, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                }
                g.Restore(state);
                if (compact) return;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Color.FromArgb(180, 202, 172), 1.5f)) g.DrawRectangle(pen, view.X, view.Y, view.Width - 1, view.Height - 1);
                if (view.Width > 20 && view.Height > 20)
                    foreach (Point corner in new[] { view.Location, new Point(view.Right - 1, view.Top), new Point(view.Left, view.Bottom - 1), new Point(view.Right - 1, view.Bottom - 1) })
                        using (var pen = new Pen(Art.Sage, 1)) { g.FillEllipse(Brushes.White, corner.X - 3, corner.Y - 3, 6, 6); g.DrawEllipse(pen, corner.X - 3, corner.Y - 3, 6, 6); }
                Size dimensions = OrientedSize(selection.Size, rotation);
                string size = dimensions.Width + " × " + dimensions.Height;
                using (var font = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    Rectangle label = SelectionLabelBounds(view);
                    using (var b = new SolidBrush(Color.FromArgb(240, 65, 83, 69)))
                    using (var pill = Art.Round(label, 8)) g.FillPath(b, pill);
                    g.DrawString(size, font, Brushes.White, label.X + 8, label.Y + 3);
                }
            }
            if (!editing && !selecting)
            {
                Point p = PointToClient(System.Windows.Forms.Cursor.Position);
                using (var pen = new Pen(Color.FromArgb(150, Color.White))) { g.DrawLine(pen, p.X, 0, p.X, Height); g.DrawLine(pen, 0, p.Y, Width, p.Y); }
                using (var font = new Font("Microsoft YaHei UI", 16, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    var r = new Rectangle(Math.Max(8, Math.Min(p.X + 20, Width - 340)), Math.Max(8, Math.Min(p.Y + 22, Height - 48)), 330, 38);
                    using (var b = new SolidBrush(Color.FromArgb(240, 65, 83, 69)))
                    using (var pill = Art.Round(r, 12)) g.FillPath(b, pill);
                    g.DrawString("按住左键拖动框选  ·  Esc 取消", font, Brushes.White, r.X + 12, r.Y + 8);
                }
            }
            if (toolbar.Visible)
            {
                for (int i = 7; i >= 1; i--)
                {
                    var r = new RectangleF(toolbar.Left - i, toolbar.Top - i + 3, toolbar.Width + i * 2, toolbar.Height + i * 2);
                    using (var shape = Art.Round(r, 18 + i)) using (var b = new SolidBrush(Color.FromArgb(4, 28, 34, 26))) g.FillPath(b, shape);
                }
            }
        }

        private static Rectangle SelectionLabelBounds(Rectangle bounds)
        {
            return new Rectangle(bounds.X, bounds.Y >= 30 ? bounds.Y - 29 : bounds.Y + 6, 140, 25);
        }

        private void InvalidateSelection(Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            Invalidate(Rectangle.Union(Rectangle.Inflate(bounds, 4, 4),
                Rectangle.Inflate(SelectionLabelBounds(bounds), 1, 1)));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button != MouseButtons.Left) return;
            CommitText(); Focus();
            Point point = ImagePoint(e.Location);
            if (!editing) { anchor = point; selection = Rectangle.Empty; selecting = true; Capture = true; }
            else if (tool == Tool.Select) BeginMove(point, e.Clicks > 1);
            else if (selection.Contains(point))
            {
                if (tool == Tool.Text) { BeginText(point, null); return; }
                current = new Mark { Tool = tool, Color = ink, Start = point, End = point, Width = 3 }; current.Points.Add(point);
                drawing = true; Capture = true;
            }
            Invalidate();
        }
        private Point Clamp(Point p) { return new Point(Math.Max(selection.Left, Math.Min(selection.Right - 1, p.X)), Math.Max(selection.Top, Math.Min(selection.Bottom - 1, p.Y))); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point point = ImagePoint(e.Location);
            if (selecting)
            {
                Rectangle next = Rectangle.Intersect(new Rectangle(Point.Empty, screen.Size), Normalize(anchor, point));
                if (next == selection) return;
                Rectangle previous = selection;
                selection = next;
                InvalidateSelection(previous);
                InvalidateSelection(selection);
                return;
            }
            if (drawing && current != null) { current.End = Clamp(point); if (tool == Tool.Pen) current.Points.Add(current.End); }
            if (moving) MoveTo(point);
            if (!editing || drawing || moving) Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (e.Button != MouseButtons.Left) return;
            Point point = ImagePoint(e.Location);
            if (selecting)
            {
                selection = Rectangle.Intersect(new Rectangle(Point.Empty, screen.Size), Normalize(anchor, point)); selecting = false; Capture = false;
                if (selection.Width >= 3 && selection.Height >= 3) { editing = true; PositionToolbar(); Cursor = tool == Tool.Select ? Cursors.Default : Cursors.Cross; }
                else selection = Rectangle.Empty;
            }
            if (drawing)
            {
                current.End = Clamp(point);
                Rectangle bounds = Normalize(current.Start, current.End);
                if (current.Tool == Tool.Pen && current.Points[current.Points.Count - 1] != current.End) current.Points.Add(current.End);
                bool hasArea = bounds.Width > 0 && bounds.Height > 0;
                if (current.Tool == Tool.Pen || (current.Tool == Tool.Arrow ? current.Start != current.End : hasArea)) AddMark(current);
                current = null; drawing = false; Capture = false;
            }
            if (moving) { MoveTo(point); EndMove(); }
            Invalidate();
        }

        private void BeginMove(Point point, bool doubleClick)
        {
            selectedMark = null;
            if (selection.Contains(point))
                using (var graphics = CreateGraphics())
                {
                    // Prefer visible strokes and text before considering the interiors of hollow shapes.
                    selectedMark = marks.FindLast(mark => mark.HitTest(graphics, point, false)) ?? marks.FindLast(mark => mark.HitTest(graphics, point, true));
                    if (selectedMark != null) dragBounds = selectedMark.Bounds(graphics);
                }
            UpdateTools();
            if (selectedMark == null) return;
            if (doubleClick && selectedMark.Tool == Tool.Text) { EditSelectedText(); return; }
            dragOrigin = point;
            dragOffset = Point.Empty;
            moving = true;
            Cursor = Cursors.SizeAll;
            Capture = true;
        }

        private void MoveTo(Point point)
        {
            int x = LimitDrag(point.X - dragOrigin.X, selection.Left - dragBounds.Left, selection.Right - dragBounds.Right);
            int y = LimitDrag(point.Y - dragOrigin.Y, selection.Top - dragBounds.Top, selection.Bottom - dragBounds.Bottom);
            if (x == dragOffset.X && y == dragOffset.Y) return;
            selectedMark.Move(x - dragOffset.X, y - dragOffset.Y);
            dragOffset = new Point(x, y);
        }

        private static int LimitDrag(int delta, float min, float max)
        {
            return Math.Max(Math.Min(0, (int)Math.Ceiling(min)), Math.Min(Math.Max(0, (int)Math.Floor(max)), delta));
        }

        private void EndMove()
        {
            if (!moving) return;
            moving = false;
            Mark mark = selectedMark;
            Point offset = dragOffset;
            if (!offset.IsEmpty) history.Push(delegate { mark.Move(-offset.X, -offset.Y); });
            Capture = false;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (moving && !Capture) EndMove();
        }

        private void AddMark(Mark mark)
        {
            marks.Add(mark);
            history.Push(delegate { marks.Remove(mark); });
        }

        private void DeleteSelected()
        {
            EndMove();
            if (selectedMark == null) return;
            Mark mark = selectedMark;
            int index = marks.IndexOf(mark);
            marks.RemoveAt(index);
            history.Push(delegate { marks.Insert(index, mark); });
            selectedMark = null;
            UpdateTools();
            Invalidate();
            Focus();
        }
        private void EditSelectedText()
        {
            if (selectedMark == null || selectedMark.Tool != Tool.Text || textInput != null) return;
            EndMove();
            BeginText(selectedMark.Start, selectedMark);
        }

        private void BeginText(Point point, Mark existing)
        {
            editingTextMark = existing;
            textOrigin = point;
            draftTextSize = existing == null ? newTextSize : existing.TextSize;
            textInput = new TextBox
            {
                Multiline = true, WordWrap = false, BorderStyle = BorderStyle.FixedSingle,
                Font = CreatePreviewTextFont(draftTextSize), Text = existing == null ? "" : existing.Text,
                AccessibleName = "截图标注文字"
            };
            SetTextInputColor(existing == null ? ink : existing.Color);
            textInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                CommitText();
                Focus();
            };
            Controls.Add(textInput);
            LayoutTextInput();
            textInput.BringToFront();
            textInput.Focus();
            textInput.SelectionStart = textInput.TextLength;
            UpdateTools();
            Invalidate();
        }

        private Font CreatePreviewTextFont(int size)
        {
            double scale = (double)SelectionView.Height / OrientedSize(selection.Size, rotation).Height;
            return Mark.CreateTextFont(Math.Max(1, (int)Math.Round(size * scale)));
        }

        private void LayoutTextInput()
        {
            Point origin = ViewPoint(textOrigin);
            Rectangle monitor = Screen.FromPoint(PointToScreen(origin)).Bounds;
            monitor.Offset(-Left, -Top);
            if (compact) monitor = Rectangle.Intersect(monitor, ClientRectangle);
            int width = Math.Min(monitor.Width, Math.Max(260, Math.Min(520, SelectionView.Right - origin.X)));
            int height = Math.Min(monitor.Height, Math.Max(54, textInput.Font.Height + 12));
            int x = Math.Max(monitor.Left, Math.Min(origin.X, monitor.Right - width));
            int y = Math.Max(monitor.Top, Math.Min(origin.Y, monitor.Bottom - height));
            if (toolbar.Visible && toolbar.Bounds.IntersectsWith(new Rectangle(x, y, width, height)))
            {
                if (toolbar.Top - height - 4 >= monitor.Top) y = toolbar.Top - height - 4;
                else if (toolbar.Bottom + height + 4 <= monitor.Bottom) y = toolbar.Bottom + 4;
            }
            textInput.Bounds = new Rectangle(x, y, width, height);
            UpdateCompactRegion();
        }

        private void ChangeTextSize(int size)
        {
            if (textInput != null)
            {
                draftTextSize = size;
                if (editingTextMark == null) newTextSize = size;
                Font previous = textInput.Font;
                textInput.Font = CreatePreviewTextFont(size);
                previous.Dispose();
                LayoutTextInput();
                textInput.Focus();
            }
            else if (selectedMark != null && selectedMark.Tool == Tool.Text)
                ApplyText(selectedMark, selectedMark.Text, size, selectedMark.Color);
            else
                newTextSize = size;
            UpdateTools();
            Invalidate();
        }

        private void SetTextInputColor(Color color)
        {
            textInput.ForeColor = color;
            textInput.BackColor = color.GetBrightness() > .55f ? Theme.Ink : Color.White;
        }

        private void ChangeInk(Color color)
        {
            if (textInput != null)
            {
                if (editingTextMark == null) ink = color;
                SetTextInputColor(color);
                textInput.Focus();
            }
            else
            {
                if (selectedMark == null) ink = color;
                else if (selectedMark.Color.ToArgb() != color.ToArgb())
                {
                    Mark mark = selectedMark;
                    Color previousColor = mark.Color;
                    history.Push(delegate { mark.Color = previousColor; });
                    mark.Color = color;
                }
                Focus();
            }
            UpdateTools();
            Invalidate();
        }

        private void ApplyText(Mark mark, string value, int size, Color color)
        {
            if (mark.Text == value && mark.TextSize == size && mark.Color.ToArgb() == color.ToArgb()) return;
            string previousText = mark.Text;
            int previousSize = mark.TextSize;
            Color previousColor = mark.Color;
            history.Push(delegate { mark.Text = previousText; mark.TextSize = previousSize; mark.Color = previousColor; });
            mark.Text = value;
            mark.TextSize = size;
            mark.Color = color;
        }

        private void CommitText()
        {
            if (textInput == null) return;
            string value = textInput.Text;
            if (!String.IsNullOrWhiteSpace(value))
            {
                if (editingTextMark != null) ApplyText(editingTextMark, value, draftTextSize, textInput.ForeColor);
                else AddMark(new Mark { Tool = Tool.Text, Start = textOrigin, Text = value, Color = textInput.ForeColor, Width = 3,
                    TextSize = draftTextSize, TextRotation = (4 - rotation) % 4 });
            }
            CloseTextInput();
            UpdateTools();
            Invalidate();
        }

        private void CloseTextInput()
        {
            if (textInput == null) return;
            Font font = textInput.Font;
            Controls.Remove(textInput);
            textInput.Dispose();
            font.Dispose();
            textInput = null;
            editingTextMark = null;
            UpdateCompactRegion();
        }
        private void Undo()
        {
            EndMove();
            CommitText();
            if (history.Count > 0) history.Pop()();
            if (selectedMark != null && !marks.Contains(selectedMark)) selectedMark = null;
            UpdateTools();
            Invalidate();
            Focus();
        }

        private void RotateSelection()
        {
            if (!editing || finishing) return;
            EndMove();
            CommitText();
            int previous = rotation;
            SetRotation((rotation + 1) % 4);
            history.Push(delegate { SetRotation(previous); });
            Focus();
        }

        private void SetRotation(int next)
        {
            rotation = next;
            if (compact) PositionCompactEditor();
            else if (rotation % 2 != 0)
            {
                Rectangle area = Screen.FromPoint(PointToScreen(new Point(selection.Right - 1, selection.Bottom - 1))).Bounds;
                area.Offset(-Left, -Top);
                imageView = FitRotatedView(selection, area, toolbar.Bounds, 12, 0);
            }
            Invalidate();
        }

        private void ResetSelection()
        {
            CloseTextInput();
            moving = drawing = selecting = editing = false;
            Capture = false;
            marks.Clear();
            history.Clear();
            selectedMark = current = null;
            selection = Rectangle.Empty;
            rotation = 0;
            UpdateTools();
            toolbar.Hide();
            Cursor = Cursors.Cross;
            Focus();
            Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (fontSizeMenu.Visible) return base.ProcessCmdKey(ref msg, keyData);
            if (keyData == Keys.Escape)
            {
                if (textInput == null) Close();
                else { CloseTextInput(); UpdateTools(); Invalidate(); Focus(); }
                return true;
            }
            if (editing && keyData == (Keys.Control | Keys.S)) { Finish(true); return true; }
            if (textInput != null && textInput.Focused) return base.ProcessCmdKey(ref msg, keyData);
            if (textInput != null && keyData == Keys.Enter) { CommitText(); Focus(); return true; }
            if (editing && keyData == Keys.F2 && editTextButton.Enabled) { EditSelectedText(); return true; }
            if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
            if (editing && keyData == Keys.Delete && selectedMark != null) { DeleteSelected(); return true; }
            if (editing && (keyData == Keys.Enter || keyData == (Keys.Control | Keys.C))) { Finish(false); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        private Bitmap RenderSelection()
        {
            var result = new Bitmap(selection.Width, selection.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(result))
            {
                g.DrawImage(screen, new Rectangle(Point.Empty, selection.Size), selection, GraphicsUnit.Pixel);
                g.TranslateTransform(-selection.X, -selection.Y); g.SetClip(selection); g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var mark in marks) mark.Draw(g);
            }
            if (rotation != 0) result.RotateFlip((RotateFlipType)rotation);
            return result;
        }
        private void PinSelection()
        {
            if (finishing || !editing) return;
            finishing = true;
            Bitmap image = null;
            Bitmap original = null;
            PinnedCapture pin = null;
            try
            {
                CommitText();
                image = RenderSelection();
                if (editedPin != null) editedPin.UpdateAnnotations(marks, image, rotation);
                else
                {
                    var annotations = marks.ConvertAll(mark => new HistoryAnnotation(mark, selection.Location));
                    original = screen.Clone(selection, PixelFormat.Format32bppArgb);
                    pin = new PinnedCapture(original, RectangleToScreen(SelectionView), annotations, image, rotation);
                    showPin(pin);
                }
            }
            catch (Exception ex)
            {
                if (pin != null) pin.Dispose();
                else
                {
                    if (image != null) image.Dispose();
                    if (original != null) original.Dispose();
                }
                finishing = false;
                MessageBox.Show(this, ex.Message + "\n请重试或取消截图。", "截图置顶失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Close();
        }
        private static string ShowSaveDialog(IWin32Window owner)
        {
            using (var dialog = new SaveFileDialog
            {
                Title = "保存截图", Filter = "PNG 图片 (*.png)|*.png", DefaultExt = "png",
                FileName = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"),
                AddExtension = true, OverwritePrompt = true, RestoreDirectory = true
            })
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
        }

        private void Finish(bool save)
        {
            if (finishing || !editing) return;
            finishing = true;
            try
            {
                string path = save ? chooseSavePath(this) : null;
                if (save && path == null) return;
                CommitText();
                using (var image = RenderSelection())
                {
                    if (save)
                    {
                        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write)) image.Save(stream, ImageFormat.Png);
                        Close(); notify("截图已保存到：" + path);
                    }
                    else
                    {
                        Clipboard.SetDataObject(image, true, 5, 100);
                        string message = "已复制截图，可以按 Ctrl + V 粘贴。";
                        if (captureHistory != null)
                        {
                            try { captureHistory.Add(screen, selection, marks, image, rotation); }
                            catch (Exception) { message = "已复制截图，但历史记录未能保存。"; }
                        }
                        Close();
                        notify(message);
                    }
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message + "\n请重试或取消截图。", save ? "截图保存失败" : "剪贴板暂不可用", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { finishing = false; }
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // Paint the updated pin before revealing it and hide the overlay before restoring focus.
            if (editedPin != null && !editedPin.IsDisposed) editedPin.Update();
            Hide();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Removing the window region while visible exposes the entire editor rectangle.
                if (Visible) Hide();
                compact = false;
                CloseTextInput();
                if (canvasBuffer != null) canvasBuffer.Dispose();
                if (shadedScreen != null) shadedScreen.Dispose();
                screen.Dispose();
                tips.Dispose();
                fontSizeMenu.Dispose();
                Region region = Region;
                Region = null;
                if (region != null) region.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
