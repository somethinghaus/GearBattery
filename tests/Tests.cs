// Framework-free tests: each test is a method; the program prints PASS n or FAIL <name> and exits with 0/1.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace GearBattery.Tests
{
    static class Program
    {
        static int Main()
        {
            int pass = 0, fail = 0;
            foreach (var m in typeof(Program).GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
            {
                if (!m.Name.StartsWith("T_")) continue;
                try { m.Invoke(null, null); pass++; }
                catch (TargetInvocationException e) { fail++; Console.WriteLine("FAIL " + m.Name.Substring(2) + ": " + e.InnerException.Message); }
            }
            Console.WriteLine(fail == 0 ? "PASS " + pass : "FAILED " + fail + " of " + (pass + fail));
            return fail == 0 ? 0 : 1;
        }

        static void Eq<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(what + ": expected " + expected + ", got " + actual);
        }
        static void True(bool c, string what) { if (!c) throw new Exception(what); }

        // ---------------------------------------------------------------- Task 1
        static void T_History_MigratesOldKeys()
        {
            Eq("aula-x5", History.MigrateKey("M"), "M");
            Eq("mchose-v9", History.MigrateKey("H"), "H");
            Eq("lg-sl2", History.MigrateKey("lg-sl2"), "lg-sl2");
        }

        static void T_Device_ConnectedOnlyWhenOk()
        {
            foreach (DevState s in new[] { DevState.Off, DevState.Sleep, DevState.NoReceiver })
                True(!new Device { State = s }.Connected, s + " should not be connected");
            True(new Device { State = DevState.Ok }.Connected, "Ok should be connected");
        }

        // ---------------------------------------------------------------- Task 2
        static byte[] Reply(byte dev, byte feat, byte fs, params byte[] args)
        {
            var r = new byte[20]; r[0] = 0x11; r[1] = dev; r[2] = feat; r[3] = fs;
            for (int i = 0; i < args.Length; i++) r[4 + i] = args[i];
            return r;
        }

        static void T_Request_Layout()
        {
            var r = Hidpp.Request(1, 0x06, 1);
            Eq(20, r.Length, "length"); Eq((byte)0x11, r[0], "[0]"); Eq((byte)1, r[1], "[1]");
            Eq((byte)6, r[2], "[2]"); Eq((byte)0x1B, r[3], "[3]");
        }

        static void T_ParseReply_OtherSoftwareIdIgnored()
        {
            True(!Hidpp.IsOurReply(Reply(1, 6, 0x11), 1, 6, 1), "swId 1 must be ignored");
            True(Hidpp.IsOurReply(Reply(1, 6, 0x1B), 1, 6, 1), "swId 0x0B must match");
        }

        static void T_ParseReply_ErrorDetected()
        {
            True(Hidpp.IsError(Reply(1, 0xFF, 0x1B)), "0xFF");
            True(Hidpp.IsError(Reply(1, 0x8F, 0x1B)), "0x8F");
            True(!Hidpp.IsError(Reply(1, 0x06, 0x1B)), "0x06");
        }

        static void T_Parse1004()
        {
            var b = Hidpp.Parse1004Status(Reply(1, 6, 0x1B, 62, 0, 0));
            Eq(62, b.Level, "level"); True(!b.Charging, "not charging");
            True(Hidpp.Parse1004Status(Reply(1, 6, 0x1B, 62, 0, 1)).Charging, "charging");
            var f = Hidpp.Parse1004Status(Reply(1, 6, 0x1B, 97, 0, 3));
            True(f.Full, "full"); Eq(100, f.Level, "full level");
        }

        static void T_Voltage()
        {
            Eq(100, Hidpp.VoltageToPercent(4186), "4186"); Eq(0, Hidpp.VoltageToPercent(3500), "3500");
            Eq(50, Hidpp.VoltageToPercent(3811), "3811"); Eq(100, Hidpp.VoltageToPercent(4300), "4300");
            Eq(0, Hidpp.VoltageToPercent(3000), "3000");
        }

        // ---------------------------------------------------------------- Task 3
        static void T_PickBatteryFeature()
        {
            Eq((byte)6, LogitechReader.PickBatteryFeature(6, 0, 0), "1004");
            Eq((byte)8, LogitechReader.PickBatteryFeature(0, 8, 0), "1000");
            Eq((byte)9, LogitechReader.PickBatteryFeature(0, 0, 9), "1001");
            Eq((byte)0, LogitechReader.PickBatteryFeature(0, 0, 0), "none");
        }

        static void T_ParseReply_ErrorMeansUnreachable()
        {
            var d = new Device { Key = "lg-sl2", State = DevState.Ok, Level = 60 };
            var rd = new LogitechReader(d, delegate { }, delegate (Device x, Action a) { a(); });
            rd.OnReport(Reply(1, 0x8F, 0x06, 0x1B, 0x09));   // [3] feature, [4] function|swId, [5] code
            True(!d.Connected, "an unreachable reply must hide the device");
        }

        static void T_Logitech_BatteryReplyAccepted()
        {
            var d = new Device { Key = "lg-sl2" };
            var rd = new LogitechReader(d, delegate { }, delegate (Device x, Action a) { a(); });
            rd.SetFeatureForTest(6, 0x1004);
            rd.OnReport(Reply(1, 6, 0x1B, 62, 0, 0));
            True(d.Connected, "connected after a battery reply"); Eq(62, d.Level, "level");
        }

        // ---------------------------------------------------------------- Task 4
        static Device Dev(string key, int level, DevState st, bool chg)
        {
            return new Device { Key = key, Name = key, Model = key, Level = level, State = st, Charging = chg };
        }

        static void T_Risk_Threshold()
        {
            int keep = Risk.Threshold; Risk.Threshold = 15;
            try
            {
                True(Risk.IsAtRisk(Dev("a", 14, DevState.Ok, false)), "14 at risk");
                True(!Risk.IsAtRisk(Dev("a", 15, DevState.Ok, false)), "15 not at risk");
                True(!Risk.IsAtRisk(Dev("a", 9, DevState.Ok, true)), "charging not at risk");
                True(!Risk.IsAtRisk(Dev("a", 5, DevState.Off, false)), "off not at risk");
                Risk.Threshold = 5;
                True(!Risk.IsAtRisk(Dev("a", 9, DevState.Ok, false)), "9 with threshold 5");
                True(Risk.IsAtRisk(Dev("a", 4, DevState.Ok, false)), "4 with threshold 5");
            }
            finally { Risk.Threshold = keep; }
        }

        static void T_Rows_OnlyConnected()
        {
            var rows = Rows.Build(new[] { Dev("a", 50, DevState.Ok, false), Dev("b", 50, DevState.Off, false), Dev("c", 30, DevState.Ok, false) },
                                  delegate (Device d) { return null; });
            Eq(2, rows.Count, "count"); Eq("a", rows[0].Name, "first"); Eq("c", rows[1].Name, "second");
        }

        static void T_Rows_Detail()
        {
            var d = Dev("a", 50, DevState.Ok, false);
            Eq("~3 h left", Rows.Build(new[] { d }, delegate (Device x) { return "~3 h left"; })[0].Detail, "estimate");
                        Eq("learning…", Rows.Build(new[] { d }, delegate (Device x) { return null; })[0].Detail, "null");
            d.Full = true;
            Eq("fully charged", Rows.Build(new[] { d }, delegate (Device x) { return null; })[0].Detail, "full");
        }

        static void T_Rows_Accent()
        {
            int keep = Risk.Threshold; Risk.Threshold = 15;
            try
            {
                Func<Device, string> e = delegate (Device x) { return null; };
                Eq(Accent.Charging, Rows.Build(new[] { Dev("a", 9, DevState.Ok, true) }, e)[0].Accent, "charging");
                Eq(Accent.Risk, Rows.Build(new[] { Dev("a", 9, DevState.Ok, false) }, e)[0].Accent, "risk");
                Eq(Accent.Normal, Rows.Build(new[] { Dev("a", 60, DevState.Ok, false) }, e)[0].Accent, "normal");
            }
            finally { Risk.Threshold = keep; }
        }

        // ---------------------------------------------------------------- Task 5
        static void T_Logo_Sizes()
        {
            foreach (int px in new[] { 16, 20, 24, 32 })
                foreach (bool light in new[] { false, true })
                    using (var n = Logo.Render(px, LogoState.Normal, light))
                    using (var r = Logo.Render(px, LogoState.Risk, light))
                    {
                        Eq(px, n.Width, "width " + px); Eq(px, n.Height, "height " + px);
                        bool any = false, diff = false;
                        for (int y = 0; y < px; y++)
                            for (int x = 0; x < px; x++)
                            {
                                var a = n.GetPixel(x, y); var b = r.GetPixel(x, y);
                                if (a.A > 0) any = true;
                                if (a.ToArgb() != b.ToArgb()) diff = true;
                            }
                        True(any, "visible pixels at " + px); True(diff, "normal and risk differ at " + px);
                    }
        }

        // ---------------------------------------------------------------- Final review fixes
        static LogitechReader Reader(Device d) { return new LogitechReader(d, delegate { }, delegate (Device x, Action a) { a(); }); }

        static void T_Final_OtherAppsErrorIgnored()
        {
            var d = new Device { Key = "lg-sl2", State = DevState.Ok, Level = 60 };
            Reader(d).OnReport(Reply(1, 0x8F, 0x06, 0x11, 0x09));   // swId 1: request from LG HUB
            True(d.Connected, "an error for another app's request must be ignored");
        }

        static void T_Final_ProbeNotRestartedWhileInFlight()
        {
            var rd = Reader(new Device { Key = "lg-sl2" });
            True(rd.NextQuery() != null, "first query starts discovery");
            True(rd.NextQuery() == null, "a second query within 2 s must not restart discovery");
        }

        static void T_Final_WiredWithoutBatteryFallsBackToReceiver()
        {
            var d = new Device { Key = "lg-sl2" };
            var rd = Reader(d);
            rd.BeginWiredProbeForTest();
            Eq((byte)0xFF, rd.DevIndex, "probing the cable");
            for (int i = 0; i < 3; i++) rd.OnReport(Reply(0xFF, 0x00, 0x0B, 0x00));   // root: feature absent (index 0)
            Eq((byte)0x01, rd.DevIndex, "a cable device without battery must not replace the receiver");
        }

        // ---------------------------------------------------------------- Peripheral photos
        static void T_Picture_WhiteBackgroundRemoved()
        {
            using (var b = new System.Drawing.Bitmap(200, 200))
            {
                using (var g = System.Drawing.Graphics.FromImage(b))
                {
                    g.Clear(System.Drawing.Color.White);
                    using (var pen = new System.Drawing.Pen(System.Drawing.Color.Black, 20)) g.DrawEllipse(pen, 30, 30, 140, 140);   // ring: large enclosed white interior
                    g.FillRectangle(System.Drawing.Brushes.Black, 5, 90, 20, 20);
                    g.FillRectangle(System.Drawing.Brushes.White, 12, 97, 4, 4);   // small highlight: stays
                }
                DeviceImages.Cutout(b);
                True(b.GetPixel(2, 2).A == 0, "background corner becomes transparent");
                True(b.GetPixel(100, 100).A == 0, "large enclosed white area becomes transparent");
                True(b.GetPixel(100, 31).A == 255, "the device itself stays opaque");
                True(b.GetPixel(13, 98).A == 255, "a small white highlight on the device is kept");
                var box = DeviceImages.ContentBox(b);
                True(box.Left <= 5 && box.Right >= 170, "content box covers the device");
            }
        }

        static void T_Picture_DarkBackgroundUntouched()
        {
            using (var b = new System.Drawing.Bitmap(50, 50))
            {
                using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.FromArgb(30, 30, 30));
                DeviceImages.Cutout(b);
                True(b.GetPixel(1, 1).A == 255, "a photo without a white background is left as it is");
            }
        }

        // ---------------------------------------------------------------- Charge reminder
        static Device Low(int lvl) { return new Device { Key = "lg-sl2", Model = "PRO X SUPERLIGHT 2", State = DevState.Ok, Level = lvl }; }

        static void T_Reminder_OnceOutsideGame()
        {
            Risk.Threshold = 15; Reminder.Enabled = true; Reminder.ResetForTest();
            var d = Low(9);
            Eq(1, Reminder.Due(new[] { d }, false).Count, "low and not gaming: remind");
            Eq(0, Reminder.Due(new[] { d }, false).Count, "only once");
        }

        static void T_Reminder_WaitsWhileGaming()
        {
            Risk.Threshold = 15; Reminder.Enabled = true; Reminder.ResetForTest();
            var d = Low(9);
            Eq(0, Reminder.Due(new[] { d }, true).Count, "never while a game is in front");
            True(Reminder.Pending(new[] { d }), "kept for later");
            Eq(1, Reminder.Due(new[] { d }, false).Count, "shown after leaving the game");
        }

        static void T_Reminder_RearmsAfterCharging()
        {
            Risk.Threshold = 15; Reminder.Enabled = true; Reminder.ResetForTest();
            var d = Low(9);
            Reminder.Due(new[] { d }, false);
            d.Charging = true; Reminder.Due(new[] { d }, false);
            d.Charging = false; d.Level = 12;
            Eq(1, Reminder.Due(new[] { d }, false).Count, "after a charge it may remind again");
        }

        static void T_Reminder_NoFlapAroundThreshold()
        {
            Risk.Threshold = 15; Reminder.Enabled = true; Reminder.ResetForTest();
            var d = Low(14);
            Reminder.Due(new[] { d }, false);
            d.Level = 16; Reminder.Due(new[] { d }, false);   // reading jitter, not a charge
            d.Level = 14;
            Eq(0, Reminder.Due(new[] { d }, false).Count, "jitter around the threshold does not remind twice");
        }

        static void T_Reminder_Off()
        {
            Risk.Threshold = 15; Reminder.Enabled = false; Reminder.ResetForTest();
            Eq(0, Reminder.Due(new[] { Low(5) }, false).Count, "switched off in the menu: no reminder");
            Reminder.Enabled = true;
        }

        // ---------------------------------------------------------------- Per-device and general settings
        static Device Dev(string key, int lvl) { return new Device { Key = key, Model = key.ToUpper(), State = DevState.Ok, Level = lvl }; }
        static Func<Device, string> NoEstimate = delegate { return "~1 h"; };

        static void Fresh() { Prefs.ResetForTest(); Risk.Threshold = 10; Reminder.Enabled = true; Reminder.ResetForTest(); }

        static void T_Prefs_RenameShownEverywhere()
        {
            Fresh();
            var d = Dev("lg-sl2", 50);
            Eq("LG-SL2", Prefs.DisplayName(d), "no name: model");
            Prefs.Device("lg-sl2").Name = "Desk mouse";
            Eq("Desk mouse", Prefs.DisplayName(d), "renamed");
            Eq("Desk mouse", Rows.Build(new[] { d }, NoEstimate)[0].Model, "popup row uses the new name");
            Prefs.Device("lg-sl2").Name = "   ";
            Eq("LG-SL2", Prefs.DisplayName(d), "blank name falls back to the model");
        }

        static void T_Prefs_HiddenDeviceIsSilent()
        {
            Fresh();
            var d = Dev("aula-x5", 5);
            Prefs.Device("aula-x5").Hidden = true;
            Eq(0, Rows.Build(new[] { d }, NoEstimate).Count, "hidden: not in the popup");
            True(!Risk.Any(new[] { d }), "hidden: never turns the icon red");
            Eq(0, Reminder.Due(new[] { d }, false).Count, "hidden: no reminder");
        }

        static void T_Prefs_OwnThresholdWins()
        {
            Fresh();
            var a = Dev("lg-sl2", 15); var b = Dev("mchose-v9", 15);
            Prefs.Device("lg-sl2").Threshold = 20;
            True(Risk.IsAtRisk(a), "own 20% alert: 15% is low");
            True(!Risk.IsAtRisk(b), "general 10% alert: 15% is fine");
        }

        static void T_Prefs_TimesOff()
        {
            Fresh();
            Prefs.ShowTimes = false;
            var a = Dev("lg-sl2", 50); var c = Dev("mchose-v9", 40); c.Charging = true;
            var rows = Rows.Build(new Device[] { a, c }, NoEstimate);
            Eq("", rows[0].Detail, "times off: no estimate");
            Eq(Strings.Charging, rows[1].Detail, "times off: just 'charging'");
            Prefs.ShowTimes = true;
        }

        static void T_Full_OncePerCharge()
        {
            Fresh();
            var d = Dev("mchose-v9", 100); d.Charging = true; d.Full = true;
            Eq(1, Reminder.FullDue(new[] { d }, false).Count, "full while plugged in: tell once");
            Eq(0, Reminder.FullDue(new[] { d }, false).Count, "only once");
            d.Charging = false; d.Full = false; d.Level = 98; Reminder.FullDue(new[] { d }, false);
            d.Charging = true; d.Full = true; d.Level = 100;
            Eq(1, Reminder.FullDue(new[] { d }, false).Count, "next charge: tell again");
        }

        static void T_Full_WaitsAndCanBeOff()
        {
            Fresh();
            var d = Dev("mchose-v9", 100); d.Charging = true; d.Full = true;
            Eq(0, Reminder.FullDue(new[] { d }, true).Count, "never while a game is in front");
            True(Reminder.Pending(new[] { d }), "kept for later");
            Eq(1, Reminder.FullDue(new[] { d }, false).Count, "after the game");
            Fresh(); Prefs.NotifyFull = false;
            Eq(0, Reminder.FullDue(new[] { d }, false).Count, "switched off");
            Prefs.NotifyFull = true;
        }

        // ---------------------------------------------------------------- Keyboard shortcut
        static void T_Hotkey_NeedsCtrlOrAlt()
        {
            True(Hotkey.Valid(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.B), "Ctrl+Alt+B is fine");
            True(!Hotkey.Valid(System.Windows.Forms.Keys.B), "a plain letter would block typing");
            True(!Hotkey.Valid(System.Windows.Forms.Keys.Shift | System.Windows.Forms.Keys.B), "Shift+letter is just a capital letter");
            True(!Hotkey.Valid(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.ControlKey), "modifiers alone are not a shortcut");
            True(Hotkey.Valid(System.Windows.Forms.Keys.F13), "spare function keys F13-F24 work alone");
            True(!Hotkey.Valid(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.C), "Ctrl+C is copy: not allowed");
        }

        static void T_Hotkey_Text()
        {
            Eq("Ctrl + Alt + B", Hotkey.Text(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.B), "readable");
            Eq("Ctrl + Shift + F9", Hotkey.Text(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Shift | System.Windows.Forms.Keys.F9), "function key");
            Eq("Ctrl + Alt + 5", Hotkey.Text(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.D5), "digits without the D");
            Eq(Strings.HotkeyOff, Hotkey.Text(System.Windows.Forms.Keys.None), "off");
        }

        static void T_Hotkey_Win32Modifiers()
        {
            Eq(0x4000 | 0x1 | 0x2, Hotkey.Modifiers(System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.B), "MOD_ALT|MOD_CONTROL|MOD_NOREPEAT");
        }

        // ---------------------------------------------------------------- Language pack
        static void T_Lang_EveryLanguageIsComplete()
        {
            var keys = Lang.Keys();
            True(keys.Count > 60, "the strings are discovered (" + keys.Count + ")");
            foreach (var code in Lang.Codes())
            {
                var t = Lang.Read(code);
                foreach (var k in keys) True(t.ContainsKey(k), code + " is missing " + k);
                foreach (var k in t.Keys) True(keys.Contains(k), code + " has an unknown key " + k);
            }
        }

        static void T_Lang_PlaceholdersMatchEnglish()
        {
            var en = Lang.English();
            var rx = new System.Text.RegularExpressions.Regex(@"\{\d\}");
            foreach (var code in Lang.Codes())
                foreach (var e in Lang.Read(code))
                {
                    var want = new List<string>(); foreach (System.Text.RegularExpressions.Match m in rx.Matches(en[e.Key])) want.Add(m.Value); want.Sort();
                    var got = new List<string>(); foreach (System.Text.RegularExpressions.Match m in rx.Matches(e.Value)) got.Add(m.Value); got.Sort();
                    Eq(string.Join(",", want.ToArray()), string.Join(",", got.ToArray()), code + " " + e.Key + " placeholders");
                    True(e.Value.Trim().Length > 0, code + " " + e.Key + " is empty");
                }
        }

        static void T_Lang_FromWindowsLanguage()
        {
            Eq("pt-BR", Lang.FromCulture("pt-BR"), "Brazil");
            Eq("pt-PT", Lang.FromCulture("pt-PT"), "Portugal");
            Eq("pt-PT", Lang.FromCulture("pt-AO"), "other Portuguese: European spelling");
            Eq("en-GB", Lang.FromCulture("en-AU"), "Australia: British spelling");
            Eq("en-US", Lang.FromCulture("en-US"), "US");
            Eq("zh-Hant", Lang.FromCulture("zh-TW"), "Taiwan: traditional");
            Eq("zh-Hans", Lang.FromCulture("zh-CN"), "China: simplified");
            Eq("de", Lang.FromCulture("de-AT"), "Austria: German");
            Eq("en-US", Lang.FromCulture("sw-KE"), "no translation: English");
        }

        static void T_Lang_ApplyAndBack()
        {
            Lang.Apply("de");
            True(Strings.Quit != "Quit", "German is applied");
            Lang.Apply("en-US");
            Eq("Quit", Strings.Quit, "back to English");
            Eq("GearBattery", Strings.AppName, "the brand is never translated");
        }

        static void T_Time_Formats()
        {
            Lang.Apply("en-US");
            Eq("~40 min", History.Fmt(0.66), "minutes");
            Eq("~1 h 10", History.Fmt(1.17), "hours and minutes");
            Eq("~14 h", History.Fmt(14), "hours");
            Eq("~2 d 3 h", History.Fmt(51), "days");
            Lang.Apply("ko");
            True(History.Fmt(14).Contains("시간"), "Korean hours");
            Lang.Apply("en-US");
        }

        static void T_Lang_EnglishFileMatchesCode()
        {
            var en = Lang.English();
            foreach (var e in Lang.Read("en-US")) Eq(en[e.Key], e.Value, "lang/en-US.txt " + e.Key + " (the code is the source)");
        }

        static void T_Lang_ResetGoesBackToWindowsLanguage()
        {
            Fresh(); Prefs.Language = "de"; Prefs.ResetForTest();
            Eq("", Prefs.Language, "reset: follow Windows again");
        }

        static void T_ChangeGate_OnlyRealChanges()
        {
            var g = new ChangeGate();
            var d = new Device { Key = "k", State = DevState.Ok, Level = 50 };
            Eq(true, g.Changed(d), "first reading is news");
            Eq(false, g.Changed(d), "same reading again: no redraw");
            d.Level = 49; Eq(true, g.Changed(d), "level moved");
            d.Charging = true; Eq(true, g.Changed(d), "started charging");
            d.State = DevState.Sleep; Eq(true, g.Changed(d), "went to sleep");
            Eq(false, g.Changed(d), "still asleep");
        }

        // ---------------------------------------------------------------- Final review
        static void T_Review_FullAsTheReadersReportIt()
        {
            Fresh();
            var d = Dev("lg-sl2", 100); d.Charging = false; d.Full = true;   // this is how the readers report "full"
            Eq(1, Reminder.FullDue(new[] { d }, false).Count, "full with the cable in: tell once");
            d.Charging = true; d.Full = false;
            Eq(0, Reminder.FullDue(new[] { d }, false).Count, "charger flips back to charging at 100: no repeat");
            d.Charging = false; d.Full = true;
            Eq(0, Reminder.FullDue(new[] { d }, false).Count, "and back to full: still no repeat");
            d.Charging = false; d.Full = false; d.Level = 97; Reminder.FullDue(new[] { d }, false);
            d.Full = true; d.Level = 100;
            Eq(1, Reminder.FullDue(new[] { d }, false).Count, "unplugged and charged again: tell again");
        }

        static void T_Review_SettingsRebuildFreesTheOldPage()
        {
            var host = new SettingsHost
            {
                Devices = delegate { return new List<Device>(); }, AutostartOn = delegate { return false; },
                ToggleAutostart = delegate { }, Changed = delegate { }, ThemeChanged = delegate { },
                ChoosePicture = delegate { }, SetHotkey = delegate { return true; }, PauseHotkey = delegate { }
            };
            SettingsWindow.Show(host);
            var w = SettingsWindow.Current;
            var old = w.Controls[0];
            w.RebuildForTest();
            True(old.IsDisposed, "the previous page and its fonts are released");
            w.Close(); w.Dispose();
        }

        static void T_Review_BigPictureIsScaledFirst()
        {
            using (var big = new System.Drawing.Bitmap(4000, 3000))
            using (var small = DeviceImages.Shrink(big, 1024))
            {
                True(small.Width <= 1024 && small.Height <= 1024, "work on at most 1024 px");
                Eq(4 * small.Height / 3, small.Width, "keeps the shape");
            }
            using (var tiny = new System.Drawing.Bitmap(300, 200))
            using (var same = DeviceImages.Shrink(tiny, 1024)) Eq(300, same.Width, "small pictures untouched");
        }

        static void T_Review_SilentWiredDeviceFallsBackToReceiver()
        {
            var d = new Device { Key = "lg-sl2" };
            var rd = Reader(d);
            rd.BeginWiredProbeForTest();
            rd.AgeQueryForTest(3);
            rd.CheckTimeout();
            Eq((byte)0x01, rd.DevIndex, "a cable device that never answers must not hide the receiver");
        }

        static void T_Review_BadHistoryLineSkipped()
        {
            Eq(null, History.ParseLine("lg-sl2,2026-12-0"), "half-written line");
            Eq(null, History.ParseLine("lg-sl2,2026-12-01T10:00:00,abc,C,1"), "not a number");
            Eq(null, History.ParseLine("lg-sl2,2026-12-01T10:00:00,50,,1"), "empty kind");
            True(History.ParseLine("lg-sl2,2026-12-01T10:00:00,50,C,1") != null, "good line kept");
        }

        static void T_Review_HidReportLengthBounded()
        {
            Eq(false, HidLink.UsableLength(0), "no input report");
            Eq(true, HidLink.UsableLength(20), "HID++ long report");
            Eq(true, HidLink.UsableLength(64), "vendor report");
            Eq(false, HidLink.UsableLength(5000), "a device declaring a huge report is not opened");
        }

        static void T_Review_BrokenTranslationKeepsEnglish()
        {
            var en = Lang.English();
            Eq(false, Lang.SamePlaceholders(en["Left"], "{1} left"), "wrong placeholder");
            Eq(false, Lang.SamePlaceholders(en["Left"], "left"), "missing placeholder");
            Eq(true, Lang.SamePlaceholders(en["Left"], "noch {0}"), "same placeholder");
        }

        // ---------------------------------------------------------------- Razer (beta)
        // a device reply: [0] report ID, [1] status, [2] transaction ID, [6] size, [7] class, [8] command, [9..] arguments
        static byte[] RzReply(byte status, byte txn, byte cls, byte id, params byte[] args)
        {
            var r = new byte[Razer.ReportLen];
            r[1] = status; r[2] = txn; r[6] = 2; r[7] = cls; r[8] = id;
            for (int i = 0; i < args.Length; i++) r[9 + i] = args[i];
            return r;
        }

        // a fake mouse that only answers one transaction ID
        class FakeRazer
        {
            public byte Txn = 0x1F, Raw = 191, Charging = 0, Status = 2;
            public readonly List<byte> Tried = new List<byte>();
            public byte[] Exchange(string path, byte[] req)
            {
                Tried.Add(req[2]);
                if (req[2] != Txn) return RzReply(0x03, req[2], req[7], req[8]);
                byte arg = req[8] == 0x80 ? Raw : Charging;
                return RzReply(Status, req[2], req[7], req[8], 0, arg);
            }
        }

        static List<RazerHid> RzFound(params string[] products)
        {
            var l = new List<RazerHid>();
            for (int i = 0; i < products.Length; i++) l.Add(new RazerHid { Path = "p" + i, Product = products[i] });
            return l;
        }

        static void T_Razer_RequestLayout()
        {
            var r = Razer.Request(0x1F, 0x07, 0x80, 0x02);
            Eq(91, r.Length, "report ID + 90 bytes");
            Eq((byte)0x00, r[0], "report ID"); Eq((byte)0x00, r[1], "status new");
            Eq((byte)0x1F, r[2], "transaction"); Eq((byte)0x02, r[6], "size");
            Eq((byte)0x07, r[7], "class"); Eq((byte)0x80, r[8], "command");
            Eq((byte)(0x02 ^ 0x07 ^ 0x80), r[89], "checksum: XOR of the report's bytes 2..87");
        }

        static void T_Razer_ReplyOfAnotherAppIgnored()
        {
            Eq(2, Razer.Status(RzReply(2, 0x1F, 0x07, 0x80, 0, 200), 0x1F, 0x07, 0x80), "our reply");
            Eq(-1, Razer.Status(RzReply(2, 0x1F, 0x0F, 0x02), 0x1F, 0x07, 0x80), "Synapse's lighting reply");
            Eq(-1, Razer.Status(RzReply(2, 0x3F, 0x07, 0x80), 0x1F, 0x07, 0x80), "other transaction");
            Eq(-1, Razer.Status(null, 0x1F, 0x07, 0x80), "no reply");
        }

        static void T_Razer_Percent()
        {
            Eq(100, Razer.Percent(255), "full"); Eq(0, Razer.Percent(0), "empty"); Eq(50, Razer.Percent(128), "half");
        }

        static void T_Razer_Names()
        {
            Eq("Viper V4 Pro", Razer.CleanName("Razer Viper V4 Pro"), "plain");
            Eq("Viper V4 Pro", Razer.CleanName("Razer Viper V4 Pro Dongle"), "dongle");
            Eq("DeathAdder V3 Pro", Razer.CleanName("Razer DeathAdder V3 Pro (Wired)"), "wired");
            Eq("Basilisk V3 Pro", Razer.CleanName("Razer Basilisk V3 Pro Wireless Receiver"), "receiver");
            Eq("Razer mouse", Razer.CleanName("Razer HyperPolling Wireless Dongle"), "shared dongle has no model");
            Eq("Razer mouse", Razer.CleanName(null), "no name");
            Eq("rz-viper-v4-pro", Razer.Key("Viper V4 Pro"), "key");
            Eq(DeviceKind.Keyboard, Razer.KindOf("BlackWidow V3 Pro"), "keyboard");
            Eq(DeviceKind.Mouse, Razer.KindOf("Viper V4 Pro"), "mouse");
        }

        static void T_RazerReader_FindsTransactionIdAndRemembersIt()
        {
            var fake = new FakeRazer { Txn = 0x3F, Raw = 191, Charging = 1 };
            var added = new List<Device>();
            var rd = new RazerReader(fake.Exchange, added.Add, null, null);
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            Eq(1, added.Count, "device added");
            Eq("rz-viper-v4-pro", added[0].Key, "key"); Eq("Viper V4 Pro", added[0].Model, "model");
            Eq(DevState.Ok, added[0].State, "state"); Eq(75, added[0].Level, "191/255");
            Eq(true, added[0].Charging, "charging");
            Eq((byte)0x1F, fake.Tried[0], "newest transaction ID tried first");
            fake.Tried.Clear();
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            Eq((byte)0x3F, fake.Tried[0], "remembered");
            Eq(1, added.Count, "not added twice");
        }

        static void T_RazerReader_InterfaceThatNeverAnswersAddsNothing()
        {
            var fake = new FakeRazer { Txn = 0x00 };   // answers no transaction ID (e.g. a headset interface)
            var added = new List<Device>();
            new RazerReader(fake.Exchange, added.Add, null, null).Poll(RzFound("Razer BlackShark V3 Pro"));
            Eq(0, added.Count, "a device without a battery reading is never shown");
        }

        static void T_RazerReader_OffThenUnplugged()
        {
            var fake = new FakeRazer();
            var added = new List<Device>();
            var rd = new RazerReader(fake.Exchange, added.Add, null, null);
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            fake.Status = 0x04;   // the dongle answers "no response": mouse off or out of range
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            Eq(DevState.Off, added[0].State, "mouse off");
            rd.Poll(RzFound());
            Eq(DevState.NoReceiver, added[0].State, "dongle unplugged");
        }

        static void T_RazerReader_TwoCollectionsOneDevice()
        {
            var fake = new FakeRazer();
            var added = new List<Device>();
            new RazerReader(fake.Exchange, added.Add, null, null).Poll(RzFound("Razer Viper V4 Pro", "Razer Viper V4 Pro"));
            Eq(1, added.Count, "one row per mouse");
        }

        // review: each collection of the same mouse behaves differently (dongle says "no response", cable answers)
        static void T_RazerReader_BestCollectionWins()
        {
            var dongle = new FakeRazer { Status = 0x04 };
            var cable = new FakeRazer { Raw = 128, Charging = 1 };
            var added = new List<Device>();
            var rd = new RazerReader(delegate (string p, byte[] q) { return (p == "p0" ? dongle : cable).Exchange(p, q); }, added.Add, null, null);
            rd.Poll(RzFound("Razer Viper V4 Pro", "Razer Viper V4 Pro"));
            Eq(1, added.Count, "one row");
            Eq(DevState.Ok, added[0].State, "the collection that answers wins, whatever the order");
            Eq(true, added[0].Charging, "charging by cable");
            rd.Poll(RzFound("Razer Viper V4 Pro", "Razer Viper V4 Pro"));
            Eq(DevState.Ok, added[0].State, "still Ok once the mouse is known and the silent dongle comes first");
        }

        static void T_RazerReader_MissedReplyKeepsState()
        {
            var fake = new FakeRazer();
            bool lose = false;
            var added = new List<Device>();
            var rd = new RazerReader(delegate (string p, byte[] q) { return lose ? null : fake.Exchange(p, q); }, added.Add, null, null);
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            lose = true;   // e.g. Synapse's reply read in place of ours
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            Eq(DevState.Ok, added[0].State, "one missed reply is not 'receiver unplugged'");
        }

        static void T_RazerReader_ProbesAgainWhenTheIdStopsWorking()
        {
            var fake = new FakeRazer { Txn = 0x1F };
            var added = new List<Device>();
            var rd = new RazerReader(fake.Exchange, added.Add, null, null);
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            fake.Txn = 0x3F;   // e.g. after a firmware update the old ID gets "failure"
            rd.Poll(RzFound("Razer Viper V4 Pro"));
            Eq(DevState.Ok, added[0].State, "found the new ID");
        }

        static void T_RazerReader_SilentInterfaceSkippedUntilRetry()
        {
            var fake = new FakeRazer { Txn = 0x00 };
            var rd = new RazerReader(fake.Exchange, null, null, null);
            rd.Poll(RzFound("Razer BlackWidow V4"));
            fake.Tried.Clear();
            rd.Poll(RzFound("Razer BlackWidow V4"));
            Eq(0, fake.Tried.Count, "not asked again every 30 s");
            rd.Retry();
            rd.Poll(RzFound("Razer BlackWidow V4"));
            True(fake.Tried.Count > 0, "asked again after a device change");
        }

        static void T_RazerReader_FullAtHundredWhileCharging()
        {
            var fake = new FakeRazer { Raw = 255, Charging = 1 };
            var added = new List<Device>();
            new RazerReader(fake.Exchange, added.Add, null, null).Poll(RzFound("Razer Viper V4 Pro"));
            Eq(true, added[0].Full, "full"); Eq(100, added[0].Level, "100");
        }

        // ---------------------------------------------------------------- any device (generic reader)
        static HidDev Hd(ushort vid, ushort pid, string product, params HidCol[] cols)
        {
            var d = new HidDev { Vid = vid, Pid = pid, Product = product };
            d.Cols.AddRange(cols);
            return d;
        }
        static HidCol Col(ushort page, ushort usage, params BatCap[] caps)
        {
            var c = new HidCol { Path = "p" + page + "-" + usage, Page = page, Usage = usage };
            c.Battery.AddRange(caps);
            return c;
        }
        static BatCap Bat(int min, int max) { return new BatCap { Page = 0x06, Usage = 0x20, Min = min, Max = max }; }

        class GenFixture
        {
            public readonly List<Device> Added = new List<Device>();
            public int Value = 50;
            public GenericReader Reader;
            public GenFixture(Func<HidDev, bool> claimed)
            {
                Reader = new GenericReader(delegate (HidCol c, BatCap b) { return Value; }, claimed ?? (delegate (HidDev d) { return false; }), Added.Add, null);
            }
        }

        static void T_Generic_PathIds()
        {
            ushort vid, pid; int mi;
            True(HidScan.ParsePath(@"\\?\hid#vid_1038&pid_12ad&mi_03&col02#8&1a2b#{4d1e55b2-f16f-11cf-88cb-001111000030}", out vid, out pid, out mi), "parsed");
            Eq((ushort)0x1038, vid, "vid"); Eq((ushort)0x12AD, pid, "pid"); Eq(3, mi, "interface");
            True(HidScan.ParsePath(@"\\?\hid#vid_046d&pid_c54d#7&1&0#{x}", out vid, out pid, out mi), "no interface");
            Eq(-1, mi, "no mi");
            True(!HidScan.ParsePath(@"\\?\hid#acpi0c50#x", out vid, out pid, out mi), "not usb");
        }

        static void T_Generic_WirelessNames()
        {
            True(Generic.LooksWireless("Arctis Nova 7 Wireless"), "wireless");
            True(Generic.LooksWireless("USB Receiver"), "receiver");
            True(Generic.LooksWireless("ROCCAT Kone XP Air Dongle"), "dongle");
            True(Generic.LooksWireless("Pulsefire Haste 2.4G"), "2.4G");
            True(!Generic.LooksWireless("USB Keyboard"), "wired keyboard");
            True(!Generic.LooksWireless(null), "no name");
        }

        static void T_Generic_Kind()
        {
            Eq(DeviceKind.Headset, Generic.KindOf(Hd(1, 1, "Arctis Nova Pro Wireless", Col(1, 2))), "name says headset");
            Eq(DeviceKind.Keyboard, Generic.KindOf(Hd(1, 1, "K70 Keyboard Wireless", Col(1, 2))), "name says keyboard");
            Eq(DeviceKind.Mouse, Generic.KindOf(Hd(1, 1, "Wireless Receiver", Col(1, 6), Col(1, 2))), "mouse collection");
            Eq(DeviceKind.Headset, Generic.KindOf(Hd(1, 1, "Wireless Receiver", Col(0x0B, 5))), "telephony collection");
            Eq(DeviceKind.Keyboard, Generic.KindOf(Hd(1, 1, "Wireless Receiver", Col(1, 6))), "keyboard only");
        }

        static void T_Generic_Scale()
        {
            Eq(50, Generic.Scale(50, 0, 100), "0..100"); Eq(78, Generic.Scale(200, 0, 255), "0..255");
            Eq(-1, Generic.Scale(5, 0, 0), "no range"); Eq(100, Generic.Scale(300, 0, 255), "clamped");
        }

        static void T_Generic_StandardBatteryIsRead()
        {
            var f = new GenFixture(null) { Value = 191 };
            f.Reader.Poll(new List<HidDev> { Hd(0x1234, 0x5678, "Acme Wireless Mouse", Col(1, 2), Col(0xFF00, 1, Bat(0, 255))) }, null);
            Eq(1, f.Added.Count, "added"); Eq(DevState.Ok, f.Added[0].State, "ok"); Eq(75, f.Added[0].Level, "level");
            Eq(false, f.Added[0].Unsupported, "supported"); Eq(DeviceKind.Mouse, f.Added[0].Kind, "kind");
            Eq("Acme Wireless Mouse", f.Added[0].Name, "name");
        }

        static void T_Generic_UnknownDongleShownAsUnsupported()
        {
            var f = new GenFixture(null);
            f.Reader.Poll(new List<HidDev> { Hd(0x1234, 0x5678, "Acme 2.4G Receiver", Col(1, 2)) }, null);
            Eq(1, f.Added.Count, "added"); Eq(true, f.Added[0].Unsupported, "unsupported"); Eq(DevState.Ok, f.Added[0].State, "present");
        }

        static void T_Generic_IgnoresWiredClaimedAndUps()
        {
            var f = new GenFixture(delegate (HidDev d) { return d.Vid == 0x046D; });
            f.Reader.Poll(new List<HidDev> {
                Hd(0x1111, 1, "USB Keyboard", Col(1, 6)),                                  // wired, no battery
                Hd(0x046D, 0xC54D, "USB Receiver", Col(1, 2)),                             // a brand reader has it
                Hd(0x0764, 0x0501, "UPS Wireless", Col(0x84, 4, new BatCap { Page = 0x85, Usage = 0x66, Min = 0, Max = 100 })) // a UPS
            }, null);
            Eq(0, f.Added.Count, "nothing shown");
        }

        static void T_Generic_UnpluggedAndFailedRead()
        {
            var f = new GenFixture(null);
            var dev = Hd(0x1234, 0x5678, "Acme Wireless Mouse", Col(1, 2, Bat(0, 100)));
            f.Reader.Poll(new List<HidDev> { dev }, null);
            f.Value = -1;   // the dongle is there, the mouse does not answer
            f.Reader.Poll(new List<HidDev> { dev }, null);
            Eq(DevState.Off, f.Added[0].State, "off");
            f.Reader.Poll(new List<HidDev>(), null);
            Eq(DevState.NoReceiver, f.Added[0].State, "unplugged");
        }

        static void T_Generic_Bluetooth()
        {
            var f = new GenFixture(null);
            f.Reader.Poll(null, new List<BtInfo> {
                new BtInfo { Name = "MX Master 3S", Level = 80, Connected = true },
                new BtInfo { Name = "WH-1000XM5", Level = 40, Connected = true },
                new BtInfo { Name = "Galaxy S24", Level = 90, Connected = true }   // a phone: not gear
            });
            Eq(2, f.Added.Count, "mouse and headphones");
            Eq(DeviceKind.Mouse, f.Added[0].Kind, "mouse"); Eq(80, f.Added[0].Level, "level");
            Eq(DeviceKind.Headset, f.Added[1].Kind, "headphones");
            f.Reader.Poll(null, new List<BtInfo> { new BtInfo { Name = "MX Master 3S", Level = 80, Connected = false } });
            Eq(DevState.Off, f.Added[0].State, "disconnected");
        }

        static void T_Generic_UnsupportedNeverAtRiskAndShowsNoLevel()
        {
            int keep = Risk.Threshold; Risk.Threshold = 15;
            try
            {
                var d = Dev("u", 0, DevState.Ok, false); d.Unsupported = true;
                True(!Risk.IsAtRisk(d), "never at risk");
                var row = Rows.Build(new[] { d }, delegate (Device x) { return "x"; })[0];
                Eq(-1, row.Level, "no level"); Eq(Strings.Unsupported, row.Detail, "detail"); Eq(Accent.Normal, row.Accent, "accent");
            }
            finally { Risk.Threshold = keep; }
        }

        static void T_Generic_ReportUrl()
        {
            var d = new HidDev { Vid = 0x1038, Pid = 0x12AD, Product = "Arctis 7 Wireless" };
            d.Cols.Add(new HidCol { Page = 0xFFC0, Usage = 1, Mi = 3, FeatLen = 64 });
            string body = Generic.ReportText(d);
            True(body.Contains("1038") && body.Contains("12AD") && body.Contains("Arctis 7 Wireless") && body.Contains("FFC0"), "ids in the report");
            True(!body.Contains("\\\\?\\"), "no device paths (they carry serial numbers)");
        }

        // ---------------------------------------------------------------- SteelSeries, HyperX, Corsair, Logitech headsets (beta)
        // replies in the "report ID stripped when it is 0" form the reader hands to the protocols
        static byte[] Rep(int len, params int[] at)   // at: index, value, index, value…
        {
            var r = new byte[len];
            for (int i = 0; i + 1 < at.Length; i += 2) r[at[i]] = (byte)at[i + 1];
            return r;
        }

        static Reading Run(ushort vid, ushort pid, Func<byte[], byte[]> device)
        {
            var proto = Brands.For(vid, pid);
            True(proto != null, string.Format("{0:X4}:{1:X4} known", vid, pid));
            var r = new Reading();
            foreach (var q in proto.QueriesFor(pid))
            {
                var rep = device(q.Req);
                if (rep != null && q.Match(rep)) q.Apply(rep, r);
            }
            return r;
        }

        static void T_Brands_NovaProWireless()
        {
            var r = Run(0x1038, 0x12E0, delegate (byte[] q) { return Rep(64, 0, 0x06, 1, 0xB0, 6, 6, 15, 2); });
            Eq(75, r.Level, "6 of 8 steps"); Eq(true, r.Charging, "charging"); Eq(false, r.Off, "on");
            r = Run(0x1038, 0x12E0, delegate (byte[] q) { return Rep(64, 0, 0x06, 1, 0xB0, 6, 6, 15, 1); });
            Eq(true, r.Off, "headset off");
        }

        static void T_Brands_Nova7()
        {
            var r = Run(0x1038, 0x2202, delegate (byte[] q) { return Rep(8, 0, 0xB0, 2, 3, 3, 3); });   // discrete model
            Eq(75, r.Level, "3 of 4 steps"); Eq(false, r.Charging, "not charging");
            r = Run(0x1038, 0x2258, delegate (byte[] q) { return Rep(8, 0, 0xB0, 2, 64, 3, 1); });
            Eq(64, r.Level, "percent model"); Eq(true, r.Charging, "charging");
            r = Run(0x1038, 0x2258, delegate (byte[] q) { return Rep(8, 0, 0xB0, 2, 64, 3, 0); });
            Eq(true, r.Off, "off");
        }

        static void T_Brands_AeroxWireless()
        {
            var r = Run(0x1038, 0x1838, delegate (byte[] q) { Eq((byte)0xD2, q[1], "wireless command"); return Rep(3, 1, 0x80 | 17); });
            Eq(80, r.Level, "(17-1)*5"); Eq(true, r.Charging, "charging bit");
            r = Run(0x1038, 0x183A, delegate (byte[] q) { Eq((byte)0x92, q[1], "cable command"); return Rep(3, 1, 11); });
            Eq(50, r.Level, "by cable");
        }

        static void T_Brands_CorsairVoid()
        {
            var r = Run(0x1B1C, 0x0A14, delegate (byte[] q) { return Rep(16, 0, 0x64, 2, 0x80 | 55, 4, 5); });
            Eq(55, r.Level, "mic bit dropped"); Eq(true, r.Charging, "charging");
            r = Run(0x1B1C, 0x0A14, delegate (byte[] q) { return Rep(16, 0, 0x64, 2, 55, 4, 0); });
            Eq(true, r.Off, "off");
            True(!Brands.For(0x1B1C, 0x0A14).QueriesFor(0x0A14)[0].Match(Rep(16, 0, 0x65)), "other replies ignored");
        }

        static void T_Brands_HyperXCloudAlphaChargingHasNoLevel()
        {
            var r = Run(0x03F0, 0x098D, delegate (byte[] q) { return q[2] == 0x0B ? null : q[2] == 0x0C ? Rep(31, 0, 0x21, 1, 0xBB, 2, 0x0C, 3, 1) : Rep(31, 0, 0x21, 1, 0xBB, 2, 0x03, 3, 2); });
            Eq(-1, r.Level, "no level"); Eq(true, r.Charging, "charging"); Eq(false, r.Off, "on");
        }

        static void T_Brands_CloudFlightVoltage()
        {
            Eq(100, Brands.CloudFlightPercent(4000), "full"); Eq(4, Brands.CloudFlightPercent(3600), "low");
            int mid = Brands.CloudFlightPercent(3800);
            True(mid > 10 && mid < 90, "middle: " + mid);
        }

        static void T_Brands_ProX2Lightspeed()
        {
            var r = Run(0x046D, 0x0AF7, delegate (byte[] q) { return Rep(64, 0, 0x51, 1, 0x0B, 8, 0x04, 10, 62, 12, 2); });
            Eq(62, r.Level, "level"); Eq(true, r.Charging, "charging");
        }

        static void T_BrandReader_OffUnpluggedAndClaimed()
        {
            byte[] reply = Rep(64, 0, 0x06, 1, 0xB0, 6, 4, 15, 8);
            var added = new List<Device>();
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { return reply; }, added.Add, null);
            var dev = Hd(0x1038, 0x12E0, "SteelSeries Arctis Nova Pro Wireless", new HidCol { Path = "x", Mi = 4, Page = 0xFFC0, Usage = 1, OutLen = 64, InLen = 64 });
            rd.Poll(new List<HidDev> { dev });
            Eq(1, added.Count, "added"); Eq("Arctis Nova Pro Wireless", added[0].Name, "brand dropped from the name");
            Eq(50, added[0].Level, "level"); Eq(DeviceKind.Headset, added[0].Kind, "headset");
            reply = null;   // no answer: headset off or out of range
            rd.Poll(new List<HidDev> { dev });
            Eq(DevState.Off, added[0].State, "off");
            rd.Poll(new List<HidDev>());
            Eq(DevState.NoReceiver, added[0].State, "unplugged");
            True(Monitor.IsClaimed(dev), "the generic reader leaves it alone");
        }

        static void T_HidIo_StripsReportIdZero()
        {
            Eq(2, HidIo.Normalize(new byte[] { 0, 0xB0, 5 }).Length, "id 0 stripped");
            Eq(3, HidIo.Normalize(new byte[] { 0x64, 0xB0, 5 }).Length, "numbered kept");
        }

        // ---------------------------------------------------------------- review fixes (any device)
        static void T_BrandReader_CableAnswersWhenDongleDoesNot()
        {
            var added = new List<Device>();
            var cableReply = Rep(3, 1, 0x80 | 11);
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { return c.Path == "cable" ? cableReply : null; }, added.Add, null);
            var dongle = Hd(0x1038, 0x1838, "Aerox 3 Wireless", new HidCol { Path = "dongle", Mi = 3, OutLen = 64, InLen = 64 });
            var cable = Hd(0x1038, 0x183A, "Aerox 3 Wireless", new HidCol { Path = "cable", Mi = 3, OutLen = 64, InLen = 64 });
            rd.Poll(new List<HidDev> { dongle, cable });
            Eq(1, added.Count, "one row"); Eq(DevState.Ok, added[0].State, "read by cable"); Eq(true, added[0].Charging, "charging");
            rd.Poll(new List<HidDev> { dongle, cable });
            Eq(DevState.Ok, added[0].State, "still read once known");
        }

        static void T_BrandReader_StopsAfterFirstSilence()
        {
            int asked = 0;
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return null; }, null, null);
            rd.Poll(new List<HidDev> { Hd(0x03F0, 0x02CC, "Cloud III S Wireless", new HidCol { Path = "x", Mi = 3, OutLen = 64, InLen = 64 }) });
            Eq(1, asked, "an off headset costs one timeout, not three");
        }

        static void T_Brands_ImplausibleRepliesIgnored()
        {
            var nova = Brands.For(0x1038, 0x2202).QueriesFor(0x2202)[0];
            True(!nova.Match(Rep(8, 2, 9, 3, 7)), "9 steps of 4 and status 7: another app's report");
            var aerox = Brands.For(0x1038, 0x1838).QueriesFor(0x1838)[0];
            True(!aerox.Match(Rep(3, 1, 0x7F)), "level code out of range");
            var flight = Brands.For(0x0951, 0x16C4).QueriesFor(0x16C4)[0];
            True(!flight.Match(Rep(20, 3, 0x00, 4, 0x10)), "16 mV is not a battery");
        }

        static void T_Generic_ZeroDigitizerGamepadAndWords()
        {
            var f = new GenFixture(null) { Value = 0 };
            f.Reader.Poll(new List<HidDev> {
                Hd(1, 1, "Acme Wireless Mouse", Col(1, 2, Bat(0, 100))),                  // reads 0: not a real 0 %
                Hd(2, 2, "Wacom Tablet", Col(0x0D, 2, Bat(0, 100))),                        // pen battery on a tablet
                Hd(3, 3, "Wireless Controller", Col(1, 5)),                                 // a gamepad on a cable
                Hd(4, 4, "Thunderbolt Dock", Col(0xFF00, 1)),
                Hd(5, 5, "JBL Quantum 400", Col(0x0C, 1)) }, null);
            Eq(1, f.Added.Count, "only the mouse");
            Eq(true, f.Added[0].Unsupported, "a 0 reading from a wireless mouse: not supported, never 0 %");
        }

        static void T_Generic_DeclaredButSilentIsUnsupported()
        {
            var f = new GenFixture(null) { Value = -1 };
            f.Reader.Poll(new List<HidDev> { Hd(1, 1, "Acme 2.4G Receiver", Col(1, 2, Bat(0, 100))) }, null);
            Eq(1, f.Added.Count, "shown"); Eq(true, f.Added[0].Unsupported, "as not supported");
        }

        static void T_Generic_RemainingCapacityOnlyAsPercent()
        {
            var f = new GenFixture(null) { Value = 50 };
            f.Reader.Poll(new List<HidDev> { Hd(1, 1, "Acme Wireless Mouse", Col(1, 2, new BatCap { Page = 0x85, Usage = 0x66, Min = 0, Max = 3000 })) }, null);
            Eq(true, f.Added[0].Unsupported, "an absolute capacity is not a percentage");
        }

        static void T_Generic_BluetoothPrefersConnectedNode()
        {
            var f = new GenFixture(null);
            f.Reader.Poll(null, new List<BtInfo> { new BtInfo { Name = "WH-1000XM5", Level = 40, Connected = false }, new BtInfo { Name = "WH-1000XM5", Level = 60, Connected = true } });
            Eq(1, f.Added.Count, "one row"); Eq(DevState.Ok, f.Added[0].State, "connected"); Eq(60, f.Added[0].Level, "its level");
        }

        static void T_Monitor_LogitechClaimOnlyWhatItReads()
        {
            True(Monitor.IsClaimed(Hd(0x046D, 0xC54D, "USB Receiver", Col(0xFF00, 2))), "the receiver it reads");
            True(!Monitor.IsClaimed(Hd(0x046D, 0xC52B, "USB Receiver", Col(0xFF00, 2))), "a Unifying receiver is not read yet");
        }
    
        // ---------------------------------------------------------------- Poller: one thread of its own
        // The 30 s poll ran on the thread pool, which retires its idle thread between polls and starts a new one;
        // each dead thread kept 1 thread + 4 event handles until a GC, so handles grew for hours.
        static List<int> Collect(Action<Poller, List<int>> run)
        {
            var ids = new List<int>();
            Poller p = null;
            p = new Poller(delegate { lock (ids) ids.Add(System.Threading.Thread.CurrentThread.ManagedThreadId); }, 40,
                           delegate { }, 1000);
            run(p, ids);
            p.Stop();
            lock (ids) return new List<int>(ids);
        }

        static void T_Poller_TicksRunOnOneDedicatedThread()
        {
            var ids = Collect(delegate (Poller p, List<int> l) { p.Start(0); System.Threading.Thread.Sleep(400); });
            True(ids.Count >= 4, "ticks every 40 ms, got " + ids.Count);
            True(ids.TrueForAll(i => i == ids[0]), "every tick on the same thread");
            True(ids[0] != System.Threading.Thread.CurrentThread.ManagedThreadId, "not on the caller's thread");
        }

        static void T_Poller_LateRunsOnceAfterItsDelay()
        {
            int late = 0;
            var p = new Poller(delegate { }, 60000, delegate { System.Threading.Interlocked.Increment(ref late); }, 80);
            p.Start(60000);
            p.ArmLate(); p.ArmLate();
            System.Threading.Thread.Sleep(30);
            Eq(0, late, "not before its delay");
            System.Threading.Thread.Sleep(250);
            p.Stop();
            Eq(1, late, "armed twice, runs once");
        }

        static void T_Poller_PostRunsSoonOnThePollerThread()
        {
            int tickThread = 0, postThread = 0;
            var done = new System.Threading.ManualResetEvent(false);
            var p = new Poller(delegate { tickThread = System.Threading.Thread.CurrentThread.ManagedThreadId; }, 60000, delegate { }, 1000);
            p.Start(0);
            System.Threading.Thread.Sleep(50);
            p.Post(delegate { postThread = System.Threading.Thread.CurrentThread.ManagedThreadId; done.Set(); });
            True(done.WaitOne(500), "a posted job runs without waiting for the next tick");
            p.Stop();
            Eq(tickThread, postThread, "on the poller's own thread");
        }

        static void T_Poller_AJobThatThrowsDoesNotStopIt()
        {
            int ticks = 0;
            var p = new Poller(delegate { if (System.Threading.Interlocked.Increment(ref ticks) == 1) throw new Exception("boom"); }, 40, delegate { }, 1000);
            p.Start(0);
            System.Threading.Thread.Sleep(300);
            p.Stop();
            True(ticks >= 3, "keeps ticking after an exception, got " + ticks);
        }
    }
}
