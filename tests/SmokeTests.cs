using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using LittleCapture;

internal static class SmokeTests
{
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int assertions;
    private static void Check(bool ok, string message)
    {
        assertions++;
        if (ok) return;
        Console.Error.WriteLine("FAIL: " + message);
        throw new Exception(message);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetUpdateRect(IntPtr window, IntPtr bounds, bool erase);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowLong(IntPtr window, int index);

    private static int HitTest(Form form, int x, int y)
    {
        Point point = form.PointToScreen(new Point(x, y));
        int packed = unchecked((ushort)point.X | ((ushort)point.Y << 16));
        return SendMessage(form.Handle, 0x0084, IntPtr.Zero, (IntPtr)packed).ToInt32();
    }

    private static void CheckPinDragRegions()
    {
        var size = new Size(360, 220);
        var location = Screen.PrimaryScreen.WorkingArea.Location + new Size(20, 40);
        using (var pin = new PinnedCapture(new Bitmap(size.Width, size.Height), new Rectangle(location, size)))
        {
            pin.Show();
            int w = pin.ClientSize.Width, h = pin.ClientSize.Height;
            Check(pin.FormBorderStyle == FormBorderStyle.None && pin.ClientSize == pin.Size, "Pin has no native title bar or borders");
            Check(pin.ImageScreenBounds == new Rectangle(location, size), "Pin initially keeps the capture's display size and position");
            const int move = 2, topLeft = 13, topRight = 14, bottomLeft = 16, bottomRight = 17;
            Check(HitTest(pin, 25, 20) == topLeft, "Inset top-left corner resizes");
            Check(HitTest(pin, w - 25, 20) == topRight, "Inset top-right corner resizes");
            Check(HitTest(pin, 25, h - 20) == bottomLeft, "Inset bottom-left corner resizes");
            Check(HitTest(pin, w - 25, h - 20) == bottomRight, "Inset bottom-right corner resizes");
            Check(HitTest(pin, w / 2, h / 2) == move, "Image center moves the pin");
            Check(HitTest(pin, 0, h / 2) == move && HitTest(pin, w - 1, h / 2) == move, "Custom side borders move the pin");
            Check(HitTest(pin, w / 2, 0) == move && HitTest(pin, w / 2, h - 1) == move, "Top and bottom edge midpoints move the pin");

            bool requested = false;
            pin.EditRequested += delegate { requested = true; };
            SendMessage(pin.Handle, 0x00A3, (IntPtr)move, IntPtr.Zero);
            Check(requested, "Double-clicking a movable region requests editing");
        }
    }

    private static void CheckPinEditing()
    {
        var original = new Bitmap(360, 220);
        using (var graphics = Graphics.FromImage(original)) graphics.Clear(Color.White);
        var originalMark = new Mark { Tool = Tool.Text, Text = "原标注", Start = new Point(35, 50), Color = Color.Red, Width = 3 };
        var area = Screen.PrimaryScreen.WorkingArea;
        var view = new Rectangle(area.Left + 40, area.Bottom - 180, 180, 110);
        using (var pin = new PinnedCapture(original, view, new List<HistoryAnnotation> { new HistoryAnnotation(originalMark, Point.Empty) }))
        {
            using (var overlay = new CaptureOverlay(pin.OpenOriginal(), view, delegate { }, delegate { }))
            {
                var marks = pin.OpenAnnotations();
                overlay.EditPin(pin, marks);
                pin.Show();
                overlay.Show(pin);
                var toolbar = (Panel)typeof(CaptureOverlay).GetField("toolbar", Flags).GetValue(overlay);
                var selectionView = typeof(CaptureOverlay).GetProperty("SelectionView", Flags);
                var viewBounds = (Rectangle)selectionView.GetValue(overlay, null);
                Rectangle toolsOnScreen = overlay.RectangleToScreen(toolbar.Bounds);
                Check(overlay.RectangleToScreen(viewBounds) == pin.ImageScreenBounds, "Pin editing preserves the exact displayed image bounds");
                Check(toolbar.Visible && area.Contains(toolsOnScreen), "Compact toolbar is visible and fits the working area");
                Check(!overlay.Region.IsVisible(0, 0), "The space around a small screenshot and its toolbar stays uncovered");
                marks[0].Text = "已修改";
                Check(pin.OpenAnnotations()[0].Text == "原标注", "Draft edits do not change the pin");
                bool hiddenBeforeRestore = false;
                overlay.FormClosed += delegate { hiddenBeforeRestore = !overlay.Visible && overlay.Region != null; };
                typeof(CaptureOverlay).GetMethod("RotateSelection", Flags).Invoke(overlay, null);
                Check(overlay.RectangleToScreen(toolbar.Bounds) == toolsOnScreen, "Rotating an edited pin keeps the toolbar fixed on screen");
                var rotatedView = (Rectangle)selectionView.GetValue(overlay, null);
                Check(!rotatedView.IntersectsWith(toolbar.Bounds), "The rotated pin preview avoids the fixed toolbar");
                var done = (Button)typeof(CaptureOverlay).GetField("pinButton", Flags).GetValue(overlay);
                done.PerformClick();
                Check(hiddenBeforeRestore, "Finishing hides the editor before restoring focus or removing its window region");
                Check(pin.OpenAnnotations()[0].Text == "已修改", "Finishing applies edits to the same pin");
                Check(pin.Rotation == 1 && pin.ImageScreenBounds.Size == new Size(view.Height, view.Width),
                    "Finishing applies rotation to the existing pin: " + pin.Rotation + " / " + pin.ImageScreenBounds.Size);
                using (var reopened = pin.OpenOriginal())
                    Check(reopened.Size == original.Size && reopened.GetPixel(35, 50) == original.GetPixel(35, 50),
                        "Re-editing keeps the original full-resolution pixels");
            }
        }
    }

    private static void CheckSelectionDrag()
    {
        var size = new Size(480, 320);
        var location = Screen.PrimaryScreen.WorkingArea.Location + new Size(40, 40);
        var screen = new Bitmap(size.Width, size.Height);
        using (var graphics = Graphics.FromImage(screen)) graphics.Clear(Color.White);
        using (var overlay = new CaptureOverlay(screen, new Rectangle(location, size), delegate { }, delegate { }))
        {
            overlay.Show();
            const int GWL_EXSTYLE = -20, WS_EX_APPWINDOW = 0x00040000;
            int styles = GetWindowLong(overlay.Handle, GWL_EXSTYLE);
            Check(!overlay.ShowInTaskbar && (styles & Native.WS_EX_TOOLWINDOW) != 0 && (styles & WS_EX_APPWINDOW) == 0,
                "The fullscreen capture stays out of the taskbar and Chromium's occlusion calculation");
            var down = typeof(CaptureOverlay).GetMethod("OnMouseDown", Flags);
            var move = typeof(CaptureOverlay).GetMethod("OnMouseMove", Flags);
            var up = typeof(CaptureOverlay).GetMethod("OnMouseUp", Flags);
            var selection = typeof(CaptureOverlay).GetField("selection", Flags);
            Rectangle paintBounds = Rectangle.Empty;
            overlay.Paint += delegate(object sender, PaintEventArgs e) { paintBounds = e.ClipRectangle; };

            down.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 160, 150, 0) });
            overlay.Update();
            var drag = new MouseEventArgs(MouseButtons.Left, 0, 50, 40, 0);
            move.Invoke(overlay, new object[] { drag });
            overlay.Update();
            Check(selection.GetValue(overlay).Equals(new Rectangle(50, 40, 110, 110)), "Dragging backwards preserves selection coordinates");
            Check(paintBounds.Contains(80, 15) && paintBounds.Right < size.Width && paintBounds.Bottom < size.Height,
                "Dragging repaints only the selection and its size label");
            move.Invoke(overlay, new object[] { drag });
            Check(!GetUpdateRect(overlay.Handle, IntPtr.Zero, false), "The same mouse position does not queue another repaint");

