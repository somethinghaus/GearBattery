// Fotos dos periféricos do próprio utilizador: %LOCALAPPDATA%\GearBattery\devices\<chave>.png (ex.: lg-sl2.png).
// O projeto não inclui fotos das marcas; quem quiser põe as suas. Sem foto, o popup usa o ícone desenhado.
// As imagens só são lidas enquanto o popup está aberto e são libertadas ao fechar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GearBattery
{
    static class DeviceImages
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        public static string Folder
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearBattery\\devices"); }
        }

        // imagem já reduzida a px×px (qualidade alta), ou null se o utilizador não tiver posto nenhuma
        public static Bitmap Get(string key, int px)
        {
            if (string.IsNullOrEmpty(key)) return null;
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

        public static void Release()
        {
            foreach (var b in cache.Values) if (b != null) b.Dispose();
            cache.Clear();
        }
    }
}
