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
                    using (var n = Logo.Render(px, LogoState.Normal))
                    using (var r = Logo.Render(px, LogoState.Risk))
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
            Eq("~51 h", History.Fmt(51), "more than a day, still hours");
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

        // ---------------------------------------------------------------- AirPods and Beats
        static byte[] Advert(params byte[] start) { var b = new byte[27]; Array.Copy(start, b, start.Length); return b; }
        static string Said(byte[] b)
        {
            var a = AppleAdvert.Parse(b, -50); if (a == null) return "none";
            int l; bool c; bool ok = a.Shown(out l, out c);
            return string.Format("{0:X4} {1}{2} {3}{4} {5}{6} = {7}{8}", a.Model, a.Left, a.LeftCharging ? "c" : "", a.Right, a.RightCharging ? "c" : "", a.Case, a.CaseCharging ? "c" : "", ok ? l.ToString() : "?", c ? "c" : "");
        }

        static void T_Apple_Broadcast()
        {
            Eq("200A 70c -1 -1 = 70c", Said(Advert(0x07, 0x19, 0x01, 0x0A, 0x20, 0x00, 0x07, 0x90)), "AirPods Max, captured from a real one");
            Eq("200E 80 60 40c = 60", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0x68, 0x44)), "left bud talking");
            Eq("200E 60 80 40c = 60", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x00, 0x68, 0x44)), "right bud talking: the sides swap");
            Eq("200E 80 50c 40 = 80", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0x58, 0x24)), "one in the case: the one in use counts");
            Eq("200E 80c 50c 40 = 50c", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0x58, 0x34)), "both charging");
            Eq("200E 100 -1 -1 = 100", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0xFA, 0x0F)), "one bud, no case");
            Eq("200E -1 -1 40 = ?", Said(Advert(0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0xFF, 0x04)), "only the case");
            Eq("none", Said(Advert(0x07, 0x19, 0x00, 0x0E, 0x20, 0x20, 0x68, 0x44)), "pairing mode");
            Eq("none", Said(new byte[] { 0x07, 0x19, 0x01, 0x0E, 0x20, 0x20, 0x68, 0x44 }), "cut short");
            Eq("none", Said(new byte[] { 0x10, 0x05, 1, 2, 3, 4, 5 }), "an iPhone"); Eq("none", Said(new byte[] { 0x07 }), "one byte"); Eq("none", Said(null), "nothing");
            var after = new byte[31]; after[0] = 0x10; after[1] = 2; Array.Copy(Advert(0x07, 0x19, 0x01, 0x0A, 0x20, 0x00, 0x07, 0x00), 0, after, 4, 27);
            Eq("200A 70 -1 -1 = 70", Said(after), "behind another item");
        }

        static void T_Apple_NodeIds()
        {
            string a; ushort m;
            True(HidScan.AppleId("BTHENUM\\{0000110B-0000-1000-8000-00805F9B34FB}_VID&0001004C_PID&200E\\8&36BD5C8D&0&AABBCCDDEEFF_C00000000", out a, out m), "service"); Eq("AABBCCDDEEFF", a, "address"); Eq((ushort)0x200E, m, "model");
            True(HidScan.AppleId("BTHENUM\\Dev_AABBCCDDEEFF\\8&36BD5C8D&0&BluetoothDevice_AABBCCDDEEFF", out a, out m), "device"); Eq("AABBCCDDEEFF", a, "same address"); Eq((ushort)0, m, "no model");
            True(!HidScan.AppleId("BTHENUM\\{0000110B-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0CD3\\8&1&0&AABBCCDDEEFF_C00000000", out a, out m), "another brand");
            True(!HidScan.AppleId("BTHENUM\\X_VID&0001004C_PID&20", out a, out m), "cut short");
        }

        class FakeListener : IAppleListener
        {
            public int Starts, Stops; public bool Fails; public Action<AppleAdvert> To;
            public bool Start(Action<AppleAdvert> heard) { Starts++; To = heard; return !Fails; }
            public void Stop() { Stops++; To = null; }
        }

        static void T_Apple_ListensOnlyWhenNeeded()
        {
            Fresh();
            var node = new AppleNode { Name = "AirPods Pro", Model = 0x200E, Connected = true }; var ear = new FakeListener(); var added = new List<Device>(); var t = new DateTime(2026, 12, 26);
            var r = new AppleReader(() => new List<AppleNode> { node }, ear, added.Add, null) { Now = () => t };
            Eq(false, r.Poll(true), "off by default"); Eq(0, ear.Starts, "never listens");
            Prefs.AirPods = true; node.WindowsKnows = true; Eq(false, r.Poll(false), "Windows already knows the battery");
            node.WindowsKnows = false; node.Connected = false; Eq(false, r.Poll(false), "not connected");
            node.Connected = true; Eq(true, r.Poll(false), "connected: listens");
            ear.To(new AppleAdvert { Model = 0x200E, Left = 30, Right = 30, Rssi = -80 }); ear.To(new AppleAdvert { Model = 0x200E, Left = 90, Right = 80, Rssi = -45 }); ear.To(new AppleAdvert { Model = 0x2014, Left = 10, Right = 10, Rssi = -30 });
            r.Finish(); Eq(1, added.Count, "shown"); Eq(80, added[0].Level, "the strongest of the same model"); Eq(1, ear.Stops, "and stops"); Eq(DeviceKind.Headset, added[0].Kind, "kind");
            t = t.AddSeconds(30); Eq(false, r.Poll(false), "not again within the minute"); Eq(true, r.Poll(true), "but when the popup opens"); r.Finish();
            Eq(DevState.Ok, added[0].State, "silent once: keeps the last one");
            t = t.AddSeconds(280); r.Poll(false); Eq(DevState.Off, added[0].State, "silent for five minutes"); r.Finish();
            r.Poll(false); ear.To(new AppleAdvert { Model = 0x200E, Left = 100, Right = 100, LeftCharging = true, RightCharging = true, Rssi = -45 }); r.Finish(); Eq(true, added[0].Full, "full");
            r.Poll(true); t = t.AddSeconds(60); r.Poll(false); Prefs.AirPods = false; int stops = ear.Stops; r.Poll(false); Eq(stops + 1, ear.Stops, "switched off while listening"); Eq(DevState.NoReceiver, added[0].State, "and gone");
            Prefs.AirPods = true; ear.Fails = true; Eq(false, r.Poll(false), "no Bluetooth"); r.Finish(); Fresh();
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
            rd.Refresh();   // the popup opened: ask now, not in 5 minutes
            rd.Poll(new List<HidDev> { dev });
            Eq(DevState.Off, added[0].State, "off");
            rd.Poll(new List<HidDev>());
            Eq(DevState.NoReceiver, added[0].State, "unplugged");
            True(Monitor.IsClaimed(dev), "the generic reader leaves it alone");
        }

        // ---------------------------------------------------------------- Razer BlackShark and ZOWIE (documented bytes)
        // runs a protocol's whole exchange against a fake device; sent collects every request
        static Reading Talk(ushort vid, ushort pid, List<byte[]> sent, Func<byte[], byte[]> device)
        {
            return Brands.For(vid, pid).Talk(delegate (byte[] q, Func<byte[], bool> m, int ms)
            {
                sent.Add(q);
                var rep = device(q);
                return m != null && rep != null && m(rep) ? rep : null;
            });
        }

        static byte[] V3(int cmd, int value, int kind) { return Rep(64, 0, 2, 1, 2, 2, 0x60, 9, 0x80, 10, cmd, 11, kind, 12, 1, 13, value); }

        static void T_BlackSharkV3Pro()
        {
            var asked = new List<byte[]>();
            var r = Run(0x1532, 0x0577, delegate (byte[] q) { asked.Add(q); return V3(q[10], q[10] == 0x21 ? 83 : 1, 1); });
            Eq(83, r.Level, "level"); Eq(true, r.Charging, "charging"); Eq(false, r.Off, "on");
            Eq(64, asked[0].Length, "64-byte request");
            Eq((byte)0xC7, asked[0][62], "battery checksum as captured"); Eq((byte)0xCC, asked[1][62], "charging checksum as captured");
            r = Run(0x1532, 0x0577, delegate (byte[] q) { return V3(q[10], 0xFF, 1); });
            Eq(true, r.Off, "FF: headset off");
            var m = Brands.For(0x1532, 0x0577).QueriesFor(0x0577)[0];
            True(!m.Match(V3(0x2A, 1, 1)), "the answer to another question"); True(!m.Match(V3(0x21, 50, 2)), "a notification is not the answer");
        }

        static void T_BlackSharkV2Pro()
        {
            var sent = new List<byte[]>();
            Func<byte[], byte[]> dev = delegate (byte[] q)
            {
                if (q[10] == 0x21) return Rep(64, 0, 2, 1, 0x0E, 2, 0x50, 3, 0x49, 12, 0x21, 13, 1, 14, 1, 15, 75);
                if (q[10] == 0x2A) return Rep(64, 0, 2, 1, 0x0E, 2, 0x50, 3, 0x49, 12, 0x2A, 13, 1, 14, 1, 15, 0);
                return null;
            };
            var r = Talk(0x1532, 0x0555, sent, dev);
            Eq(75, r.Level, "the documented 4B"); Eq(false, r.Charging, "on battery");
            var last = sent[sent.Count - 1];
            True(last[10] == 0xE1 && last[11] == 0, "remote mode always switched off again");
            sent.Clear();
            True(Talk(0x1532, 0x0555, sent, delegate { return null; }) == null, "silent: off");
            last = sent[sent.Count - 1];
            True(last[10] == 0xE1 && last[11] == 0, "also after silence");
        }

        static byte[] Zow(byte[] q, int cv, int before, int after, ref int versions)
        {
            if (q[2] == 0x25) { int v = versions++ == 0 ? before : after; return Rep(16, 0, 9, 1, v >> 8, 2, v & 255, 3, 0xC8); }
            return Rep(16, 0, 9, 1, cv >> 8, 2, cv & 255, 4, 0xC8);
        }

        static void T_Zowie_VoltageAndMouseAway()
        {
            var sent = new List<byte[]>();
            int n = 0;
            Eq(100, Talk(0x04A5, 0x800A, sent, q => Zow(q, 0x01AF, 0x0106, 0x0106, ref n)).Level, "4.31 V as documented");
            n = 0; Eq(50, Talk(0x04A5, 0x800A, sent, q => Zow(q, 389, 0x0106, 0x0106, ref n)).Level, "3.89 V");
            n = 0; Eq(true, Talk(0x04A5, 0x800A, sent, q => Zow(q, 389, 0, 0, ref n)).Off, "version 0000: mouse away");
            n = 0; Eq(true, Talk(0x04A5, 0x800A, sent, q => Zow(q, 389, 0x0106, 0, ref n)).Off, "went away half way: the voltage is stale");
            n = 0; True(Talk(0x04A5, 0x800A, sent, q => Zow(q, 1, 0x0106, 0x0106, ref n)) == null, "10 mV is not a battery");
            n = 0; True(Talk(0x04A5, 0x800A, sent, q => n > 0 && q[2] == 0x25 ? null : Zow(q, 389, 0x0106, 0x0106, ref n)) == null, "no second version: nothing is trusted");
            foreach (var q in sent) True(q[0] == 8 && q[1] == 0xB4 && (q[2] == 0x15 || q[2] == 0x25), "only the two read commands");
        }

        // any other ZOWIE command can reboot the receiver and drop its pairing
        static void T_Zowie_OnlyReadCommandsCanBeWritten()
        {
            var p = Brands.For(0x04A5, 0x800A);
            for (int c = 0; c < 256; c++) Eq(c == 0x15 || c == 0x25, p.Allowed(new byte[] { 8, 0xB4, (byte)c, 0 }), "command " + c.ToString("X2"));
            True(!p.Allowed(new byte[] { 8, 0xB5, 0x15, 0 }) && !p.Allowed(new byte[] { 8, 0xB4, 0x15, 1 }), "nothing else in the frame either");
        }

        static HidDev ZowieDongle()
        {
            return Hd(0x04A5, 0x800A, "BenQ ZOWIE Receiver", new HidCol { Path = "a&col01#1", Mi = 1, Page = 0xFF03, OutLen = 16 }, new HidCol { Path = "a&col02#2", Mi = 1, Page = 0xFF04, InLen = 16 });
        }

        static void T_BrandReader_TwoCollectionsAndCableCharging()
        {
            var added = new List<Device>();
            Reading next = new Reading { Level = 60 };
            string pair = null;
            var rd = new BrandReader(null, added.Add, null) { Session = delegate (Proto p, HidCol o, HidCol i) { pair = o.Path + "|" + i.Path; return next; } };
            rd.Poll(new List<HidDev> { ZowieDongle() });
            Eq("a&col01#1|a&col02#2", pair, "command and reply collections"); Eq(60, added[0].Level, "read"); Eq(DeviceKind.Mouse, added[0].Kind, "a mouse");
            next = new Reading { Off = true };
            rd.Poll(new List<HidDev> { ZowieDongle(), Hd(0x04A5, 0x800D, "ZOWIE EC2-DW") });
            Eq(DevState.Ok, added[0].State, "on its cable it stays listed"); Eq(true, added[0].Charging, "charging"); Eq(60, added[0].Level, "last level");
            rd.Poll(new List<HidDev> { ZowieDongle() });
            Eq(DevState.Off, added[0].State, "off without the cable");
        }

        // ---------------------------------------------------------------- how often a headset is asked
        static void T_BrandReader_HeadsetsAskedEveryFiveMinutes()
        {
            int asked = 0; bool silent = false;
            var t = new DateTime(2026, 1, 1);
            var added = new List<Device>();
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return silent ? null : Rep(64, 0, 0x06, 1, 0xB0, 6, 4, 15, 8); }, added.Add, null) { Now = () => t };
            var list = new List<HidDev> { Hd(0x1038, 0x12E0, "Arctis Nova Pro Wireless", new HidCol { Path = "x", Mi = 4, OutLen = 64, InLen = 64 }) };
            rd.Poll(list);
            t = t.AddSeconds(30); rd.Poll(list);
            Eq(1, asked, "not again after 30 s"); Eq(DevState.Ok, added[0].State, "still shown");
            rd.Refresh(); rd.Poll(list);
            Eq(2, asked, "opening the popup asks at once");
            t = t.AddMinutes(5); silent = true; rd.Poll(list);
            Eq(3, asked, "again after 5 minutes"); Eq(DevState.Off, added[0].State, "off");
            t = t.AddSeconds(30); silent = false; rd.Poll(list);
            Eq(DevState.Ok, added[0].State, "an off headset is looked for every 30 s");
        }

        static void T_BrandReader_HiddenIsNotAsked()
        {
            Fresh();
            int asked = 0;
            var added = new List<Device>();
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return Rep(3, 1, 11); }, added.Add, null);
            var list = new List<HidDev> { Hd(0x1038, 0x1838, "Aerox 3 Wireless", new HidCol { Path = "x", Mi = 3, OutLen = 64, InLen = 64 }) };
            Prefs.Device("st-aerox-3-wireless").Hidden = true;
            rd.Poll(list); rd.Poll(list); rd.Refresh(); rd.Poll(list);
            Eq(1, asked, "asked once, so Settings can list it, then left alone"); Eq(1, added.Count, "listed");
            Prefs.Device("st-aerox-3-wireless").Hidden = false;
            rd.Poll(list);
            Eq(2, asked, "shown again: asked again");
            Fresh();
        }

        static void T_BrandReader_WaitsAfterPlugIn()
        {
            int asked = 0;
            var t = new DateTime(2026, 1, 1);
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return V3(q[10], 50, 1); }, null, null) { Now = () => t };
            var list = new List<HidDev> { Hd(0x1532, 0x0577, "Razer BlackShark V3 Pro", new HidCol { Path = "x", Mi = 5, Page = 0xFF14, Usage = 1, OutLen = 64, InLen = 64 }) };
            rd.Poll(new List<HidDev>());          // the app is running, nothing plugged in
            rd.Refresh(); rd.Poll(list);
            Eq(0, asked, "just plugged in: this dongle goes silent if asked now");
            t = t.AddSeconds(30); rd.Poll(list);
            Eq(2, asked, "asked once it has settled");
        }

        // ---------------------------------------------------------------- repeat warnings
        static void T_Reminder_AgainAtTenAndFive()
        {
            Risk.Threshold = 20; Reminder.Enabled = true; Reminder.ResetForTest();
            var d = Low(19); var n = new List<int>();
            foreach (int l in new[] { 19, 15, 11, 10, 11, 10, 8, 5, 3 }) { d.Level = l; if (Reminder.Due(new[] { d }, false).Count > 0) n.Add(l); }
            Eq("19,10,5", string.Join(",", n), "at the alert, at 10 and at 5");
            Reminder.ResetForTest(); d.Level = 4;
            Eq(1, Reminder.Due(new[] { d }, false).Count, "first seen at 4%: one reminder");
            Eq(0, Reminder.Due(new[] { d }, false).Count, "not three");
        }

        // ---------------------------------------------------------------- shared mouse and headset families (documented bytes)
        static byte[] Hex(string h)
        {
            var p = h.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var r = new byte[Math.Max(p.Length, 65)];
            for (int i = 0; i < p.Length; i++) r[i] = Convert.ToByte(p[i], 16);
            return r;
        }
        static string Head(byte[] q, int n) { Array.Resize(ref q, Math.Max(n, q.Length)); return BitConverter.ToString(q, 0, n).Replace('-', ' '); }

        static void T_Family_Compx()
        {
            var sent = new List<byte[]>();
            Func<byte[], byte[]> dev = q => q[1] == 3 ? Hex("08 03 00 00 00 01 01 00 00 00 00 00 00 00 00 00 48") : Hex("08 04 00 00 00 02 5F 00 0F F0 00 00 00 00 00 00 E9");
            var r = Talk(0x3710, 0x5406, sent, dev);
            Eq(95, r.Level, "documented reply"); Eq(false, r.Charging, "on battery");
            Eq("08 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 4A", Head(sent[0], 17), "link question");
            Eq("08 04 00 00 00 00 00 00 00 00 00 00 00 00 00 00 49", Head(sent[1], 17), "battery question");
            r = Talk(0x3710, 0x5406, sent, q => q[1] == 3 ? Hex("08 03 00 00 00 01 00 00 00 00 00 00 00 00 00 00 49") : dev(q));
            Eq(true, r.Off, "mouse not linked");
            r = Talk(0x3710, 0x5406, sent, q => q[1] == 3 ? dev(q) : null);
            True(r != null && !r.Off && r.Level == -1, "linked but asleep: keep the last level");
            True(Talk(0x3710, 0x5406, sent, q => Hex("08 04 00 00 00 02 5F 00 0F F0 00 00 00 00 00 00 00")) == null, "wrong checksum ignored");
            sent.Clear(); Talk(0x260D, 0x1154, sent, dev);
            Eq(1, sent.Count, "some receivers take the battery question only");
        }

        static void T_Family_DriverCore()
        {
            var sent = new List<byte[]>();
            Eq(96, Talk(0x36A7, 0xA882, sent, q => Hex("00 A1 00 02 02 00 83 00 60")).Level, "documented 60");
            Eq("00 00 00 02 02 00 83 00", Head(sent[0], 8), "request");
            var r = Talk(0x36A7, 0xA882, sent, q => Hex("00 A1 00 02 02 00 83 01 5F"));
            Eq(95, r.Level, "documented 5F"); Eq(true, r.Charging, "charging");
            Eq(true, Talk(0x37B0, 0x0019, sent, q => Hex("00 A1 00 02 02 00 83 00 00")).Off, "0 from a receiver: no mouse");
            Eq(false, Talk(0x37B0, 0x0017, sent, q => Hex("00 A1 00 02 02 00 83 00 00")).Off, "0 by cable is an empty battery");
            var z = Talk(0x37B0, 0x0019, sent, q => Hex("00 A0 00 02 02 00 83 00 00"));
            True(z != null && !z.Off && z.Level == -1, "asleep: keep the last level");
            Eq(84, Talk(0x37B0, 0x0019, sent, q => Hex("A1 00 02 02 00 83 00 54")).Level, "units that leave the report ID out");
            True(Talk(0x37B0, 0x0019, sent, q => q) == null, "its own request echoed is not a reply");
        }

        static void T_Family_Vaxee()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x3057, 0x2002, sent, q => q[2] == 0x0B ? Hex("0E A5 0B 01 01 0D") : Hex("0E A5 10 01 01 01"));
            Eq(65, r.Level, "documented 0D"); Eq(true, r.Charging, "charging");
            Eq("0E A5 0B 01 01 00", Head(sent[0], 6), "battery question");
            True(Talk(0x3057, 0x2002, sent, q => Hex("0E A5 0B 01 01 15")) == null, "above 20 steps is not a level");
            var p = Brands.For(0x3057, 0x2002);
            True(p.Allowed(Hex("0E A5 0B 01 01")) && p.Allowed(Hex("0E A5 10 01 01")), "the two reads");
            True(!p.Allowed(Hex("0E A5 0B 02 01")), "02 is the write direction: refused");
        }

        static void T_Family_PulsarSonixAndB4()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x3710, 0x5403, sent, q => q[3] == 0x81 ? Hex("00 01 08 81 01 00 00 48") : Hex("00 01 08 83 01 00 00 01"));
            Eq(72, r.Level, "level"); Eq(true, r.Charging, "charging");
            Eq((byte)0x8A, sent[0][63], "battery checksum"); Eq((byte)0x8C, sent[1][63], "charging checksum");
            Eq(true, Talk(0x3710, 0x5403, sent, q => Hex("00 05 08 81 01")).Off, "05: mouse away");
            r = Run(0x3710, 0x5405, q => Rep(64, 0, 0xB4, 1, 88, 5, 0x40, 6, 1));
            Eq(88, r.Level, "PRO dongle"); Eq(true, r.Charging, "charging");
            True(Brands.For(0x3710, 0x5402) == null, "a wrong or overlapping request can wedge the 1K dongle: left alone");
        }

        static void T_Family_LauncherAndNordic()
        {
            var r = Run(0x1915, 0x0728, delegate (byte[] q) { Eq((byte)0xDE, q[64], "checksum"); return Sum41(63, 1); });
            Eq(63, r.Level, "level"); Eq(true, r.Charging, "charging");
            var sent = new List<byte[]>();
            r = Talk(0x1915, 0xAC1C, sent, q => Hex("05 15 00 00 01 00 00 00 00 50 01 00 01"));
            Eq(80, r.Level, "level"); Eq(true, r.Charging, "charging");
            Eq(true, Talk(0x1915, 0xAC1C, sent, q => Hex("05 15 00 00 01 00 00 00 00 50 00 00 00")).Off, "mouse away");
            True(Brands.For(0x1915, 0xAC0B) == null, "the bootloader is never touched");
        }
        static byte[] Sum41(int level, int charging)
        {
            var r = Rep(64, 0, 0x41, 2, 0x8C, 3, 1, 5, charging, 6, level);
            int sum = 0; for (int i = 0; i < 63; i++) sum += r[i];
            r[63] = (byte)(0xA1 - sum);
            return r;
        }

        static void T_Family_RazerFeatureHeadsets()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x1532, 0x0528, sent, q => Hex("FF 0F 05 FE 12 04 1F 08 05 03 05 02 0D E0 1E"));
            Eq(30, r.Level, "documented 3552 mV, 30%"); Eq("FF 0A 00 FD 04 12 F1 02 05", Head(sent[0], 9), "request");
            r = Talk(0x1532, 0x0528, sent, q => Hex("FF 0F 05 FE 12 04 1F 08 05 05 05 09 10 00 50"));
            Eq(true, r.Charging, "charging"); Eq(-1, r.Level, "its level jumps while charging: not shown");
            Eq(true, Talk(0x1532, 0x0528, sent, q => Hex("FF 01 00 FE 12 04 1F 08 05")).Off, "nothing new: headset off");
            sent.Clear();
            r = Talk(0x1532, 0x057D, sent, q => { var a = new byte[64]; a[0] = 7; a[1] = 2; a[2] = q[2]; a[6] = 2; a[7] = 7; a[8] = q[8]; a[10] = (byte)(q[8] == 0x80 ? 55 : 0); return a; });
            Eq(55, r.Level, "V3 X"); Eq((byte)0x85, sent[0][62], "battery checksum"); Eq((byte)0x81, sent[1][62], "charging checksum");
        }

        // the BlackShark V3 can drop its radio link when asked too often: not even the popup may ask again within 5 minutes
        static void T_BrandReader_BlackSharkKeepsItsPause()
        {
            int asked = 0;
            var t = new DateTime(2026, 1, 1);
            var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return V3(q[10], 50, 1); }, null, null) { Now = () => t };
            var list = new List<HidDev> { Hd(0x1532, 0x0577, "Razer BlackShark V3 Pro", new HidCol { Path = "x", Mi = 5, Page = 0xFF14, Usage = 1, OutLen = 64, InLen = 64 }) };
            rd.Poll(list); Eq(2, asked, "level and charging");
            t = t.AddSeconds(20); rd.Refresh(); rd.Poll(list);
            Eq(2, asked, "popup opened again: not asked");
            t = t.AddMinutes(5); rd.Poll(list);
            Eq(4, asked, "after 5 minutes");
        }

        static void T_Family_AtkAndHoltek()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x373B, 0x1216, sent, q => q[6] == 7 ? Hex("08 72 00 3A 00 07 01 2E") : Hex("08 72 00 3B 00 0F 01 01"));
            Eq(46, r.Level, "documented 2E"); Eq(true, r.Charging, "charging");
            Eq("08 7D 72 02 00 01 07 01", Head(sent[0], 8), "level"); Eq("08 85 72 02 00 01 0F 01", Head(sent[1], 8), "charging");
            True(Talk(0x373B, 0x1216, sent, q => Hex("08 72 FF 3A 00 07 01 2E")) == null, "error status");
            sent.Clear(); Eq(46, Talk(0x373B, 0x1154, sent, q => Hex("08 72 00 3A 00 07 01 2E")).Level, "ZERO by cable");
            Eq("08 7D 72 02 00 00 07 01", Head(sent[0], 8), "ZERO frame");
            r = Talk(0x373B, 0x1178, sent, q => HidIo.Normalize(Hex("00 82 00 00 00 00 00 00 00 C0 01")));
            Eq(64, r.Level, "Holtek C0"); Eq(true, r.Charging, "bit 7");
            Eq(true, Talk(0x373B, 0x1178, sent, q => HidIo.Normalize(Hex("00 82 00 00 00 00 00 00 00 40 00"))).Off, "no link");
        }

        static void T_Family_RongyuanMsiAndSplit()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x3151, 0x4011, sent, q => Hex("00 34 34 00 01 01 01"));
            Eq(52, r.Level, "documented keyboard, 52%"); Eq(DeviceKind.Keyboard, r.Kind.Value, "keyboard");
            r = Talk(0x3151, 0x402D, sent, q => Hex("00 00 00 47 01 00 01"));
            Eq(71, r.Level, "mouse slot"); Eq(DeviceKind.Mouse, r.Kind.Value, "mouse");
            Eq(true, Talk(0x3151, 0x402D, sent, q => Hex("00 00 00 47 01 01 01")).Off, "mouse idle or off");
            True(Talk(0x3151, 0x402D, sent, q => q) == null || Talk(0x3151, 0x402D, sent, q => new byte[65]) == null, "nothing ready");
            r = Run(0x0DB0, 0x9E22, q => Hex("0F 20 00 00 23 05 7A 91 00 00 00 00 05 80 56"));
            Eq(86, r.Level, "documented 56"); Eq(false, r.Charging, "on battery");
            Eq(60, Talk(0x260D, 0x1074, sent, q => Hex("09 04 00 00 00 00 3C 01")).Level, "split Compx");
        }

        // the whole way: table, collection picked, padded buffers, report ID handling, row in the list
        static BrandReader Wired(List<Device> rows, List<string> log, Func<HidDev, HidCol, byte[], byte[]> device, List<HidDev> list)
        {
            var rd = new BrandReader(null, d => rows.Add(d), null);
            rd.Session = delegate (Proto p, HidCol cmd, HidCol reply)
            {
                byte[] pending = null;
                var dev = list.Find(x => x.Cols.Contains(cmd));
                return p.Talk(HidIo.AskOver(p, cmd, reply,
                    buf => { log.Add(cmd.Path + ":" + buf.Length); pending = device(dev, cmd, buf); return true; },
                    (buf, ms) => { if (pending == null) return false; Array.Copy(pending, buf, Math.Min(pending.Length, buf.Length)); if (!p.GetFeature) pending = null; return true; }));
            };
            return rd;
        }
        static HidCol C(string path, int mi, ushort page, ushort usage, ushort inLen, ushort outLen, ushort feat)
        {
            return new HidCol { Path = path, Mi = mi, Page = page, Usage = usage, InLen = inLen, OutLen = outLen, FeatLen = feat };
        }

        static void T_Families_WholeWay()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>();
            var list = new List<HidDev> {
                Hd(0x37B0, 0x0019, "Receiver", C("other", 1, 0xFFFF, 2, 0, 0, 65), C("driver", 2, 0xFFFF, 0, 0, 0, 65)),
                Hd(0x3710, 0x5406, "8K Dongle", C("wrong", 1, 0xFF03, 2, 17, 17, 0), C("compx", 1, 0xFF02, 2, 17, 17, 0)),
                Hd(0x373B, 0x1178, "Nano", C("holtek", 1, 0xFF10, 1, 65, 65, 9)),
                Hd(0x260D, 0x1074, "EM901X", C("ask", 1, 0xFF02, 2, 0, 0, 17), C("answer", 1, 0xFF01, 0, 17, 0, 0)),
                Hd(0x3710, 0x5403, "8K", C("low", 2, 0xFFFF, 1, 65, 65, 65), C("high", 3, 0xFFFF, 1, 65, 65, 65)) };
            var rd = Wired(rows, log, delegate (HidDev d, HidCol c, byte[] q)
            {
                if (c.Path == "driver") return Hex("00 A1 00 02 02 00 83 00 60");
                if (c.Path == "compx") return q[1] == 3 ? Hex("08 03 00 00 00 01 01 00 00 00 00 00 00 00 00 00 48") : Hex("08 04 00 00 00 02 5F 00 0F F0 00 00 00 00 00 00 E9");
                if (c.Path == "holtek") return Hex("00 82 00 00 00 00 00 00 00 40 01");
                if (c.Path == "ask") return Hex("09 04 00 00 00 00 3C 00");
                return c.Path == "high" ? (q[3] == 0x81 ? Hex("00 01 08 81 01 00 00 48") : Hex("00 01 08 83 01 00 00 00")) : null;
            }, list);
            rd.Poll(list);
            Eq(5, rows.Count, "every transport gives a row: " + string.Join(" ", log.ToArray()));
            Func<string, int> level = n => rows.Find(x => x.Name == n).Level;
            Eq(96, level("LAMZU Thorn"), "feature"); Eq(95, level("Pulsar mouse"), "output and input"); Eq(64, level("ATK mouse"), "feature, then input");
            Eq(60, level("DAREU EM901X"), "two collections"); Eq(72, level("Pulsar X2 V3"), "highest interface");
            True(log.Contains("driver:65") && log.Contains("compx:17") && log.Contains("holtek:9") && log.Contains("ask:17"), "padded to the collection's length");
        }

        static void T_Families_CableAndReceiverAreOneRow()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>();
            var list = new List<HidDev> { Hd(0x37B0, 0x0019, "Receiver", C("rx", 2, 0xFFFF, 0, 0, 0, 65)), Hd(0x37B0, 0x0017, "Thorn", C("cable", 2, 0xFFFF, 0, 0, 0, 65)) };
            var rd = Wired(rows, log, (d, c, q) => c.Path == "cable" ? Hex("00 A1 00 02 02 00 83 00 40") : Hex("00 A1 00 02 02 00 83 00 00"), list);
            rd.Poll(list);
            Eq(1, rows.Count, "one mouse, one row"); Eq(64, rows[0].Level, "the cable's level"); Eq(true, rows[0].Charging, "charging"); Eq(DevState.Ok, rows[0].State, "shown");
            Eq(1, log.Count, "the receiver is not asked");
        }

        static void T_Families_SilentDeviceIsLeftAlone()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>();
            var list = new List<HidDev> { Hd(0x373B, 0x1216, "2.4G Wireless Receiver", C("nk", 1, 0xFF05, 1, 64, 64, 0)) };
            byte[] reply = null;
            var rd = Wired(rows, log, (d, c, q) => q[6] == 7 ? reply : null, list);
            var t = new DateTime(2026, 1, 1); rd.Now = () => t;
            for (int i = 0; i < 10; i++) { rd.Poll(list); t = t.AddSeconds(30); }
            Eq(3, log.Count, "three tries, then a pause");
            True(!Monitor.IsClaimed(list[0]), "still shown as not supported by the generic reader");
            rd.Refresh(); rd.Poll(list); Eq(4, log.Count, "opening the popup tries once more");
            t = t.AddSeconds(5); rd.Refresh(); rd.Poll(list); Eq(4, log.Count, "but not at every click");
            t = t.AddMinutes(11); reply = Hex("08 72 00 3A 00 07 01 2E"); rd.Poll(list);
            Eq(1, rows.Count, "answers later: shown"); True(Monitor.IsClaimed(list[0]), "and taken over");
        }

        // the limit counts every attempt: a headset that is off or silent must not be asked faster than one that answers
        static void T_BrandReader_BlackSharkPauseCountsAttempts()
        {
            Families.Forget();
            foreach (ushort pid in new ushort[] { 0x0577, 0x057A })
                foreach (bool silent in new[] { true, false })
                {
                    int asked = 0;
                    var t = new DateTime(2026, 1, 1);
                    var rd = new BrandReader(delegate (HidCol c, byte[] q, Func<byte[], bool> m) { asked++; return silent ? null : V3(q[10], 0xFF, 1); }, null, null) { Now = () => t };
                    var list = new List<HidDev> { Hd(0x1532, pid, "BlackShark V3", C("x", 5, 0xFF14, 1, 64, 64, 0)) };
                    for (int i = 0; i < 20; i++) { rd.Refresh(); rd.Poll(list); t = t.AddSeconds(30); }   // 10 minutes, the popup opened each time
                    Eq(2, asked, pid.ToString("X4") + (silent ? " silent" : " off"));
                }
        }

        static void T_Families_SilentCableDoesNotHideTheMouse()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>();
            var rx = Hd(0x37B0, 0x0019, "Receiver", C("rx", 2, 0xFFFF, 0, 0, 0, 65));
            var list = new List<HidDev> { rx };
            string level = "40";
            var rd = Wired(rows, log, (d, c, q) => c.Path == "rx" ? Hex("00 A1 00 02 02 00 83 00 " + level) : null, list);
            rd.Poll(list); Eq(DevState.Ok, rows[0].State, "on its receiver");
            level = "00"; list.Add(Hd(0x37B0, 0x0017, "Thorn", C("cable", 2, 0xFFFF, 0, 0, 0, 65)));
            rd.Poll(list); Eq(DevState.Ok, rows[0].State, "cable plugged in but silent: still shown");
        }

        // ---------------------------------------------------------------- second wave (documented bytes where there are any)
        static byte[] Raw(string h) { return HidIo.Normalize(Hex(h)); }   // as Windows gives it, report ID first
        static int At(ushort vid, ushort pid, string raw) { var r = Talk(vid, pid, new List<byte[]>(), q => Raw(raw)); return r == null ? -9 : r.Off ? -5 : r.Level; }

        static void T_Wave2_SteelSeries()
        {
            Eq(97, At(0x1038, 0x1890, "00 D2 00 61"), "documented Gen 2");
            Eq(-5, At(0x1038, 0x1890, "00 D2 00 00"), "Gen 2 off"); Eq(-5, At(0x1038, 0x1890, "00 40 FF"), "Gen 2 out of reach");
            Eq(40, At(0x1038, 0x230A, "00 B0 00 00 03 03 5A 28"), "the lower bud"); Eq(90, At(0x1038, 0x230A, "00 B0 00 00 03 02 5A 28"), "right bud in the case");
            Eq(-5, At(0x1038, 0x230A, "00 B0 00 00 02 02 5A 28"), "both in the case");
            Eq(71, At(0x1038, 0x2244, "01 B0 00 00 00 00 47 00 00 00 00 00 00 00 02 00"), "Elite"); Eq(-5, At(0x1038, 0x2244, "01 B0 00 00 00 00 47 00 00 00 00 00 00 00 01 00"), "Elite off");
            Eq(100, At(0x1038, 0x2270, "01 B0 00 00 00 00 63 00 00 00 00 00 00 00 08 00"), "Omni 99 is full");
            var sent = new List<byte[]>();
            Eq(75, Talk(0x1038, 0x1290, sent, q => Raw(q[1] == 0x41 ? "00 04" : "00 03")).Level, "Arctis Pro 3 of 4"); Eq("00 41 AA", Head(sent[0], 3), "status first");
            True(Talk(0x1038, 0x1290, sent, q => Raw("00 02")).Off, "Arctis Pro off");
        }

        static void T_Wave2_HyperX()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x03F0, 0x0C9D, sent, q => Hex(q[1] == 0x82 ? "66 82 01" : q[1] == 0x89 ? "66 89 0F 20 48" : "66 8A 01"));
            Eq(72, r.Level, "Cloud III"); Eq(true, r.Charging, "charging");
            Eq(-5, At(0x03F0, 0x0C9D, "66 82 00"), "not connected");
            Eq(62, At(0x03F0, 0x0C8C, "06 FF BB 02 00 0F 12 3E"), "documented 3E");
            Eq(55, At(0x03F0, 0x0E90, "21 FF 05 0E D8"), "3800 mV");
            Func<string, Func<byte[], byte[]>> haste = l => q => Hex(q[0] == 0x52 ? "53 01 01" : "51 02 " + l);
            Eq(-1, Talk(0x03F0, 0x0F98, sent, haste("28 00")).Level, "40% right after linking is not believed");
            Eq(77, Talk(0x03F0, 0x0F98, sent, haste("4D 00")).Level, "a real level");
            Eq(-5, At(0x03F0, 0x0F98, "53 01 00"), "mouse off");
            Eq(88, At(0x03F0, 0x028E, "00 51 00 00 00 58 01"), "Haste"); Eq(-9, At(0x0951, 0x16E1, "00 51 00 02 EC 05"), "the Dart's frame without a level");
            Eq(64, At(0x0951, 0x16E1, "00 51 00 00 03 40 00"), "Dart");
        }

        static void T_Wave2_Bragi()
        {
            var sent = new List<byte[]>();
            // receiver with one mouse behind it on channel 2; only plain frames are answered
            Func<byte[], byte[]> plain = delegate (byte[] q)
            {
                if (q[0] != 0 || q[1] < 8 || q[2] != 2) return null;
                string head = "00 0" + (q[1] & 7) + " 02 00 ";
                return Raw(head + (q[3] == 0x36 ? "04 00 00 00" : q[3] == 0x0F ? "0D 03 00 00" : q[3] == 0x10 ? "01 00 00 00" : "22 2B 00 00"));
            };
            var r = Talk(0x1B1C, 0x2B00, sent, plain);
            Eq(78, r.Level, "781 tenths"); Eq(true, r.Charging, "charging"); Eq(DeviceKind.Mouse, r.Kind.Value, "a mouse");
            foreach (var q in sent) True(Brands.For(0x1B1C, 0x2B00).Allowed(q), "only reads: " + Head(q, 5));
            True(!Brands.For(0x1B1C, 0x2B00).Allowed(Q8(2, 8, 1, 3, 0, 2)), "software mode is refused");
            True(Talk(0x1B1C, 0x2B00, sent, q => q[0] == 0 && q[1] == 8 ? Raw(q[3] == 0x36 ? "00 00 02 00 00 00 00 00" : "00 00 02 05") : null).Off, "nothing linked");
            True(Talk(0x1B1C, 0x2B00, sent, q => null) == null, "silent");
        }
        static byte[] Q8(params int[] x) { var r = new byte[x.Length]; for (int i = 0; i < x.Length; i++) r[i] = (byte)x[i]; return r; }

        static void T_Wave2_Asus()
        {
            Families.Forget();
            Eq(66, At(0x0B05, 0x1A94, "00 12 07 00 00 42 00 00 00 00 01"), "mouse, byte 5"); Eq(75, At(0x0B05, 0x18E5, "00 12 07 00 00 03"), "quarters");
            Eq(80, At(0x0B05, 0x1A85, "00 12 01 00 00 00 50 00 00 01"), "keyboard, byte 6"); Eq(80, At(0x0B05, 0x193E, "00 12 01 00 00 00 00 00 00 00 00 50"), "Falchion, byte 11");
            Eq(66, At(0x0B05, 0x1B68, "03 12 07 00 00 42"), "behind a receiver, byte 5 too");
            Eq(-9, At(0x0B05, 0x1A94, "00 FF AA"), "an empty receiver is not an answer");
            Families.Prove(Families.Id(0x0B05, 0x1A94)); Eq(-5, At(0x0B05, 0x1A94, "00 FF AA"), "off, once known"); Families.Forget();
            Eq(58, At(0x0B05, 0x1CAC, "CC 12 12 00 00 5A 3A 00"), "the lower earbud");
            var rx = Hd(0x0B05, 0x1B68, "ROG receiver", new HidCol { Path = "a&col02#", Mi = 2, Page = 0xFF00, InLen = 64, OutLen = 64 }, new HidCol { Path = "a&Col03#", Mi = 2, Page = 0xFF00, InLen = 64, OutLen = 64 });
            Eq("a&Col03#", Brands.For(0x0B05, 0x1B68).Pick(rx).Path, "the mouse channel");
            var leds = Hd(0x0B05, 0x1A07, "keyboard", new HidCol { Path = "keys", Mi = 0, Page = 1, Usage = 6, InLen = 65, OutLen = 65 });
            True(Brands.For(0x0B05, 0x1A07).Pick(leds) == null, "never the keyboard's own collection");
        }

        static void T_Wave2_Headsets()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x0B0E, 0x2E51, sent, q => q[1] == 4 ? Hex("05 00 04 " + q[3].ToString("X2") + " C4 12 02 01 3C") : null);
            Eq(60, r.Level, "Jabra"); Eq(true, r.Charging, "charging"); Eq((byte)4, sent[0][1], "behind the Link receiver first");
            Eq(true, Talk(0x0B0E, 0x2E51, sent, q => Hex("05 00 " + q[1].ToString("X2") + " " + q[3].ToString("X2") + " C2 FE F3")).Off, "Jabra offline");
            Eq(82, At(0x0ECB, 0x2125, "86 00 DD 01 00 01 00 00 00 00 00 0D 00 01 00 52"), "JBL 650");
            Eq(40, At(0x3837, 0x600A, "55 65 28 02"), "documented BLK"); Eq(-5, At(0x3837, 0x600A, "55 65 28 1A"), "BLK off"); Eq(-9, At(0x3837, 0x600A, "55 65 01 00"), "BLK echo");
            Eq(63, At(0x35BB, 0xA00B, "D0 35 BB 0A 00 01 3F 00"), "HECATE");
            Eq(45, Talk(0x36BC, 0x0001, sent, q => q[1] == 0x11 ? Hex("02 11 21 00 01") : Hex("02 F1 21 00 00 00 00 00 00 00 00 00 00 00 00 2D")).Level, "Scape");
        }

        // the JBL Quantum gives its level to whoever reads it: nothing may be written
        static void T_Wave2_JblIsOnlyRead()
        {
            int written = 0; var p = Brands.For(0x0ECB, 0x206B);
            var d = Hd(0x0ECB, 0x206B, "JBL Quantum350 Wireless", C("no", 3, 0xFF00, 1, 64, 64, 64), C("yes", 3, 1, 0, 0, 0, 64));
            Eq("yes", p.Pick(d).Path, "its collection");
            var r = p.Talk(HidIo.AskOver(p, d.Cols[1], d.Cols[1], b => { written++; return true; }, (b, ms) => { b[1] = (byte)(b[0] == 0x68 ? 1 : 37); return true; }));
            Eq(37, r.Level, "level"); Eq(0, written, "nothing written");
        }

        static void T_Wave2_Controllers()
        {
            var sent = new List<byte[]>();
            Func<int, Func<byte[], byte[]>> pad = model => delegate (byte[] q)
            {
                var a = new byte[64]; a[0] = 2; a[1] = 4; a[4] = q[2]; a[5] = 1;
                if (q[2] == 0) { a[22] = (byte)model; a[23] = (byte)(model >> 8); } else a[18] = (byte)(q[2] == 0x20 ? 1 : 56);
                return a;
            };
            var r = Talk(0x2DC8, 0x310B, sent, pad(0x6013)); Eq(56, r.Level, "8BitDo on its receiver"); Eq(false, r.Charging, "on battery");
            Eq(true, Talk(0x2DC8, 0x310B, sent, pad(0x6012)).Charging, "by cable");
            Eq(DeviceKind.Controller, Brands.For(0x2DC8, 0x310B).Kind, "a controller");
            Eq(96, At(0x3537, 0x103E, "06 0E 0A 01 03 01 16 01 02 03 04 05 06 60 00"), "documented GameSir");
            True(Talk(0x3537, 0x103E, sent, q => Raw("06 0E 0A 01 03 01 16 01 02 03 04 05 06 FF 00")).Charging, "FF: charging");
            Eq(-9, At(0x3537, 0x1098, "00 01 01"), "our own question is not an answer");
            Eq(60, At(0x37D7, 0x2501, "04 5A A5 01 00 00 80 01 00 00 00 00 03"), "Apex 5, 3 of 5"); Eq(30, At(0x37D7, 0x2502, "00 5A A5 01 00 00 95 01 00 00 00 00 03"), "Apex 6, 3 of 10");
            Eq(50, At(0x413D, 0x2104, "00 A5 06 04 32 00 E1"), "MOJHON, sum checked"); Eq(-9, At(0x413D, 0x2104, "00 A5 06 04 32 00 E2"), "wrong sum");
        }

        static void T_Wave2_Mice()
        {
            var sent = new List<byte[]>();
            var r = Talk(0x320F, 0x226F, sent, q => Hex("04 " + q[1].ToString("X2") + " " + q[2].ToString("X2") + " 1A 02 00 00 00 61 00")); Eq(97, r.Level, "documented M999"); Eq((byte)2, sent[0][4], "asks the mouse");
            Eq(-9, At(0x320F, 0x226F, "04 00 00 1A 02 00 00 00 61 00"), "another program's answer is skipped");
            Eq(80, At(0x369B, 0x0024, "A1 02 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 02 25 50"), "NearLink");
            Eq(64, At(0x3837, 0x4245, "00 AA 30 00 00 00 00 00 00 40 01"), "G3 V2");
            Eq(43, Talk(0x258A, 0x002F, sent, q => Hex(q[1] == 0x80 ? "05 80 01" : "05 90 11 2B")).Level, "M602-KS");
            Eq(94, Talk(0x372E, 0x1026, sent, q => Hex(q[5] == 0x47 ? "03 50 00 01 00 01 01" : "03 50 00 0B 00 01 5E 21 07")).Level, "documented S9 Pro");
            sent.Clear(); Eq(94, Talk(0x372E, 0x1019, sent, q => Hex("03 50 00 0B 02 01 5E 21 07")).Level, "RK M3"); Eq("03 22 50 00 02 4F 81", Head(sent[0], 7), "documented question");
            Talk(0x372E, 0x1027, sent, q => null); Eq("03 20 50 00 00 4F 81", Head(sent[1], 7), "documented question");
            r = Talk(0x36A4, 0x4001, sent, q => Hex("06 00 00 81 " + q[4].ToString("X2") + " 00 00 00 03 01 E4 03")); Eq(100, r.Level, "documented E4"); Eq(true, r.Charging, "charging");
            r = Talk(0x5253, 0x1020, sent, q => q[0] == 0x12 ? Hex("12 F9 C8 C7 E9 BF DD FA FA FF F6 AE FF A9") : null); Eq(81, r.Level, "documented MCHOSE"); Eq(false, r.Charging, "on battery");
            True(Talk(0x5253, 0x1020, sent, q => q) == null, "MCHOSE echo");
            Eq(-5, At(0x36F9, 0xAA20, "00 55 12 04 00 00 00"), "asleep"); Eq(70, At(0x2516, 0x01B7, "00 47 81 50 00 00 00 00 00 00 00 46 00 01"), "MM712");
            Eq(64, At(0x248A, 0xFF4C, "51 06 01 00 8A 24 4E FF 05 01 09 40 00"), "documented L7"); Eq(-5, At(0x248A, 0xFF4C, "51 06 01 00 8A 24 4E FF 05 01 01 40 01"), "not linked: the old level is not shown");
            Eq(74, At(0x248A, 0xFF4E, "51 06 01 00 8A 24 4E FF 05 01 00 4A 01"), "by cable");
            r = Talk(0x3434, 0xD029, sent, q => q[0] == 0xB5 ? Hex("B5 03 00 34 34 60 D0 01") : Hex("B3 06 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 D0")); Eq(80, r.Level, "Keychron"); Eq(true, r.Charging, "charging");
            Eq(-5, At(0x3434, 0xD029, "B5 03 00 34 34 60 D0 00"), "Keychron off");
        }

        static void T_Wave2_Keyboards()
        {
            var sent = new List<byte[]>();
            Eq(33, At(0x046A, 0x01B7, "04 72 00 1A 03 00 00 55 21 00"), "documented CHERRY"); Eq(58, At(0x320F, 0x5048, "04 00 00 1A 00 00 00 01 3A 01"), "documented IQUNIX");
            Eq(47, Talk(0x3738, 0x00BB, sent, q => Hex("04 " + q[1].ToString("X2") + " " + q[2].ToString("X2") + " 1A 00 00 00 00 2F 00")).Level, "Celeris");
            sent.Clear(); Eq(76, Talk(0x05AC, 0x024F, sent, q => Raw("00 20 01 00 4C")).Level, "AK820"); Eq((byte)0x21, sent[0][32], "sum");
            True(Talk(0x05AC, 0x024F, sent, q => HidIo.Normalize(q)) == null, "a VIA keyboard sends the question back: not 0%");
            Eq(91, At(0x1A2C, 0x8FFF, "00 AA 55 CC 33 0E 5B 01"), "X98"); Eq(-5, At(0x1A2C, 0x8FFF, "00 AA 55 CC 33 0E 5B 00"), "X98 off");
            var apple = Hd(0x05AC, 0x024F, "Apple keyboard", C("keys", 0, 1, 6, 9, 2, 0), C("fn", 1, 0xFF00, 1, 33, 33, 0));
            True(Brands.For(0x05AC, 0x024F).Pick(apple) == null, "a real Apple keyboard is not asked");
        }

        static void T_BrandReader_KeyboardsCanSleep()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>(); var t = new DateTime(2026, 1, 1); string reply = "00 20 01 00 4C";
            var list = new List<HidDev> { Hd(0x342D, 0xE479, "P75", C("k", 1, 0xFF60, 0x61, 33, 33, 0)) };
            var rd = Wired(rows, log, (d, c, q) => reply == null ? null : Hex(reply), list); rd.Now = () => t;
            for (int i = 0; i < 20; i++) { rd.Poll(list); t = t.AddSeconds(30); }
            Eq(1, log.Count, "once in 10 minutes"); Eq(76, rows[0].Level, "shown");
            rd.Refresh(); rd.Poll(list); Eq(2, log.Count, "and when the popup opens");
            t = t.AddMinutes(10); reply = null; rd.Poll(list); int n = log.Count;
            Eq(DevState.Ok, rows[0].State, "one silence: it may only be asleep");
            t = t.AddSeconds(30); rd.Poll(list); Eq(n, log.Count, "not yet");
            t = t.AddSeconds(31); rd.Poll(list); Eq(DevState.Off, rows[0].State, "silent again a minute later: gone");
            Families.Forget();
        }

        // ---- found by the independent review of the second wave
        static void T_BrandReader_KeyboardOnItsCable()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>(); var t = new DateTime(2026, 1, 1);
            var list = new List<HidDev> { Hd(0x046A, 0x00EA, "rx", C("rx", 1, 0xFF1C, 0x92, 64, 64, 0)), Hd(0x046A, 0x00E3, "cable", C("cable", 1, 0xFF1C, 0x92, 64, 64, 0)) };
            var rd = Wired(rows, log, (d, c, q) => c.Path == "cable" ? Hex("04 72 00 1A 03 00 00 55 21 00") : null, list); rd.Now = () => t;
            for (int i = 0; i < 12; i++) { rd.Poll(list); Eq(DevState.Ok, rows[0].State, "on its cable, poll " + i); Eq(true, rows[0].Charging, "charging, poll " + i); t = t.AddSeconds(30); }
            Families.Forget();
        }

        static void T_BrandReader_KeyboardUnpluggedFromItsCable()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>(); var t = new DateTime(2026, 1, 1);
            var cable = Hd(0x046A, 0x00E3, "cable", C("cable", 1, 0xFF1C, 0x92, 64, 64, 0));
            var list = new List<HidDev> { Hd(0x046A, 0x00EA, "rx", C("rx", 1, 0xFF1C, 0x92, 64, 64, 0)) };
            var rd = Wired(rows, log, (d, c, q) => Hex("04 72 00 1A 03 00 00 55 21 00"), list); rd.Now = () => t;
            rd.Poll(list); Eq(false, rows[0].Charging, "on its receiver");
            t = t.AddSeconds(20); list.Add(cable); rd.Poll(list); Eq(true, rows[0].Charging, "cable in");
            t = t.AddSeconds(20); list.Remove(cable); rd.Poll(list); Eq(false, rows[0].Charging, "cable out: not charging any more, at once");
            int n = log.Count; t = t.AddSeconds(30); rd.Poll(list); Eq(n, log.Count, "then the usual pace");
            Families.Forget();
        }

        // the owner's MCHOSE, 26 Dec: 20% for two hours on its cable, 80% as soon as it came out
        static void T_Device_LevelFrozenOnTheCable()
        {
            Fresh();
            var t = new DateTime(2026, 12, 26); var d = Dev("mchose-v9", 10); d.FrozenOnCable = true; d.Now = () => t;
            Func<Row> row = () => Rows.Build(new[] { d }, NoEstimate)[0];
            var gate = new ChangeGate(); gate.Changed(d);
            d.Accept(10, true, false); Eq(-1, row().Level, "on its cable: no level"); Eq(Strings.Charging, row().Detail, "only that it charges"); Eq(Accent.Charging, row().Accent, "in the charging color");
            True(gate.Changed(d), "the popup is told"); Eq("MCHOSE-V9, " + Strings.Charging, Rows.Spoken(row()), "spoken without a level");
            Risk.Threshold = 15; d.Accept(10, false, false);
            Eq(-1, row().Level, "cable out: the old level still comes"); Eq(false, Risk.IsAtRisk(d), "and does not raise an alert"); Eq(0, Reminder.Due(new[] { d }, false).Count, "nor a reminder");
            d.Accept(80, false, false); Eq(80, row().Level, "the first new level is taken at once");
            d.Accept(80, true, false); d.Accept(80, false, false); t = t.AddSeconds(121); d.Accept(80, false, false); Eq(80, row().Level, "a short charge: the same level is believed after two minutes");
            d.Accept(80, true, false); d.Accept(100, false, true); Eq(100, row().Level, "full is believed");
            d.Accept(100, true, false); Eq(0, Reminder.FullDue(new[] { d }, false).Count, "an old 100% is not a full charge");
            var other = Dev("x", 40); other.Accept(45, true, false); Eq(false, other.LevelUnknown, "other devices keep their level"); Fresh();
        }

        static void T_Generic_JoystickPartIsNotAController()
        {
            Eq(DeviceKind.Mouse, Generic.KindOf(Hd(1, 2, "8K Dongle", C("a", 0, 1, 2, 8, 0, 0), C("b", 1, 1, 4, 8, 0, 0))), "a mouse with a joystick part");
            Eq(DeviceKind.Keyboard, Generic.KindOf(Hd(1, 2, "HE80", C("a", 0, 1, 6, 8, 0, 0), C("b", 1, 1, 5, 8, 0, 0))), "a keyboard with one");
            Eq(DeviceKind.Controller, Generic.KindOf(Hd(1, 2, "Wireless", C("b", 1, 1, 5, 8, 0, 0))), "only a gamepad");
        }

        static void T_BrandReader_KeyboardMissKeepsThePace()
        {
            Families.Forget();
            var rows = new List<Device>(); var log = new List<string>(); var t = new DateTime(2026, 1, 1); string reply = "00 20 01 00 4C";
            var list = new List<HidDev> { Hd(0x342D, 0xE479, "P75", C("k", 1, 0xFF60, 0x61, 33, 33, 0)) };
            var rd = Wired(rows, log, (d, c, q) => reply == null ? null : Hex(reply), list); rd.Now = () => t;
            rd.Poll(list); t = t.AddMinutes(11); reply = null; rd.Poll(list); int n = log.Count;
            t = t.AddSeconds(5); rd.Refresh(); rd.Poll(list); Eq(n, log.Count, "the popup right after a miss waits its minute too"); Eq(DevState.Ok, rows[0].State, "still shown");
            t = t.AddSeconds(60); rd.Poll(list); Eq(DevState.Off, rows[0].State, "gone"); n = log.Count;
            for (int i = 0; i < 10; i++) { t = t.AddSeconds(30); rd.Poll(list); }
            Eq(n, log.Count, "once gone, every 10 minutes again");
            Families.Forget();
        }

        static void T_Echo_IsNeverAnAnswer()
        {
            var p = Brands.For(0x03F0, 0x0C9D); var c = C("x", 0, 0xFF90, 1, 62, 62, 0); byte[] last = null;
            True(p.Talk(HidIo.AskOver(p, c, c, b => { last = (byte[])b.Clone(); return true; }, (b, ms) => { if (last == null) return false; Array.Copy(last, b, 62); last = null; return true; })) == null, "our own question back is silence, not 'off'");
        }

        static void T_Review_Selection()
        {
            var jabra = Hd(0x0B0E, 0x2548, "Evolve", C("one", 3, 0xFF00, 1, 64, 64, 0), C("five", 3, 0xFF00, 5, 64, 64, 0), C("other", 3, 0xFF00, 9, 64, 64, 0));
            Eq("five", Brands.For(0x0B0E, 0x2548).Pick(jabra).Path, "Jabra usage 5 first"); jabra.Cols.RemoveAt(1);
            Eq("one", Brands.For(0x0B0E, 0x2548).Pick(jabra).Path, "then 1"); jabra.Cols.RemoveAt(0);
            True(Brands.For(0x0B0E, 0x2548).Pick(jabra) == null, "nothing else"); True(Brands.For(0x0B0E, 0x2548).Cable, "the headset's own cable");
            Eq(DeviceKind.Mouse, Brands.For(0x17EF, 0x61E7).Kind, "MK9 Pro as the source lists it");
            var shared = Hd(0x258A, 0x002F, "x", C("a", 1, 0xFF00, 1, 8, 0, 8));
            True(Brands.For(0x258A, 0x002F).Pick(shared) == null, "258A is shared: the exact shape only");
            True(Brands.For(0x3537, 0x10ED).Pick(Hd(0x3537, 0x10ED, "x", C("g", 0, 0xFF7A, 1, 64, 8, 0))) != null, "a short question is enough");
            True(Brands.For(0x0ECB, 0x2125).Pick(Hd(0x0ECB, 0x2125, "x", C("j", 0, 0xFF12, 1, 64, 0, 11))) != null, "11 bytes carry the JBL question");
            True(Brands.For(0x0B05, 0x1B84).OutReport, "ASUS headsets are asked with a control transfer");
        }

        static void T_Review_Protocols()
        {
            var sent = new List<byte[]>();
            // the wired Scimitar has no children: it answers for itself
            var r = Talk(0x1B1C, 0x2B22, sent, q => q[0] == 2 && q[1] == 8 ? Hex(q[3] == 0x36 ? "01 00 02 05" : q[3] == 0x0F ? "01 00 02 00 F4 01" : "01 00 02 00 01 00") : null);
            Eq(50, r.Level, "Scimitar by cable");
            Eq(-9, At(0x3434, 0xD038, "00 41 00 00 01 00 00 32"), "4K mouse: an unknown layout is not guessed");
            True(Talk(0x5253, 0x1020, sent, q => Hex("12 F9 FF FE E9 BF DD FA FA FF F6 AE FF A9")) == null, "another maker's answer");
            var p = Brands.For(0x36A4, 0x4001); var c = C("b", 0, 0xFF01, 1, 0, 0, 41); int tries = 0; byte seq = 0;
            True(p.Talk(HidIo.AskOver(p, c, c, b => { tries++; seq = b[4]; return true; }, (b, ms) => { True(ms >= 100, "time to read: " + ms); b[0] = 6; b[3] = 0x81; b[4] = seq; b[8] = 3; b[9] = 1; b[10] = 50; return true; })).Level == 50, "GAMEBOOSTER"); Eq(1, tries, "at once");
        }

        static void T_Families_TableIsSound()
        {
            Eq(0, Families.Twice.Count, "no USB ID listed twice");
            int tested = 0;
            foreach (var e in Families.Index)
            {
                ushort vid = (ushort)(e.Key >> 16), pid = (ushort)e.Key;
                string id = string.Format("{0:X4}:{1:X4}", vid, pid);
                foreach (var b in Brands.All) True(!b.Has(vid, pid), id + " also in Brands");
                var p = Families.For(vid, pid);
                True(p.Name.Length > 2 && (p.Talk != null) != (p.Queries != null), id + " is complete");
                True(p.Talk == null || p.Allowed != null, id + " has a write filter");
                True(vid != 0x054C && vid != 0x045E && vid != 0x057E && vid != 0x046D && vid != 0x38A6 && vid != 0x291D && vid != 0x0D8C, id + " belongs to another reader");
                True(p.Kind != DeviceKind.Keyboard || p.MinSeconds >= 600, id + " lets the keyboard sleep");
                if (e.Value.Tested) tested++;
            }
            // a question in the wrong protocol can hang these until they are replugged
            foreach (var x in new[] { "3554:FA09", "3554:FB40", "3710:5402", "03F0:0D93", "0ECB:20D9", "1915:AC0B", "3770:0300", "046D:0ACB" })
                True(!Families.Index.ContainsKey(Convert.ToUInt32(x.Replace(":", ""), 16)), x + " must never be asked");
            foreach (var x in NotCompx.Split(' '))
            {
                Families.Entry e;
                uint id = Convert.ToUInt32(x, 16);
                if (Families.Index.TryGetValue(id, out e)) True(!Families.ProtocolOf(id).StartsWith("compx"), x + " does not speak Compx");
            }
            Console.WriteLine("  families: " + Families.Index.Count + " USB IDs, " + tested + " tested on hardware by the source");
        }

        const string NotCompx = "33E40017 33E42708 33E42717 33E43508 33E43517 33E43608 33E43617 33E43708 33E43717 33E43808 33E43817 33E43908 33E43917 33E45308 33E45317 33E45403 33E45404 33E45407 33E45408 33E45417 33E45608 33E45617 33E45703 33E45704 33E45707 33E45708 33E45717 33E45803 33E45804 33E45807 33E45808 33E45817 33E45903 33E45904 33E45907 33E45908 33E45917 33E46808 33E46817 33E47203 33E47204 33E47704 33E47708 33E47713 33E47717 33E47904 33E47908 33E47913 33E47917 33E4FFFF 3554FA09 35BBA009 35BBA209 37102402 37102403 37102404 37102407 37102408 37102502 37102503 37102504 37102506 37102507 37108601 3710F003 373B1154 373B1155 373B11DB 373B11DC 373B1211 373B1213 373B1214 373B1215 373B1216 373B1222 373B1223 373B1224 373B123A 373B124C 373B124D 373B124F 373B1251 373B1263 373B1264 373B1268 373B127B 373B1287 373B1288 373B128F 373B1290 373B1291 373B1299 373B129A 373B129E 373B12A3 373B12B1 373B12CD 373B12CE 373B12D0 373B12D1 373B12D2 373B12D8 373B12D9 373B12DC 373B12DE 373B12E1 373B12E3 373B12EA 373B12EC 373B12F1 373B12F5 373B1300 373B1301 373B1302 373B1304 373B1305 373B1306 373B1307 373B1308 373B130B 373B130E 373B130F 373B1310 373B1311 373B1312 373B1314 373B1315 373B1324 373B1331 373B1332 373B1337 373B1338 373B133C 373B133D 373B133E 373B133F 373B1343 373B1344 373B1345 373B1346 373B1347 373B1348 373B134B 373B134C 373B134D 373B134E 373B134F 373B1350 373B1357 373B135B 373B135C 373B135D 373B135E 373B1366 373B1367 373B1368 373B1369 373B1371 373B1374 373B1375 373B1261 373B1262 373B12D3 373B12D4 373B12D5 373B12D6 373B1028 373B1029 373B1147 373B1148 373B1196 373B2151 373B2152 373B215E 373B10D8 373B10EC 373B10F0 373B10F1 373B112D 373B1178 373B129F 373B120C 373B11CA 373B11CB 373B1203 373B1204 37700136 37700194 37700300 3770F101 3770F301 37105402 37105403 37105404 37105405 37103402 37103406 37107401";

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

        // ---------------------------------------------------------------- Time left: flicker and use across sessions
        // The MCHOSE reports in steps of 10 and flips between two of them for hours (30, 20, 30, 20...). Every flip down
        // was counted as 10% used in minutes, so it said "20 min left" for days.
        static List<History.Rec> Recs(params string[] lines)
        {
            var l = new List<History.Rec>();
            foreach (var x in lines) l.Add((History.Rec)History.ParseLine("h,2026-12-" + x));
            return l;
        }
        static double HoursLeft(List<History.Rec> r, bool charging, int level, string now)
        {
            return History.HoursLeft(r, "h", charging, level, DateTime.Parse("2026-12-" + now));
        }
        static void Near(double want, double got, string what)
        {
            True(Math.Abs(want - got) < 0.06, what + ": expected ~" + want + ", got " + got);
        }

        // ---------------------------------------------------------------- Popup motion
        static void T_Motion_ReachesItsTargetWithoutPassingIt()
        {
            var m = new Motion(0); m.Go(1, 30, 10.0, true);
            double last = 0;
            for (double t = 10; t < 10.6; t += 0.003)
            {
                double x = m.At(t);
                True(x >= last - 1e-9 && x <= 1.0000001, "only moves forward, at " + t);
                last = x;
            }
            True(m.At(10.13) > 0.85, "most of the way in 130 ms");
            True(!m.Settled(10.05) && m.Settled(10.6) && m.At(10.6) == 1, "ends exactly on the target");
        }

        static void T_Motion_TurnsAroundWithoutAJump()
        {
            var m = new Motion(0); m.Go(1, 30, 0, true);
            double before = m.At(0.05), v = (m.At(0.0501) - m.At(0.0499)) / 0.0002;
            m.Go(0, 45, 0.05, true);
            Near(before, m.At(0.05), "same place");
            True(Math.Abs((m.At(0.0501) - m.At(0.05)) / 0.0001 - v) < 0.5, "same speed");
            True(m.At(0.5) == 0, "and goes back");
        }

        static void T_Motion_JumpsWhenWindowsShowsNoAnimations()
        {
            var m = new Motion(0); m.Go(1, 30, 5, false);
            True(m.At(5) == 1 && m.Settled(5), "there at once");
        }

        static void T_Motion_FollowsWindowsUntilChosen()
        {
            Fresh();
            True(Motion.Decide(true) && !Motion.Decide(false), "not chosen: as in Windows");
            Prefs.Animations = 1; True(Motion.Decide(false), "chosen on: also when Windows has them off");
            Prefs.Animations = 0; True(!Motion.Decide(true), "chosen off");
            Fresh(); True(!Motion.Decide(false), "reset: as in Windows again");
        }

        static void T_Rows_SpokenForScreenReaders()
        {
            Eq("PRO X2, 62%, ~14 h left", Rows.Spoken(new Row { Model = "PRO X2", Level = 62, Detail = "~14 h left" }), "name, level, time");
            Eq("PRO X2, 62%", Rows.Spoken(new Row { Model = "PRO X2", Level = 62, Detail = "" }), "times off");
            Eq("Dongle, not supported yet", Rows.Spoken(new Row { Model = "Dongle", Level = -1, Unsupported = true, Detail = "not supported yet" }), "no level");
        }

        static void T_TimeLeft_InHoursOfUse_NeverDays()
        {
            Eq("~48 h", History.Fmt(48), "not '2 d': these are hours of use, not days on the calendar");
            Eq("~54 h", History.Fmt(53.6), "whole hours");
            Eq("~24 h", History.Fmt(23.99), "no jump at a day");
            Eq("~120 h", History.Fmt(120), "long lasting mice");
        }

        static void T_Logo_SameBoxAtEverySize()
        {
            foreach (int px in new[] { 16, 20, 24, 28, 32, 40, 48, 256 })
                using (var b = Logo.Render(px, LogoState.Normal))
                using (var r = Logo.Render(px, LogoState.Risk))
                {
                    True(b.GetPixel(0, 0).A < 128 && b.GetPixel(px - 1, px - 1).A < 128, px + " px: round corners");
                    True(b.GetPixel(px / 2, 0).A == 255 && b.GetPixel(0, px / 2).A == 255 && b.GetPixel(px - 1, px / 2).A == 255, px + " px: the box fills the square");
                    True(b.GetPixel(px / 2, px / 2).GetBrightness() < 0.25, px + " px: open in the middle");
                    int white = 0, cyan = 0, orange = 0, margin = px;
                    for (int y = 0; y < px; y++)
                        for (int x = 0; x < px; x++)
                        {
                            var c = b.GetPixel(x, y); var q = r.GetPixel(x, y);
                            if (c.R > 200) { white++; margin = Math.Min(margin, x); }
                            if (c.B > 200 && c.R < 90) cyan++;
                            if (q.R > 200 && q.B < 90) orange++;
                        }
                    True(white > cyan && cyan > 0 && orange > 0, px + " px: white, cyan and orange are clear");
                    True(margin >= px / 8, px + " px: the symbol keeps off the edge");
                }
        }

        static void T_Version_OneEverywhere()
        {
            var a = typeof(App).Assembly;
            Eq(App.Version + ".0", System.Diagnostics.FileVersionInfo.GetVersionInfo(a.Location).FileVersion, "file properties");
            Eq("GearBattery", System.Diagnostics.FileVersionInfo.GetVersionInfo(a.Location).ProductName, "product name");
            True(Generic.ReportText(new HidDev { Product = "x" }).Contains("GearBattery " + App.Version), "support report");
        }

        static void T_TimeLeft_FlickerIsNotUse()
        {
            // 40 reached at 10:00, 30 at 14:00 (10% in 4 h), then flips 30/40 every few minutes
            var r = Recs("24T09:00:00,50,I,0", "24T10:00:00,40,C,0", "24T10:02:00,50,C,0", "24T10:10:00,40,C,0", "24T12:00:00,50,C,0",
                         "24T14:00:00,30,C,0", "24T14:02:00,40,C,0", "24T14:10:00,30,C,0", "24T14:12:00,40,C,0");
            Near(12 - 0.2, HoursLeft(r, false, 40, "24T14:12:00"), "30% at 2.5%/h, less the 12 min used since");
        }

        static void T_TimeLeft_FlickerAloneTeachesNothing()
        {
            var r = Recs("24T09:00:00,40,I,0", "24T10:00:00,30,C,0", "24T10:05:00,40,C,0", "24T10:15:00,30,C,0", "24T10:45:00,40,C,0", "24T11:15:00,30,C,0");
            True(double.IsNaN(HoursLeft(r, false, 30, "24T11:20:00")), "only one real drop: still learning");
        }

        static void T_TimeLeft_AddsUpUseAcrossSessions()
        {
            // 40 at 10:00, used 2 h, off for a day, used 3 h more until 30: 10% in 5 h of use
            var r = Recs("23T09:00:00,50,I,0", "23T10:00:00,40,C,0", "23T12:00:00,40,O,0", "24T12:00:00,40,I,0", "24T15:00:00,30,C,0");
            Near(15, HoursLeft(r, false, 30, "24T15:00:00"), "time off is not use");
        }

        static void T_TimeLeft_CountsDownBetweenSteps()
        {
            var r = Recs("24T09:00:00,50,I,0", "24T10:00:00,40,C,0", "24T14:00:00,30,C,0", "24T15:00:00,30,H,0");
            Near(10, HoursLeft(r, false, 30, "24T16:00:00"), "2 h into the step");
            r = Recs("24T09:00:00,50,I,0", "24T10:00:00,40,C,0", "24T14:00:00,30,C,0", "24T17:00:00,30,H,0", "24T20:00:00,30,H,0");
            Near(8, HoursLeft(r, false, 30, "24T21:00:00"), "never below the next step while it is not reached");
        }

        static void T_TimeLeft_StartsOverAfterACharge()
        {
            var r = Recs("23T09:00:00,50,I,0", "23T10:00:00,40,C,0", "23T14:00:00,30,C,0", "24T08:00:00,100,I,0", "24T09:00:00,90,C,0");
            Near(36, HoursLeft(r, false, 90, "24T09:00:00"), "charged while the app was off: keeps the rate, new level");
        }

        static void T_TimeLeft_ADropWhileOffIsNotMeasured()
        {
            // found at 40 when switched on: nobody saw when 40 began, so 40 to 30 in 15 min says nothing
            var r = Recs("23T09:00:00,50,I,0", "23T10:00:00,50,O,0", "24T10:00:00,40,I,0", "24T10:30:00,30,C,0");
            True(double.IsNaN(HoursLeft(r, false, 30, "24T10:30:00")), "still learning");
        }

        static void T_TimeLeft_Charging()
        {
            var r = Recs("23T10:00:00,40,C,1", "23T10:10:00,50,C,1", "23T10:40:00,60,C,1");
            Near(40 / 20.0, HoursLeft(r, true, 60, "23T10:40:00"), "10% in 30 min");
        }

        // "hours level kind charging" per record, on a day that starts at 0; levels as "from-to:level" ("c" charging)
        static string Chart(string recs, double from, double now, bool live, bool frozen)
        {
            var day = new DateTime(2026, 12, 1); var list = new List<History.Rec>();
            foreach (var s in recs.Split(';'))
            {
                var p = s.Trim().Split(' '); if (p.Length < 4) continue;
                list.Add(new History.Rec { Dev = "d", T = day.AddHours(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture)), Level = int.Parse(p[1]), Kind = p[2][0], Chg = p[3] == "1" });
            }
            var o = new List<string>();
            foreach (var s in HistoryChart.Series(list, "d", day.AddHours(from), day.AddHours(now), live, frozen))
                o.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}-{1}:{2}{3}", (s.From - day).TotalHours, (s.To - day).TotalHours, s.Level, s.Charging ? "c" : ""));
            return string.Join(" ", o.ToArray());
        }

        static void T_Chart_Spans()
        {
            Eq("", Chart("", 0, 24, true, false), "no history");
            Eq("1-2:80 2-3:79", Chart("1 80 I 0;2 79 C 0", 0, 3, true, false), "held until it changes, and up to now while connected");
            Eq("1-2:80 2-2:79", Chart("1 80 I 0;2 79 C 0", 0, 3, false, false), "not drawn after it was last seen");
            Eq("1-2:80 6-7:80", Chart("1 80 I 0;2 80 O 0;6 80 I 0", 0, 7, true, false).Replace(" 2-2:80", ""), "nothing while it was off");
            Eq("1-1.5:80", Chart("1 80 I 0;1.25 -1 S 0;1.25 80 I 0", 0, 1.5, true, false), "restarting the app is not a gap");
            Eq("1-1:80 9-10:70", Chart("1 80 I 0;9 70 I 0", 0, 10, true, false), "closed for hours: a gap");
            Eq("1-4:80 4-5:70", Chart("1 80 I 0;4 70 C 0", 0, 5, true, false), "old notes, without the half-hourly ones");
            Eq("4-5:80 5-6:79", Chart("2 80 I 0;3 80 H 0;5 79 C 0", 4, 6, true, false), "the level it came in with");
        }

        static void T_Chart_ChargingAndFlicker()
        {
            Eq("1-2:20 2-3:40c 3-4:60", Chart("1 20 I 0;2 40 C 1;3 60 C 0", 0, 4, true, false), "charging");
            Eq("1-2:10 2-4:-1c 4-5:80", Chart("1 10 I 0;2 20 C 1;3 20 H 1;4 80 C 0", 0, 5, true, true), "an old level on the cable is never drawn");
            Eq("1-1.5:30 1.5-3:20", Chart("1 30 I 0;1.5 20 C 0;2 30 C 0;2.5 20 C 0", 0, 3, true, false), "a sensor between two steps");
            Eq("1-2:20 2-3:50", Chart("1 20 I 0;2 50 C 0", 0, 3, true, false), "a real rise stays");
            Eq("1-1.5:20 1.5-2:27", Chart("1 20 I 0;1.5 27 I 0", 0, 2, true, false), "charged while off");
        }

        static void T_Chart_Bars()
        {
            var a = new DateTime(2026, 12, 1); var e = new DateTime[9]; for (int i = 0; i < 9; i++) e[i] = a.AddHours(i);
            var s = new List<Span> {
                new Span { From = a.AddHours(1), To = a.AddHours(1.5), Level = 60 }, new Span { From = a.AddHours(1.5), To = a.AddHours(2), Level = 50 },
                new Span { From = a.AddHours(4), To = a.AddHours(5), Level = -1, Charging = true }, new Span { From = a.AddHours(6), To = a.AddHours(6), Level = 90 } };
            // before anything was seen; 60 to 50; off twice, the level stays; charging blind; off after it: not known; seen for a moment; nothing after
            Eq("-1 50(50-60)* 50(50-50) 50(50-50) -1c* -1 90(90-90)* -1", string.Join(" ", Array.ConvertAll(HistoryChart.Bars(s, e),
                b => b.Last + (b.Last < 0 ? "" : "(" + b.Low + "-" + b.High + ")") + (b.Charging ? "c" : "") + (b.Seen ? "*" : ""))), "bars");
        }

        static void T_Chart_EdgesAndLayout()
        {
            var now = new DateTime(2026, 12, 26, 21, 40, 0);
            Eq(new DateTime(2026, 12, 25, 22, 0, 0), HistoryChart.Edges(0, now)[0], "24 hours"); Eq(new DateTime(2026, 12, 26, 22, 0, 0), HistoryChart.Edges(0, now)[24], "to the end of this hour");
            Eq(new DateTime(2026, 12, 20), HistoryChart.Edges(1, now)[0], "7 days"); Eq(new DateTime(2026, 11, 27), HistoryChart.Edges(2, now)[0], "30 days"); Eq(new DateTime(2026, 12, 27), HistoryChart.Edges(2, now)[30], "to midnight");
            foreach (float k in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f, 3f })
                for (int r = 0; r < 3; r++)
                {
                    var plot = new System.Drawing.Rectangle(10, 0, (int)(268 * k), 90); var at = new ChartData(new List<Span>(), r, 15, now).Layout(plot, k);
                    for (int i = 1; i < at.Length; i++) True(at[i].X > at[i - 1].Right, "bars apart " + k + " " + r);
                    True(at[0].X == plot.X && Math.Abs(at[at.Length - 1].Right - plot.Right) <= 1, "over the whole width " + k + " " + r + " " + at[at.Length - 1].Right + "/" + plot.Right);
                }
        }

        static void T_History_TrackNotesOffAndHourlyUse()
        {
            var h = new History(true);
            var d = Dev("h", 40, DevState.Ok, false);
            var t = DateTime.Parse("2026-12-24T10:00:00");
            h.Track(new[] { d }, t); h.Track(new[] { d }, t.AddMinutes(10));
            Eq("", h.Kinds("h"), "nothing new to note");
            h.Track(new[] { d }, t.AddMinutes(31));
            Eq("H", h.Kinds("h"), "still in use");
            d.State = DevState.Off;
            h.Track(new[] { d }, t.AddMinutes(32)); h.Track(new[] { d }, t.AddMinutes(33));
            Eq("HO", h.Kinds("h"), "switched off, noted once");
        }

        static void T_History_ABlipBetweenPollsKeepsTheUseBeforeIt()
        {
            var h = new History(true);
            var d = Dev("h", 40, DevState.Ok, false);
            var t = DateTime.Parse("2026-12-24T10:00:00");
            h.Track(new[] { d }, t);
            d.State = DevState.Sleep;   // off and on again before the next poll
            h.Log(d, delegate { d.Level = 40; }, t.AddMinutes(20)); d.State = DevState.Ok;
            Eq("OI", h.Kinds("h"), "the end of use is noted before the new start");
            h.Track(new[] { d }, t.AddMinutes(21));
            Eq("OI", h.Kinds("h"), "and only once");
        }

        static void T_History_PcSleepIsNotUse()
        {
            var h = new History(true);
            var d = Dev("h", 40, DevState.Ok, false);
            var t = DateTime.Parse("2026-12-24T10:00:00");
            h.Track(new[] { d }, t);
            h.Track(new[] { d }, t.AddHours(3.5));   // no poll for hours: the PC was asleep
            Eq("I", h.Kinds("h"), "starts again instead of counting the night");
        }
    }
}
