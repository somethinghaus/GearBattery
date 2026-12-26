// Photos of the user's own peripherals: %LOCALAPPDATA%\GearBattery\devices\<key>.png (e.g. lg-sl2.png).
// The project ships no brand photos; users add their own. Without a photo, the popup uses the drawn icon.
// Images are only loaded while the popup is open and are released when it closes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GearBattery
{
    static class DeviceImages
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        internal static string From;   // README images: a folder of freely licensed demo pictures
        internal static bool Off;   // README images: built-in icons only, never the photos of whoever runs it

        public static string Folder
        {
            get { return From ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearBattery\\devices"); }
        }

        // image already scaled to px×px (high quality), or null if the user has not added one
        public static Bitmap Get(string key, int px)
        {
            if (string.IsNullOrEmpty(key) || Off) return null;
            string id = key + "@" + px;
            Bitmap b;
            if (cache.TryGetValue(id, out b)) return b;
            b = null;
            try
            {
                string f = System.IO.Path.Combine(Folder, key + ".png");
                if (System.IO.File.Exists(f))
                    using (var ms = new System.IO.MemoryStream(System.IO.File.ReadAllBytes(f)))   // without locking the file
                    using (var src = new Bitmap(ms))
                    {
                        b = new Bitmap(px, px, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(b))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.CompositingQuality = CompositingQuality.HighQuality;
                            float s = Math.Min((float)px / src.Width, (float)px / src.Height);
                            float w = src.Width * s, h = src.Height * s;
                            g.DrawImage(src, (px - w) / 2f, (px - h) / 2f, w, h);
                        }
                    }
            }
            catch { b = null; }
            cache[id] = b;
            return b;
        }

        public static bool HasCustom(string key)
        {
            return System.IO.File.Exists(System.IO.Path.Combine(Folder, key + ".png"));
        }

        public static void RemoveCustom(string key)
        {
            try { System.IO.File.Delete(System.IO.Path.Combine(Folder, key + ".png")); } catch { }
            Release();
        }

        // Imports any image (PNG, JPG, WebP via Windows…): removes a white background if present, crops, centers
        // in a 128 square and saves it as <key>.png. Returns null on success, or the error reason.
        public static string Import(string key, string file)
        {
            // the key becomes a file name: letters, digits and hyphen only (no ..\ or paths)
            if (string.IsNullOrEmpty(key) || !System.Text.RegularExpressions.Regex.IsMatch(key, "^[a-z0-9-]{1,40}$")) return Strings.PictureNoDevice;
            try
            {
                if (new System.IO.FileInfo(file).Length > 20 * 1024 * 1024) return Strings.PictureTooLarge;
                Bitmap src;
                using (var ms = new System.IO.MemoryStream(System.IO.File.ReadAllBytes(file)))
                using (var img = Image.FromStream(ms, false, false))
                {
                    if (img is System.Drawing.Imaging.Metafile) return Strings.PictureUnreadable;   // raster images only
                    if ((long)img.Width * img.Height > 100L * 1000 * 1000) return Strings.PictureTooLarge;
                    Upright(img);
                    src = Shrink(img, 1024);
                }
                using (src)
                {
                    Cutout(src);
                    Rectangle box = ContentBox(src);
                    if (box.Width < 4 || box.Height < 4) return Strings.PictureNoDevice;
                    int side = Math.Max(box.Width, box.Height);
                    using (var outBmp = new Bitmap(128, 128, PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(outBmp))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.CompositingQuality = CompositingQuality.HighQuality;
                            float k = 128f / side;
                            float w = box.Width * k, h = box.Height * k;
                            g.DrawImage(src, new RectangleF((128 - w) / 2, (128 - h) / 2, w, h), box, GraphicsUnit.Pixel);
                        }
                        System.IO.Directory.CreateDirectory(Folder);
                        outBmp.Save(System.IO.Path.Combine(Folder, key + ".png"), ImageFormat.Png);
                    }
                }
                Release();
                GC.Collect();   // large copies stay on the large object heap until a full collection
                return null;
            }
            catch (OutOfMemoryException) { return Strings.PictureUnreadable; }
            catch (ArgumentException) { return Strings.PictureUnreadable; }
            catch (Exception e) { return e.Message; }
        }

        // White background -> transparent: only when the image has no transparency and the border is almost entirely white.
        // Removes white connected to the border and large enclosed white areas (e.g. the inside of a headset's arc).
        // copy with at most max px on the longer side (a phone photo is 12 MP and the result is 128 px)
        internal static Bitmap Shrink(Image b, int max)
        {
            double k = Math.Min(1.0, (double)max / Math.Max(b.Width, b.Height));
            int w = Math.Max(1, (int)Math.Round(b.Width * k)), h = Math.Max(1, (int)Math.Round(b.Height * k));
            var r = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(r))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(b, 0, 0, w, h);
            }
            return r;
        }

        // rotate as the camera indicated (EXIF 0x0112), otherwise phone photos come in sideways
        static void Upright(Image img)
        {
            try
            {
                if (Array.IndexOf(img.PropertyIdList, 0x0112) < 0) return;
                int o = img.GetPropertyItem(0x0112).Value[0];
                RotateFlipType t = o == 3 ? RotateFlipType.Rotate180FlipNone : o == 6 ? RotateFlipType.Rotate90FlipNone
                                 : o == 8 ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone;
                if (t != RotateFlipType.RotateNoneFlipNone) img.RotateFlip(t);
            }
            catch { }
        }

        internal static void Cutout(Bitmap b)
        {
            int W = b.Width, H = b.Height;
            var data = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var px = new int[W * H];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            try
            {
                foreach (int c in px) if (((c >> 24) & 0xFF) < 250) return;   // already has transparency: leave as is
                Func<int, bool> white = delegate (int c) { return Math.Min(Math.Min((c >> 16) & 0xFF, (c >> 8) & 0xFF), c & 0xFF) >= 232; };
                int border = 0, bw = 0;
                for (int x = 0; x < W; x++) { border += 2; if (white(px[x])) bw++; if (white(px[(H - 1) * W + x])) bw++; }
                for (int y = 0; y < H; y++) { border += 2; if (white(px[y * W])) bw++; if (white(px[y * W + W - 1])) bw++; }
                if (bw < border * 0.9) return;   // background is not white: leave it alone

                var bg = new bool[W * H];
                var seen = new bool[W * H];
                var stack = new Stack<int>();
                var comp = new List<int>();
                int minEnclosed = Math.Max(40, W * H / 1000);
                for (int start = 0; start < px.Length; start++)
                {
                    if (seen[start] || !white(px[start])) continue;
                    comp.Clear(); stack.Push(start); seen[start] = true;
                    bool touches = false;
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop(); comp.Add(i);
                        int x = i % W, y = i / W;
                        if (x == 0 || y == 0 || x == W - 1 || y == H - 1) touches = true;
                        if (x > 0) Visit(i - 1, px, seen, stack, white);
                        if (x < W - 1) Visit(i + 1, px, seen, stack, white);
                        if (y > 0) Visit(i - W, px, seen, stack, white);
                        if (y < H - 1) Visit(i + W, px, seen, stack, white);
                    }
                    if (touches || comp.Count >= minEnclosed) foreach (int i in comp) bg[i] = true;
                }
                for (int i = 0; i < px.Length; i++)
                {
                    if (bg[i]) { px[i] = 0; continue; }
                    int x = i % W, y = i / W;
                    bool edge = (x > 0 && bg[i - 1]) || (x < W - 1 && bg[i + 1]) || (y > 0 && bg[i - W]) || (y < H - 1 && bg[i + W]);
                    if (!edge) continue;
                    // edge: undo the blend with white to avoid a light halo
                    int c = px[i], r = (c >> 16) & 0xFF, g = (c >> 8) & 0xFF, bl = c & 0xFF;
                    float a = Math.Max(0f, Math.Min(1f, (255 - Math.Min(Math.Min(r, g), bl)) / 255f * 1.5f));
                    if (a < 0.03f) { px[i] = 0; continue; }
                    Func<int, int> un = delegate (int v) { return Math.Max(0, Math.Min(255, (int)((v - (1 - a) * 255) / a))); };
                    px[i] = ((int)(a * 255) << 24) | (un(r) << 16) | (un(g) << 8) | un(bl);
                }
                System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
            finally { b.UnlockBits(data); }
        }

        static void Visit(int j, int[] px, bool[] seen, Stack<int> st, Func<int, bool> white)
        {
            if (!seen[j] && white(px[j])) { seen[j] = true; st.Push(j); }
        }

        // rectangle covering everything that is not transparent
        internal static Rectangle ContentBox(Bitmap b)
        {
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
            var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var px = new int[b.Width * b.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            b.UnlockBits(data);
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    if (((px[y * b.Width + x] >> 24) & 0xFF) > 8) { if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }
            return x1 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        public static void Release()
        {
            foreach (var b in cache.Values) if (b != null) b.Dispose();
            cache.Clear();
        }
    }
}