            move.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 0, 120, 100, 0) });
            overlay.Update();
            Check(paintBounds.Contains(50, 40) && paintBounds.Contains(120, 100), "Shrinking repaints the old selection as well as the new one");
            using (var painted = new Bitmap(size.Width, size.Height))
            {
                overlay.DrawToBitmap(painted, new Rectangle(Point.Empty, size));
                Check(painted.GetPixel(140, 135).ToArgb() == Color.White.ToArgb(), "The new selection displays the original pixels");
                Check(painted.GetPixel(80, 100).ToArgb() == painted.GetPixel(380, 200).ToArgb()
                    && painted.GetPixel(80, 100).R < 210, "The area removed from the selection is shaded");
            }
            up.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 115, 95, 0) });
            Check(selection.GetValue(overlay).Equals(new Rectangle(115, 95, 45, 55)), "Mouse release captures the last position");
        }
    }

    private static void CheckFullscreenNotification()
    {
        Rectangle screen = Screen.PrimaryScreen.Bounds;
        using (var window = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual })
        {
            window.Bounds = new Rectangle(screen.Location + new Size(20, 20), new Size(320, 240));
            window.Show();
            Check(!Native.CoversMonitor(window.Handle), "A floating window does not suppress notifications by size");
            window.Bounds = screen;
            Check(Native.CoversMonitor(window.Handle), "A borderless fullscreen window is detected even without a shell notification state");
        }
    }

    private static void CheckPinDelete()
    {
        var view = new Rectangle(Screen.PrimaryScreen.WorkingArea.Location, new Size(100, 80));
        using (var other = new PinnedCapture(new Bitmap(100, 80), view))
        using (var selected = new PinnedCapture(new Bitmap(100, 80), view))
        {
            other.Show();
            selected.Show();
            var delete = Message.Create(selected.Handle, 0x0100, (IntPtr)Keys.Delete, IntPtr.Zero);
            Check(selected.PreProcessMessage(ref delete) && selected.IsDisposed && !other.IsDisposed,
                "Delete closes only the pin receiving the keystroke");
            var repeat = Message.Create(other.Handle, 0x0100, (IntPtr)Keys.Delete, (IntPtr)(1 << 30));
            Check(other.PreProcessMessage(ref repeat) && !other.IsDisposed, "Holding Delete does not close the next pin");
            var escape = Message.Create(other.Handle, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero);
            Check(other.PreProcessMessage(ref escape) && other.IsDisposed, "Escape still closes the pin");
        }
    }

    private static void CheckPinResize()
    {
        var view = new Rectangle(Screen.PrimaryScreen.WorkingArea.Location, new Size(180, 110));
        var source = new Bitmap(360, 220);
        using (var fill = Graphics.FromImage(source)) fill.Clear(Color.CornflowerBlue);
        using (var pin = new PinnedCapture(source, view))
        using (var target = new Bitmap(pin.Width, pin.Height))
        using (var graphics = Graphics.FromImage(target))
        {
            pin.Show();
            Rectangle start = pin.Bounds;
            IntPtr sizingRect = Marshal.AllocHGlobal(16);
            try
            {
                SendMessage(pin.Handle, 0x0231, IntPtr.Zero, IntPtr.Zero); // WM_ENTERSIZEMOVE
                SendMessage(pin.Handle, 0x0214, (IntPtr)4, sizingRect); // WM_SIZING, top-left corner
                var paint = typeof(PinnedCapture).GetMethod("OnPaint", Flags);
                var paintArgs = new object[] { new PaintEventArgs(graphics, pin.ClientRectangle) };
                paint.Invoke(pin, paintArgs);
                var preview = typeof(PinnedCapture).GetField("resizePreview", Flags);
                Check((IntPtr)preview.GetValue(pin) != IntPtr.Zero && graphics.InterpolationMode != InterpolationMode.NearestNeighbor
                    && target.GetPixel(90, 55).ToArgb() == Color.CornflowerBlue.ToArgb(), "Dragging draws the native bitmap preview");

                var cursor = (Point)typeof(PinnedCapture).GetField("resizeStartCursor", Flags).GetValue(pin);
                var resize = typeof(PinnedCapture).GetMethod("KeepResizeAspect", Flags);
                resize.Invoke(pin, new object[] { 4, sizingRect, cursor - new Size(36, 22) });
                Check(Marshal.ReadInt32(sizingRect, 0) == start.Left - 36 && Marshal.ReadInt32(sizingRect, 4) == start.Top - 22
                    && Marshal.ReadInt32(sizingRect, 8) == start.Right && Marshal.ReadInt32(sizingRect, 12) == start.Bottom,
                    "Scaling keeps the opposite corner fixed and follows the image aspect ratio");
                pin.Bounds = Rectangle.FromLTRB(start.Left - 36, start.Top - 22, start.Right, start.Bottom);
                resize.Invoke(pin, new object[] { 4, sizingRect, cursor });
                Check(Marshal.ReadInt32(sizingRect, 0) == start.Left && Marshal.ReadInt32(sizingRect, 4) == start.Top,
                    "Returning the cursor to the drag origin restores the starting size");

                SendMessage(pin.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero); // WM_EXITSIZEMOVE
                paint.Invoke(pin, paintArgs);
                Check((IntPtr)preview.GetValue(pin) == IntPtr.Zero && graphics.InterpolationMode == InterpolationMode.HighQualityBicubic,
                    "Releasing the corner frees the preview and restores high-quality rendering");
            }
            finally { Marshal.FreeHGlobal(sizingRect); }
        }
    }

    private static void CheckHistory()
    {
        string root = Path.Combine(Path.GetTempPath(), "LittleCapture-HistoryTest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var history = new CaptureHistory(root);
            Check(history.List().Count == 0, "An empty history is available before the first copy");
            using (var source = new Bitmap(620, 380))
            using (var preview = new Bitmap(600, 350))
            {
                var selection = new Rectangle(12, 18, 600, 350);
                using (var g = Graphics.FromImage(source)) g.Clear(Color.White);
                using (var g = Graphics.FromImage(preview)) g.Clear(Color.Blue);
                var mark = new Mark { Tool = Tool.Text, Start = new Point(72, 68), Text = "原标注", TextSize = 28, Color = Color.Red, Width = 3 };
                history.Add(source, selection, new List<Mark> { mark }, preview);
                var entry = new CaptureHistory(root).List()[0];
                using (var thumbnail = entry.OpenThumbnail())
                using (var thumb = new Bitmap(thumbnail))
                    Check(thumb.GetPixel(70, 47).B > 240, "History keeps a separate composited preview");
                var marks = entry.OpenAnnotations();
                Check(marks.Count == 1 && marks[0].Start == new Point(60, 50) && marks[0].TextSize == 28 && marks[0].Color.ToArgb() == Color.Red.ToArgb(), "History restores crop-relative editable marks");

                Check(entry.OpenRotation() == 0, "Unrotated history entries can be opened without rotation metadata");
                using (var overlay = new CaptureOverlay(entry.OpenOriginal(), new Rectangle(0, 0, 400, 300), delegate { }, delegate { }))
                {
                    overlay.RestoreHistory(marks);
                    var toView = typeof(CaptureOverlay).GetMethod("ViewPoint", Flags);
                    var point = (Point)toView.Invoke(overlay, new object[] { new Point(80, 62) });
                    typeof(CaptureOverlay).GetMethod("OnMouseDown", Flags).Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 2, point.X, point.Y, 0) });
                    var editor = (TextBox)typeof(CaptureOverlay).GetField("textInput", Flags).GetValue(overlay);
                    Check(editor != null && editor.Text == "原标注", "A scaled history preview can reopen the original text for editing");
                    editor.Text = "修改后";
                    typeof(CaptureOverlay).GetMethod("CommitText", Flags).Invoke(overlay, null);
                    Check(marks[0].Text == "修改后" && entry.OpenAnnotations()[0].Text == "原标注", "Editing does not overwrite the recorded snapshot");
                    typeof(CaptureOverlay).GetMethod("OnMouseDown", Flags).Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
                    typeof(CaptureOverlay).GetMethod("OnMouseUp", Flags).Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
                    typeof(CaptureOverlay).GetMethod("ProcessCmdKey", Flags).Invoke(overlay, new object[] { new Message(), Keys.Delete });
                    using (var cropped = (Bitmap)typeof(CaptureOverlay).GetMethod("RenderSelection", Flags).Invoke(overlay, null))
                        Check(cropped.Size == selection.Size && cropped.GetPixel(80, 62).ToArgb() == Color.White.ToArgb(), "Removing a history annotation restores original pixels at full resolution");
                }

                preview.RotateFlip(RotateFlipType.Rotate90FlipNone);
                mark.TextRotation = 3;
                history.Add(source, selection, new List<Mark> { mark }, preview, 1);
                entry = history.List()[0];
                using (var overlay = new CaptureOverlay(entry.OpenOriginal(), new Rectangle(0, 0, 400, 300), delegate { }, delegate { }))
                {
                    var rotatedMarks = entry.OpenAnnotations();
                    overlay.RestoreHistory(rotatedMarks, entry.OpenRotation());
                    using (var cropped = (Bitmap)typeof(CaptureOverlay).GetMethod("RenderSelection", Flags).Invoke(overlay, null))
                        Check(cropped.Size == preview.Size && rotatedMarks[0].TextRotation == 3,
                            "History restores the rotated image and the text orientation");
                }
            }

            using (var tiny = new Bitmap(8, 8))
            {
                var marks = new List<Mark> { new Mark { Tool = Tool.Text, Color = Color.Black, Width = 3 } };
                for (int i = 1; i <= 51; i++)
                {
                    marks[0].Text = i.ToString();
                    history.Add(tiny, new Rectangle(Point.Empty, tiny.Size), marks, tiny);
                }
            }
            var retained = new CaptureHistory(root).List();
            Check(retained.Count == 50 && Directory.GetDirectories(root).Length == 50, "Only 50 completed entries are kept on disk");
            Check(retained[0].OpenAnnotations()[0].Text == "51" && retained[49].OpenAnnotations()[0].Text == "2", "History is newest first and removes the oldest copies");
            using (var window = new HistoryWindow(delegate { })) window.LoadEntries(retained);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [STAThread] private static void Main()
    {
        Application.EnableVisualStyles();
        Check(CaptureOverlay.Normalize(new Point(90, 80), new Point(10, 20)) == new Rectangle(10, 20, 80, 60), "Reverse selection");
        using (var source = new Bitmap(160, 140))
        {
            for (int y = 0; y < source.Height; y++) for (int x = 0; x < source.Width; x++) source.SetPixel(x, y, Color.FromArgb(x, y, 80));
            using (var overlay = new CaptureOverlay((Bitmap)source.Clone(), new Rectangle(-100, -50, 160, 140), delegate { }, delegate { }))
            {
                var selection = new Rectangle(30, 40, 100, 80);
                typeof(CaptureOverlay).GetField("selection", Flags).SetValue(overlay, selection);
                var render = typeof(CaptureOverlay).GetMethod("RenderSelection", Flags);
                using (var cropped = (Bitmap)render.Invoke(overlay, null))
                {
                    Check(cropped.Size == selection.Size, "Exact output dimensions");
                    for (int y = 0; y < cropped.Height; y++) for (int x = 0; x < cropped.Width; x++) Check(cropped.GetPixel(x, y) == source.GetPixel(x + 30, y + 40), "Crop changed source pixels");
                }
                var marks = (List<Mark>)typeof(CaptureOverlay).GetField("marks", Flags).GetValue(overlay);
                foreach (Tool tool in Enum.GetValues(typeof(Tool)))
                {
                    if (tool == Tool.Select) continue;
                    var mark = new Mark { Tool = tool, Color = Color.Red, Width = 3, Start = new Point(45, 55), End = new Point(90, 90), Text = "中文 ABC" };
                    mark.Points.Add(mark.Start); mark.Points.Add(mark.End); marks.Add(mark);
                    using (var annotated = (Bitmap)render.Invoke(overlay, null))
                    {
                        int changed = 0;
                        for (int y = 0; y < annotated.Height; y++) for (int x = 0; x < annotated.Width; x++) if (annotated.GetPixel(x, y) != source.GetPixel(x + 30, y + 40)) changed++;
                        Check(changed > 30, "Missing annotation: " + tool);
                        Check(annotated.GetPixel(0, 0) == source.GetPixel(30, 40), "Annotation origin is incorrect: " + tool);
                        using (var stream = new MemoryStream())
                        {
                            annotated.Save(stream, ImageFormat.Png); stream.Position = 0;
                            using (var decoded = new Bitmap(stream)) Check(decoded.Size == selection.Size, "PNG dimensions");
                        }
                    }
                    marks.Clear();
                }

                typeof(CaptureOverlay).GetField("editing", Flags).SetValue(overlay, true);
                var textMark = new Mark { Tool = Tool.Text, Start = new Point(40, 55), Text = "字", Width = 3 };
                var frame = new Mark { Tool = Tool.Rectangle, Start = new Point(32, 43), End = new Point(124, 112), Width = 3 };
                var addMark = typeof(CaptureOverlay).GetMethod("AddMark", Flags);
                addMark.Invoke(overlay, new object[] { textMark });
                addMark.Invoke(overlay, new object[] { frame });
                typeof(CaptureOverlay).GetMethod("SetTool", Flags).Invoke(overlay, new object[] { Tool.Select });
                var selectedMark = typeof(CaptureOverlay).GetField("selectedMark", Flags);
                var mouseDown = typeof(CaptureOverlay).GetMethod("OnMouseDown", Flags);
                var mouseUp = typeof(CaptureOverlay).GetMethod("OnMouseUp", Flags);
                mouseDown.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 50, 65, 0) });
                Check(selectedMark.GetValue(overlay) == textMark, "A frame interior must not cover text selection");
                mouseUp.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 65, 85, 0) });
                Check(textMark.Start == new Point(55, 75), "Dragging moves selected text");
                var commands = typeof(CaptureOverlay).GetMethod("ProcessCmdKey", Flags);
                commands.Invoke(overlay, new object[] { new Message(), Keys.Delete });
                Check(marks.Count == 1 && marks[0] == frame, "Delete removes only selected mark");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.Z });
                Check(marks.Count == 2 && marks[0] == textMark && marks[1] == frame, "Undo delete restores layer order");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.Z });
                Check(textMark.Start == new Point(40, 55), "Undo move restores original position");
                var changeTextSize = typeof(CaptureOverlay).GetMethod("ChangeTextSize", Flags);
                mouseDown.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 50, 65, 0) });
                mouseUp.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 50, 65, 0) });
                changeTextSize.Invoke(overlay, new object[] { 32 });
                Check(textMark.TextSize == 32 && textMark.Start == new Point(40, 55), "Resize preserves the text anchor");
                mouseDown.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 2, 50, 65, 0) });
                var editorField = typeof(CaptureOverlay).GetField("textInput", Flags);
                var editor = (TextBox)editorField.GetValue(overlay);
                Check(editor != null && editor.Text == "字" && editor.Font.Size == 32, "Double-click opens the selected text at its current size");
                editor.Text = "改";
                changeTextSize.Invoke(overlay, new object[] { 48 });
                Check(editor.Font.Size == 48 && textMark.TextSize == 32, "Draft size is previewed before committing");
                typeof(CaptureOverlay).GetMethod("CommitText", Flags).Invoke(overlay, null);
                Check(textMark.Text == "改" && textMark.TextSize == 48 && marks[0] == textMark && marks.Count == 2, "Edit updates the same mark and preserves layering");
                using (var graphics = Graphics.FromImage(source)) Check(textMark.Bounds(graphics).Height > 40, "Selection bounds track the edited font size");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.Z });
                Check(textMark.Text == "字" && textMark.TextSize == 32, "Undo edit restores content and size together");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.Z });
                Check(textMark.TextSize == Mark.DefaultTextSize, "Undo resize restores the previous size");
                commands.Invoke(overlay, new object[] { new Message(), Keys.F2 });
                editor = (TextBox)editorField.GetValue(overlay);
                Check(editor != null, "F2 opens the selected text for editing");
                editor.Text = "取消";
                commands.Invoke(overlay, new object[] { new Message(), Keys.Escape });
                Check(!overlay.IsDisposed && editorField.GetValue(overlay) == null && textMark.Text == "字", "Escape discards only the active draft");
                mouseDown.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 100, 90, 0) });
                Check(selectedMark.GetValue(overlay) == frame, "A hollow frame can be selected by its interior");
                mouseUp.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 150, 140, 0) });
                Check(frame.End.X <= selection.Right && frame.End.Y <= selection.Bottom, "Dragging keeps shapes inside the capture");
                typeof(CaptureOverlay).GetMethod("SetTool", Flags).Invoke(overlay, new object[] { Tool.Text });
                changeTextSize.Invoke(overlay, new object[] { 40 });
                mouseDown.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 35, 45, 0) });
                editor = (TextBox)editorField.GetValue(overlay);
                editor.Text = "新";
                typeof(CaptureOverlay).GetMethod("CommitText", Flags).Invoke(overlay, null);
                Check(marks.Count == 3 && marks[2].Text == "新" && marks[2].TextSize == 40, "New text uses the toolbar size");
            }
        }
        bool notified = false;
        using (var cancelled = new CaptureOverlay(new Bitmap(80, 60), new Rectangle(0, 0, 80, 60), delegate { notified = true; }, delegate { }))
        {
            object[] args = { new Message(), Keys.Escape };
            bool handled = (bool)typeof(CaptureOverlay).GetMethod("ProcessCmdKey", Flags).Invoke(cancelled, args);
            Check(handled && cancelled.IsDisposed && !notified, "Escape must close without saving or copying");
        }
        CheckRotationAndSave();
        CheckTextColors();
        CheckShapeColors();
        CheckPinDragRegions();
        CheckPinEditing();
        CheckSelectionDrag();
        CheckFullscreenNotification();
        CheckPinDelete();
        CheckPinResize();
        CheckHistory();
        Console.WriteLine("PASS: " + assertions + " assertions (crop, annotations, text editing, colors, undo, rotation, PNG, pin controls and copy history)");
    }

    private static void CheckRotationAndSave()
    {
        string path = Path.Combine(Path.GetTempPath(), "LittleCapture-SaveTest-" + Guid.NewGuid().ToString("N") + ".png");
        var overlayType = typeof(CaptureOverlay);
        var source = new Bitmap(80, 60);
        source.SetPixel(5, 10, Color.Red);
        string notification = null;
        int saveRequests = 0;
        try
        {
            using (var overlay = new CaptureOverlay(source, Screen.PrimaryScreen.Bounds, message => notification = message,
                delegate { }, chooseSavePath: owner => ++saveRequests == 1 ? null : path))
            {
                var selection = new Rectangle(5, 10, 30, 20);
                overlayType.GetField("selection", Flags).SetValue(overlay, selection);
                overlayType.GetField("editing", Flags).SetValue(overlay, true);
                overlay.Show();
                var toolbar = (Panel)overlayType.GetField("toolbar", Flags).GetValue(overlay);
                overlayType.GetMethod("PositionToolbar", Flags).Invoke(overlay, null);
                Rectangle toolbarBounds = toolbar.Bounds;
                var rotate = toolbar.Controls.OfType<Button>().Single(button => button.Text == "旋转");
                var save = toolbar.Controls.OfType<Button>().Single(button => button.Text == "保存");
                var render = overlayType.GetMethod("RenderSelection", Flags);
                var commands = overlayType.GetMethod("ProcessCmdKey", Flags);
                var toView = overlayType.GetMethod("ViewPoint", Flags);
                var toImage = overlayType.GetMethod("ImagePoint", Flags);
                for (int i = 0; i < 4; i++)
                {
                    rotate.PerformClick();
                    Check(toolbar.Bounds == toolbarBounds, "Rotating a selection keeps the toolbar fixed");
                    Point display = (Point)toView.Invoke(overlay, new object[] { selection.Location });
                    Check((Point)toImage.Invoke(overlay, new object[] { display }) == selection.Location,
                        "Rotated preview maps annotation input back to the source pixel");
                }
                using (var png = (Bitmap)render.Invoke(overlay, null))
                    Check(png.Size == selection.Size && png.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb(),
                        "Four toolbar rotations restore the original dimensions and pixels");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.Z });
                Check(toolbar.Bounds == toolbarBounds, "Undoing rotation keeps the toolbar fixed");
                using (var png = (Bitmap)render.Invoke(overlay, null))
                    Check(png.Size == new Size(20, 30) && png.GetPixel(0, 29).ToArgb() == Color.Red.ToArgb(),
                        "Undo goes back one quarter turn");
                rotate.PerformClick();
                rotate.PerformClick();
                save.PerformClick();
                Check(!overlay.IsDisposed && saveRequests == 1 && notification == null && !File.Exists(path),
                    "Cancelling the save picker preserves the editor and produces no PNG");
                commands.Invoke(overlay, new object[] { new Message(), Keys.Control | Keys.S });
                Check(overlay.IsDisposed && saveRequests == 2 && notification.Contains(path), "Saving again uses the newly selected path");
                using (var png = new Bitmap(path))
                    Check(png.Size == new Size(20, 30) && png.GetPixel(19, 0).ToArgb() == Color.Red.ToArgb(),
                        "Saved PNG has the clockwise-rotated crop");
            }
        }
        finally { File.Delete(path); }
    }

    private static void CheckShapeColors()
    {
        var overlayType = typeof(CaptureOverlay);
        Rectangle desktop = Screen.PrimaryScreen.Bounds;
        var selection = new Rectangle(40, 50, 240, 160);
        var start = new MouseEventArgs(MouseButtons.Left, 1, 60, 70, 0);
        var end = new MouseEventArgs(MouseButtons.Left, 1, 130, 140, 0);
        var names = new Dictionary<Tool, string>
        {
            { Tool.Rectangle, "矩形" }, { Tool.Ellipse, "椭圆" }, { Tool.Arrow, "箭头" }
        };
        foreach (var shape in names)
        {
            var source = new Bitmap(desktop.Width, desktop.Height);
            using (var graphics = Graphics.FromImage(source)) graphics.Clear(Color.White);
            using (var overlay = new CaptureOverlay(source, desktop, delegate { }, delegate { }))
            {
                overlayType.GetField("selection", Flags).SetValue(overlay, selection);
                overlayType.GetField("editing", Flags).SetValue(overlay, true);
                overlay.Show();
                overlayType.GetMethod("PositionToolbar", Flags).Invoke(overlay, null);
                var toolbar = (Panel)overlayType.GetField("toolbar", Flags).GetValue(overlay);
                var buttons = toolbar.Controls.OfType<Button>();
                var blue = buttons.OfType<ColorDot>().Single(dot => dot.AccessibleName.EndsWith("雾蓝色"));
                var red = buttons.OfType<ColorDot>().Single(dot => dot.AccessibleName.EndsWith("红色"));
                var white = buttons.OfType<ColorDot>().Single(dot => dot.Ink == Color.White);
                var down = overlayType.GetMethod("OnMouseDown", Flags);
                var up = overlayType.GetMethod("OnMouseUp", Flags);
                var marks = (List<Mark>)overlayType.GetField("marks", Flags).GetValue(overlay);
                var shapeButton = buttons.Single(button => button.Text == shape.Value);

                shapeButton.PerformClick();
                blue.PerformClick();
                down.Invoke(overlay, new object[] { start });
                up.Invoke(overlay, new object[] { end });
                Mark mark = marks.Single();
                Check(mark.Tool == shape.Key && mark.Color == blue.Ink, shape.Key + " starts with the chosen ink");
                white.PerformClick();
                Check(mark.Color == blue.Ink, shape.Key + " keeps its color when only the drawing ink changes");

                buttons.Single(button => button.Text == "选择").PerformClick();
                var hit = new MouseEventArgs(MouseButtons.Left, 1, 95, shape.Key == Tool.Arrow ? 105 : 70, 0);
                down.Invoke(overlay, new object[] { hit });
                up.Invoke(overlay, new object[] { hit });
                Check(blue.Selected, shape.Key + " shows the selected shape's color in the palette");
                red.PerformClick();
                Check(red.Selected && marks.Single() == mark && mark.Color == red.Ink, shape.Key + " can be recolored in place");
                using (var rendered = (Bitmap)overlayType.GetMethod("RenderSelection", Flags).Invoke(overlay, null))
                {
                    Color pixel = rendered.GetPixel(hit.X - selection.X, hit.Y - selection.Y);
                    Check(pixel.R > 200 && pixel.G < 100 && pixel.B < 100, shape.Key + " renders with the replacement ink");
                }
                red.PerformClick();
                buttons.Single(button => button.Text == "撤销").PerformClick();
                Check(blue.Selected && mark.Color == blue.Ink, shape.Key + " undo restores the previous ink");
                shapeButton.PerformClick();
                Check(white.Selected, shape.Key + " recoloring preserves the drawing ink");
            }
        }
    }

    private static void CheckTextColors()
    {
        var overlayType = typeof(CaptureOverlay);
        Rectangle desktop = Screen.PrimaryScreen.Bounds;
        using (var overlay = new CaptureOverlay(new Bitmap(desktop.Width, desktop.Height), desktop, delegate { }, delegate { }))
        {
            overlayType.GetField("selection", Flags).SetValue(overlay, new Rectangle(40, 50, 240, 160));
            overlayType.GetField("editing", Flags).SetValue(overlay, true);
            overlay.Show();
            overlayType.GetMethod("PositionToolbar", Flags).Invoke(overlay, null);
            var toolbar = (Panel)overlayType.GetField("toolbar", Flags).GetValue(overlay);
            var buttons = toolbar.Controls.OfType<Button>();
            var blue = buttons.OfType<ColorDot>().Single(dot => dot.AccessibleName.EndsWith("雾蓝色"));
            var white = buttons.OfType<ColorDot>().Single(dot => dot.Ink == Color.White);
            var red = buttons.OfType<ColorDot>().Single(dot => dot.AccessibleName.EndsWith("红色"));
            var marks = (List<Mark>)overlayType.GetField("marks", Flags).GetValue(overlay);
            var editorField = overlayType.GetField("textInput", Flags);
            var down = overlayType.GetMethod("OnMouseDown", Flags);
            var up = overlayType.GetMethod("OnMouseUp", Flags);
            var commands = overlayType.GetMethod("ProcessCmdKey", Flags);
            var commit = overlayType.GetMethod("CommitText", Flags);
            buttons.Single(button => button.Text == "文字").PerformClick();
            down.Invoke(overlay, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 60, 70, 0) });
            var editor = (TextBox)editorField.GetValue(overlay);
            editor.Text = "草稿";
            editor.SelectionStart = 1;
            white.PerformClick();
            Check(editorField.GetValue(overlay) == editor && editor.Text == "草稿" && editor.SelectionStart == 1 &&
                editor.ForeColor == white.Ink && editor.BackColor == Theme.Ink && white.Selected && marks.Count == 0,
                "Changing a draft color previews it and keeps the draft and caret intact");
            commit.Invoke(overlay, null);
            Mark mark = marks.Single();
            Check(mark.Color == white.Ink, "New text commits the previewed color");

            buttons.Single(button => button.Text == "选择").PerformClick();
            var click = new MouseEventArgs(MouseButtons.Left, 1, 67, 78, 0);
            down.Invoke(overlay, new object[] { click });
            up.Invoke(overlay, new object[] { click });
            blue.PerformClick();
            Check(mark.Color == blue.Ink && blue.Selected && marks.Single() == mark, "Palette recolors the selected text in place");
            buttons.Single(button => button.Text == "撤销").PerformClick();
            Check(mark.Color == white.Ink && white.Selected, "Undo restores the previous text color and palette indication");

            commands.Invoke(overlay, new object[] { new Message(), Keys.F2 });
            editor = (TextBox)editorField.GetValue(overlay);
            red.PerformClick();
            Check(editor.ForeColor == red.Ink && mark.Color == white.Ink, "Editing existing text previews color before commit");
            commands.Invoke(overlay, new object[] { new Message(), Keys.Escape });
            Check(editorField.GetValue(overlay) == null && mark.Color == white.Ink && white.Selected, "Cancel discards draft recoloring");
            commands.Invoke(overlay, new object[] { new Message(), Keys.F2 });
            red.PerformClick();
            commit.Invoke(overlay, null);
            Check(mark.Color == red.Ink && red.Selected && marks.Single() == mark, "Editing text commits color to the existing mark");
        }
    }

}
