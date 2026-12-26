#if DEVTOOLS   // dev builds only (build.cmd dev)
// --readme <folder>: the README images (light/dark logo and the popup), without the photos of whoever runs it
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace GearBattery
{
    static class ReadmeShots
    {
        public static void Write(string dir, string photos)
        {
            Directory.CreateDirectory(dir);
            DeviceImages.Off = photos == null; DeviceImages.From = photos;
            using (var b = Logo.Mark(128, false)) b.Save(Path.Combine(dir, "logo-dark.png"), ImageFormat.Png);
            using (var b = Logo.Mark(128, true)) b.Save(Path.Combine(dir, "logo-light.png"), ImageFormat.Png);
            Preview.Popups(dir);
            Logo.WriteSheet(dir);
            LangCheck.Run(Path.Combine(dir, "lang"));   // the settings and the popup in each language
        }
    }
}
#endif
