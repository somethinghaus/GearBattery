#if DEVTOOLS   // dev builds only (build.cmd dev); the published exe does not have them
// --langcheck <folder>: for each language, opens the settings and the popup and checks that no text
// is clipped, overlaps another or lacks space; saves images for review. Writes PASS/FAIL per line.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GearBattery
{
    static class LangCheck
    {
        public static int Run(string dir)
        {
            var log = new List<string>();
            int fails = 0;
            Directory.CreateDirectory(dir);
            var devs = new List<Device>
            {
                new Device { Key = "lg-sl2", Model = "PRO X SUPERLIGHT 2", Kind = DeviceKind.Mouse, State = DevState.Ok, Level = 62 },
                new Device { Key = "mchose-v9", Model = "MCHOSE V9 PRO", Kind = DeviceKind.Headset, State = DevState.Ok, Level = 41, Charging = true },
                new Device { Key = "aula-x5", Model = "AULA X5 Ultra", Kind = DeviceKind.Mouse }
            };
            var host = new SettingsHost
            {
                Devices = delegate { return devs; }, AutostartOn = delegate { return false; },
                ToggleAutostart = delegate { }, Changed = delegate { }, ThemeChanged = delegate { },
                ChoosePicture = delegate { }, SetHotkey = delegate { return true; }, PauseHotkey = delegate { }
            };
            string saved = Prefs.Language;
            foreach (var code in Lang.Codes())
            {
                Lang.Apply(code);
                int before = fails;
                SettingsWindow.Show(host);
                var w = SettingsWindow.Current;
                Application.DoEvents();
                foreach (var t in w.Tiles)
                {
                    Control right = null;
                    foreach (Control c in t.Controls) if (!(c is Label)) right = c;
                    foreach (Control c in t.Controls)
                    {
                        var l = c as Label;
                        if (l == null) continue;
                        // the height the Label itself needs at this width (the same calculation it uses to draw itself)
                        Size need = l.GetPreferredSize(new Size(l.Width, 0));
                        bool inside = l.Left >= 0 && l.Right <= t.Width && l.Top >= 0 && l.Bottom <= t.Height && need.Height <= l.Height + 1 && need.Width <= l.Width + 1;
                        bool clear = right == null || l.Right <= right.Left - 4;
                        if (!inside || !clear) { fails++; log.Add("FAIL " + code + " text cut or under a button: \"" + l.Text + "\""); }
                    }
                    var b = right as FlatButton;
                    if (b != null && TextRenderer.MeasureText(b.Text, b.Font).Width > b.Width - 8) { fails++; log.Add("FAIL " + code + " button too narrow: \"" + b.Text + "\""); }
                }
                Shot(w, Path.Combine(dir, "settings_" + code + ".png"));
                w.Close();
                Application.DoEvents();

                // single-line texts that must not be too long
                string title = string.Format(Strings.ReminderTitle, "PRO X SUPERLIGHT 2", 9);
                if (title.Length > 63) { fails++; log.Add("FAIL " + code + " notification title too long"); }
                if (Strings.ReminderText.Length > 200 || Strings.FullText.Length > 200) { fails++; log.Add("FAIL " + code + " notification text too long"); }
                string menuW = Strings.Open + Strings.SettingsMenu + Strings.Quit;
                if (menuW.Contains("\n")) { fails++; log.Add("FAIL " + code + " line break in the menu"); }

                // the history view: the three ranges in their buttons, the title before the settings button
                using (var f = Fonts.Get(12, true))
                    foreach (var t in new[] { Strings.Hours24, Strings.Days7, Strings.Days30 })
                        if (TextRenderer.MeasureText(t, f, Size.Empty, TextFormatFlags.NoPadding).Width > 54) { fails++; log.Add("FAIL " + code + " range too long: \"" + t + "\""); }
                using (var f = Fonts.Get(16, true))
                    if (TextRenderer.MeasureText(Strings.History, f, Size.Empty, TextFormatFlags.NoPadding).Width > 200) { fails++; log.Add("FAIL " + code + " history title too long"); }

                Directory.CreateDirectory(Path.Combine(dir, code));
                Preview.Popups(Path.Combine(dir, code));
                log.Add((fails == before ? "PASS " : "FAIL ") + code + " " + Strings.LanguageName);
            }
            Lang.Apply(saved);
            log.Add(fails == 0 ? "ALL PASS" : fails + " FAIL");
            File.WriteAllLines(Path.Combine(dir, "langcheck.txt"), log.ToArray());
            return fails;
        }

        // the whole page (including the off-screen part) in a single image
        static void Shot(SettingsWindow w, string file)
        {
            var body = w.Controls[0];
            int h = 0;
            foreach (Control c in body.Controls) h = Math.Max(h, c.Bottom - ((Panel)body).AutoScrollPosition.Y);
            using (var bmp = new Bitmap(body.ClientSize.Width, h + 20))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(body.BackColor);
                int oy = -((Panel)body).AutoScrollPosition.Y;
                foreach (Control c in body.Controls)
                {
                    if (c.Width <= 0 || c.Height <= 0) continue;
                    using (var part = new Bitmap(c.Width, c.Height))
                    {
                        c.DrawToBitmap(part, new Rectangle(0, 0, c.Width, c.Height));
                        g.DrawImage(part, c.Left, c.Top + oy);
                    }
                }
                bmp.Save(file);
            }
        }
    }
}
#endif
