#if DEVTOOLS   // só nas versões de desenvolvimento (build.cmd dev)
// --readme <pasta>: as imagens do README (logótipo claro/escuro e o popup), sem as fotos de quem corre
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace GearBattery
{
    static class ReadmeShots
    {
        public static void Write(string dir)
        {
            Directory.CreateDirectory(dir);
            DeviceImages.Off = true;
            using (var b = Logo.Render(128, LogoState.Normal, false)) b.Save(Path.Combine(dir, "logo-dark.png"), ImageFormat.Png);
            using (var b = Logo.Render(128, LogoState.Normal, true)) b.Save(Path.Combine(dir, "logo-light.png"), ImageFormat.Png);
            Preview.Popups(dir);
            Logo.WriteSheet(dir);
            LangCheck.Run(Path.Combine(dir, "lang"));   // as definições e o popup em cada língua
        }
    }
}
#endif
