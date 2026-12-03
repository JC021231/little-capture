using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace LittleCapture
{
    public sealed class HistoryAnnotation
    {
        public int Tool, Argb, TextSize;
        [System.ComponentModel.DefaultValue(0)]
        public int TextRotation;
        public float Width;
        public Point Start, End;
        public Point[] Points;
        public string Text;

        internal HistoryAnnotation(Mark mark, Point origin)
        {
            Tool = (int)mark.Tool;
            Argb = mark.Color.ToArgb();
            TextSize = mark.TextSize;
            TextRotation = mark.TextRotation;
            Width = mark.Width;
            var offset = new Size(origin);
            Start = mark.Start - offset;
            End = mark.End - offset;
            Points = mark.Points.ConvertAll(point => point - offset).ToArray();
            Text = mark.Text;
        }

        public HistoryAnnotation() { }

        internal Mark Restore()
        {
            return new Mark {
                Tool = (Tool)Tool, Color = Color.FromArgb(Argb), TextSize = TextSize, TextRotation = TextRotation, Width = Width,
                Start = Start, End = End, Points = new List<Point>(Points ?? new Point[0]), Text = Text
            };
        }
    }

    internal sealed class CaptureHistoryEntry
    {
        private static readonly XmlSerializer Annotations = new XmlSerializer(typeof(HistoryAnnotation[]));
        internal static readonly Size ThumbnailSize = new Size(140, 94);
        private readonly string path;
        internal readonly DateTime CopiedAt;

        internal CaptureHistoryEntry(string path, DateTime copiedAt)
        {
            this.path = path;
            CopiedAt = copiedAt;
        }

        internal Bitmap OpenOriginal()
        {
            using (var loaded = new Bitmap(Path.Combine(path, "original.png"))) return new Bitmap(loaded);
        }

        internal Image OpenThumbnail() { return Image.FromFile(Path.Combine(path, "preview.png")); }

        internal int OpenRotation()
        {
            string file = Path.Combine(path, "rotation.txt");
            int rotation;
            return File.Exists(file) && Int32.TryParse(File.ReadAllText(file), out rotation) &&
                rotation >= 0 && rotation <= 3 ? rotation : 0;
        }

        internal List<Mark> OpenAnnotations()
        {
            using (var stream = File.OpenRead(Path.Combine(path, "marks.xml")))
            {
                var annotations = (HistoryAnnotation[])Annotations.Deserialize(stream);
                return new List<Mark>(Array.ConvertAll(annotations, annotation => annotation.Restore()));
            }
        }

        internal void Write(Bitmap source, Rectangle selection, List<Mark> marks, Bitmap composite, int rotation)
        {
            Directory.CreateDirectory(path);
            using (var original = source.Clone(selection, PixelFormat.Format32bppArgb))
                original.Save(Path.Combine(path, "original.png"), ImageFormat.Png);
            using (var stream = File.Create(Path.Combine(path, "marks.xml")))
                Annotations.Serialize(stream, marks.ConvertAll(mark => new HistoryAnnotation(mark, selection.Location)).ToArray());
            if (rotation != 0)
                File.WriteAllText(Path.Combine(path, "rotation.txt"), rotation.ToString(CultureInfo.InvariantCulture));
            using (var thumbnail = new Bitmap(ThumbnailSize.Width, ThumbnailSize.Height))
            using (var g = Graphics.FromImage(thumbnail))
            {
                g.Clear(Art.Paper);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                double scale = Math.Min((double)ThumbnailSize.Width / composite.Width, (double)ThumbnailSize.Height / composite.Height);
                int w = Math.Max(1, (int)Math.Round(composite.Width * scale));
                int h = Math.Max(1, (int)Math.Round(composite.Height * scale));
                g.DrawImage(composite, new Rectangle((ThumbnailSize.Width - w) / 2, (ThumbnailSize.Height - h) / 2, w, h), new Rectangle(Point.Empty, composite.Size), GraphicsUnit.Pixel);
                thumbnail.Save(Path.Combine(path, "preview.png"), ImageFormat.Png);
            }
        }
    }

    internal sealed class CaptureHistory
    {
        private const int Limit = 50;
        private readonly string root;

        internal CaptureHistory(string root) { this.root = root; }

        private static bool TryReadDate(string path, out DateTime date)
        {
            date = default(DateTime);
            string name = Path.GetFileName(path);
            long ticks;
            Guid id;
            if (name.Length != 52 || name[19] != '-' ||
                !long.TryParse(name.Substring(0, 19), NumberStyles.None, CultureInfo.InvariantCulture, out ticks) ||
                ticks > DateTime.MaxValue.Ticks || !Guid.TryParseExact(name.Substring(20), "N", out id))
                return false;
            date = new DateTime(ticks, DateTimeKind.Utc);
            return true;
        }

        private string[] ListPaths()
        {
            if (!Directory.Exists(root)) return new string[0];
            string[] paths = Directory.GetDirectories(root);
            paths = Array.FindAll(paths, path => { DateTime date; return TryReadDate(path, out date); });
            Array.Sort(paths, StringComparer.Ordinal);
            Array.Reverse(paths);
            return paths;
        }

        internal List<CaptureHistoryEntry> List()
        {
            var entries = new List<CaptureHistoryEntry>();
            foreach (string path in ListPaths())
            {
                if (entries.Count == Limit) break;
                DateTime date;
                if (TryReadDate(path, out date)) entries.Add(new CaptureHistoryEntry(path, date));
            }
            return entries;
        }

        internal void Add(Bitmap source, Rectangle selection, List<Mark> marks, Bitmap composite, int rotation = 0)
        {
            DateTime now = DateTime.UtcNow;
            string[] paths = ListPaths();
            DateTime latest;
            if (paths.Length > 0 && TryReadDate(paths[0], out latest) && now <= latest)
                now = latest.AddTicks(1);
            string name = now.Ticks.ToString("D19", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
            string staging = Path.Combine(root, name + ".tmp");
            try
            {
                new CaptureHistoryEntry(staging, now).Write(source, selection, marks, composite, rotation);
                Directory.Move(staging, Path.Combine(root, name));
            }
            finally { RemoveEntry(staging); }
            for (int i = Limit - 1; i < paths.Length; i++) RemoveEntry(paths[i]);
        }

        private static void RemoveEntry(string path)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                File.Delete(Path.Combine(path, "original.png"));
                File.Delete(Path.Combine(path, "marks.xml"));
                File.Delete(Path.Combine(path, "rotation.txt"));
                File.Delete(Path.Combine(path, "preview.png"));
                Directory.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class HistoryWindow : Form
    {
        private readonly ListView items;
        private readonly ImageList previews;
        private readonly Label hint;

        internal HistoryWindow(Action<CaptureHistoryEntry> open)
        {
            Text = Program.AppName + " · 截图历史";
            Icon = Program.AppIcon;
            ClientSize = new Size(708, 544);
            MinimumSize = new Size(400, 330);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Art.Paper;
            var heading = Theme.Label("截图历史", 18, 10, 280, 35, 18, Theme.Ink, true);
            hint = Theme.Label("", 20, 48, 630, 26, 10, Theme.Muted, false);
            previews = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = CaptureHistoryEntry.ThumbnailSize };
            items = new ListView {
                Bounds = new Rectangle(18, 86, 672, 440), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                View = View.LargeIcon, LargeImageList = previews, MultiSelect = false, HideSelection = false,
                BackColor = Art.Paper, ForeColor = Theme.Ink, AccessibleName = "最近复制的截图"
            };
            items.ItemActivate += delegate {
                if (items.SelectedItems.Count == 1) open((CaptureHistoryEntry)items.SelectedItems[0].Tag);
            };
            Controls.AddRange(new Control[] { heading, hint, items });
        }

        internal void LoadEntries(List<CaptureHistoryEntry> entries)
        {
            items.BeginUpdate();
            try
            {
                items.Items.Clear();
                previews.Images.Clear();
                hint.Text = entries.Count == 0 ? "复制一张截图后，它会出现在这里。" : "最近复制的 " + entries.Count + " 张截图 · 双击继续标注";
                // Materialize the native image list before adding images that will be disposed immediately.
                IntPtr handle = previews.Handle;
                foreach (var entry in entries)
                {
                    var item = new ListViewItem(entry.CopiedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")) { Tag = entry };
                    try
                    {
                        using (var thumbnail = entry.OpenThumbnail()) previews.Images.Add(thumbnail);
                        item.ImageIndex = previews.Images.Count - 1;
                    }
                    catch (IOException) { }
                    catch (ArgumentException) { }
                    catch (UnauthorizedAccessException) { }
                    items.Items.Add(item);
                }
            }
            finally { items.EndUpdate(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) previews.Dispose();
            base.Dispose(disposing);
        }
    }
}
