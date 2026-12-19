// Fotos dos periféricos do próprio utilizador: %LOCALAPPDATA%\GearBattery\devices\<chave>.png (ex.: lg-sl2.png).
// O projeto não inclui fotos das marcas; quem quiser põe as suas. Sem foto, o popup usa o ícone desenhado.
// As imagens só são lidas enquanto o popup está aberto e são libertadas ao fechar.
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

        internal static bool Off;   // imagens do README: só os ícones de origem, nunca as fotos de quem corre

        public static string Folder
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearBattery\\devices"); }
        }

        // imagem já reduzida a px×px (qualidade alta), ou null se o utilizador não tiver posto nenhuma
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
                    using (var ms = new System.IO.MemoryStream(System.IO.File.ReadAllBytes(f)))   // sem prender o ficheiro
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

        // Importa qualquer imagem (PNG, JPG, WebP do Windows…): tira o fundo branco se tiver, recorta, centra
        // num quadrado de 128 e guarda como <chave>.png. Devolve null se correu bem, ou a razão do erro.
        public static string Import(string key, string file)
        {
            // a chave vira nome de ficheiro: só letras, algarismos e hífen (nada de ..\ nem caminhos)
            if (string.IsNullOrEmpty(key) || !System.Text.RegularExpressions.Regex.IsMatch(key, "^[a-z0-9-]{1,40}$")) return Strings.PictureNoDevice;
            try
            {
                if (new System.IO.FileInfo(file).Length > 20 * 1024 * 1024) return Strings.PictureTooLarge;
                Bitmap src;
                using (var ms = new System.IO.MemoryStream(System.IO.File.ReadAllBytes(file)))
                using (var img = Image.FromStream(ms, false, false))
                {
                    if (img is System.Drawing.Imaging.Metafile) return Strings.PictureUnreadable;   // só imagens de píxeis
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
                GC.Collect();   // as cópias grandes ficam na memória de objetos grandes até uma recolha completa
                return null;
            }
            catch (OutOfMemoryException) { return Strings.PictureUnreadable; }
            catch (ArgumentException) { return Strings.PictureUnreadable; }
            catch (Exception e) { return e.Message; }
        }

        // Fundo branco -> transparente: só quando a imagem não tem transparência e a borda é quase toda branca.
        // Apaga o branco ligado à borda e as zonas brancas grandes fechadas (o interior do arco de uns phones).
        // cópia com no máximo max px no lado maior (uma foto de telemóvel tem 12 MP e o resultado tem 128 px)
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

        // roda como a câmara indicou (EXIF 0x0112), senão as fotos de telemóvel entram deitadas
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
                foreach (int c in px) if (((c >> 24) & 0xFF) < 250) return;   // já tem transparência: fica como está
                Func<int, bool> white = delegate (int c) { return Math.Min(Math.Min((c >> 16) & 0xFF, (c >> 8) & 0xFF), c & 0xFF) >= 232; };
                int border = 0, bw = 0;
                for (int x = 0; x < W; x++) { border += 2; if (white(px[x])) bw++; if (white(px[(H - 1) * W + x])) bw++; }
                for (int y = 0; y < H; y++) { border += 2; if (white(px[y * W])) bw++; if (white(px[y * W + W - 1])) bw++; }
                if (bw < border * 0.9) return;   // fundo que não é branco: não mexe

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
                    // borda: desfaz a mistura com o branco para não ficar um halo claro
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

        // retângulo com tudo o que não é transparente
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
