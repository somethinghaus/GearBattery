// GearBattery: a tray icon; clicking it opens a popup with the battery of each connected peripheral.
// Normal user-mode process: no hooks, no drivers, no touching other processes (safe with anti-cheats).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GearBattery
{
    // hidden window that receives device arrival/removal notices (WM_DEVICECHANGE)
    class MessageWindow : NativeWindow, IDisposable
    {
        readonly Action deviceChange;
        public Action HotkeyPressed;
        public MessageWindow(Action deviceChange)
        {
            this.deviceChange = deviceChange;
            CreateHandle(new CreateParams { Caption = "GearBattery", ExStyle = 0x80 });
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0219 && deviceChange != null) deviceChange();
            if (m.Msg == Hotkey.WM_HOTKEY && HotkeyPressed != null) HotkeyPressed();
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }

    partial class App : ApplicationContext
    {
        public const string Version = "2.0.0";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppName = "GearBattery";
        readonly Monitor mon = new Monitor();
        readonly NotifyIcon tray;
        readonly MessageWindow msg;
        readonly SynchronizationContext ui;
        Popup popup;
        ContextMenuStrip menu;
        LogoState shownState = (LogoState)(-1);
        bool shownLight;
        int shownSize;
        internal static string UiTestOut;   // dev builds only (--uitest)
        readonly System.Windows.Forms.Timer remindLater = new System.Windows.Forms.Timer { Interval = 60000 };   // only runs while a reminder is pending
        internal readonly List<string> sentReminders = new List<string>();
        internal static bool MenuNow, SettingsNow;

        public App(bool demo, bool openNow, bool low)
        {
            ui = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(ui);
            Risk.Load();
            Reminder.Load();
            Prefs.Load();
            Lang.Apply(Prefs.Language);
            if (!demo) MigrateAutostart();
            // Windows sends device notices in bursts: coalesce them and scan once
            var devTimer = new System.Windows.Forms.Timer { Interval = 400 };
            devTimer.Tick += delegate { devTimer.Stop(); mon.RetryOpen(); };
            msg = new MessageWindow(delegate { devTimer.Stop(); devTimer.Start(); });

            tray = new NotifyIcon { Text = AppName };
            menu = BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.MouseUp += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) TogglePopup(); };
            SystemEvents.UserPreferenceChanged += delegate
            {
                ui.Post(delegate { ApplyTheme(); }, null);
            };
            SystemEvents.DisplaySettingsChanged += delegate { ui.Post(delegate { shownState = (LogoState)(-1); UpdateUi(); }, null); };
            mon.Changed = delegate { ui.Post(delegate { UpdateUi(); }, null); };

            if (demo)   // fake states to review the design (without touching the devices)
            {
                mon.Logitech.State = DevState.Ok; mon.Logitech.Level = 62;
                mon.Headset.State = DevState.Ok; mon.Headset.Level = 41; mon.Headset.Charging = true;
                if (low) { mon.Logitech.Level = 9; mon.Headset.Charging = false; mon.Headset.Level = 41; }   // --low: mouse almost out of battery
            }
            UpdateUi();
            remindLater.Tick += delegate { TryRemind(); };
            Popup.SettingsRequested = delegate { OpenSettings(); };
            Popup.ReportRequested = delegate (string key) { ReportDevice(key); };
            msg.HotkeyPressed = delegate { TogglePopupFromKeyboard(); };
            if (!demo && Prefs.Hotkey != Keys.None && !Hotkey.Register(msg.Handle, Prefs.Hotkey))
                Log("shortcut " + Hotkey.Text(Prefs.Hotkey) + " is used by another app");
            tray.BalloonTipClicked += delegate { if (popup == null || popup.IsDisposed) TogglePopup(); };
            tray.Visible = true;
            ui.Post(delegate { TryRemind(); }, null);
            if (!demo) mon.Start();
#if DEVTOOLS
            if (UiTestOut != null) { ui.Post(delegate { RunUiTest(); }, null); return; }
#endif
            if (openNow) { Popup.StayOpen = true; ui.Post(delegate { TogglePopup(); }, null); }   // --open: open the popup right away (to review the design)
            if (MenuNow) ui.Post(delegate   // --menu: open the right-click menu (to review the design)
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                menu.Show(new Point(wa.Right - 40, wa.Bottom - 4), ToolStripDropDownDirection.AboveLeft);
            }, null);
            if (SettingsNow) ui.Post(delegate
            {
                OpenSettings();
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--end") >= 0) SettingsWindow.Current.ScrollTo(int.MaxValue);   // --end: show the bottom of the page
            }, null);   // --settings: open the settings
        }

        // from the hotkey: open next to the notification area of the primary screen (the mouse may be elsewhere)
        internal void TogglePopupFromKeyboard()
        {
            if (popup != null && !popup.IsDisposed) { popup.Close(); return; }
            var wa = Screen.PrimaryScreen.WorkingArea;
            popup = Popup.Open(mon, new Point(wa.Right, wa.Bottom));
            popup.FormClosed += delegate { popup = null; ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(300); Native.TrimMemory(); }); };
            ThreadPool.QueueUserWorkItem(delegate { mon.QueryAll(); });
        }

        void TogglePopup()
        {
            if (popup != null && !popup.IsDisposed) { popup.Close(); return; }
            if ((DateTime.Now - Popup.LastClosed).TotalMilliseconds < 250) return;   // the click that closed it
            popup = Popup.Open(mon, Cursor.Position);
            popup.FormClosed += delegate { popup = null; ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(300); Native.TrimMemory(); }); };
            ThreadPool.QueueUserWorkItem(delegate { mon.QueryAll(); });   // fresh reading on open
        }

        void UpdateUi()
        {
            LogoState st = Risk.Any(mon.Devices) ? LogoState.Risk : LogoState.Normal;
            bool light = Theme.ReadLight("SystemUsesLightTheme");
            int size = SystemInformation.SmallIconSize.Width;
            if (st != shownState || light != shownLight || size != shownSize)   // only redraw when something changed
            {
                using (var bmp = Logo.Render(size, st, light))
                {
                    Icon old = tray.Icon;
                    tray.Icon = Logo.ToIcon(bmp);
                    if (old != null) old.Dispose();
                }
                shownState = st; shownLight = light; shownSize = size;
            }
            tray.Text = Tooltip();
            TryRemind();
            if (popup != null && !popup.IsDisposed) popup.Refresh2();
            else Native.TrimMemory();   // give memory that is no longer needed back to Windows
        }

        // charge reminder: once per discharge, never with a game in the foreground (rechecked every minute)
        void TryRemind()
        {
            if (!tray.Visible) return;   // Windows only accepts the notification once the icon is in the tray
            bool gaming = Reminder.Pending(mon.Devices) && Notify.Gaming();
            foreach (var d in Reminder.Due(mon.Devices, gaming))
            {
                string title = string.Format(Strings.ReminderTitle, Prefs.DisplayName(d), d.Level);
                sentReminders.Add(title);
                if (UiTestOut == null) Notify.Silent(tray, title, Strings.ReminderText);
            }
            foreach (var d in Reminder.FullDue(mon.Devices, gaming))
            {
                string title = string.Format(Strings.FullTitle, Prefs.DisplayName(d));
                sentReminders.Add(title);
                if (UiTestOut == null) Notify.Silent(tray, title, Strings.FullText);
            }
            if (Reminder.Pending(mon.Devices)) { if (!remindLater.Enabled) remindLater.Start(); }
            else remindLater.Stop();
        }

        // a "not supported yet" device: its IDs go on the clipboard and into a pre-filled GitHub issue the user can send
        void ReportDevice(string key)
        {
            var d = mon.UnsupportedDevice(key);
            if (d == null) return;
            try { Clipboard.SetText(Generic.ReportText(d)); } catch { }
            try { System.Diagnostics.Process.Start(Generic.ReportUrl(d)); } catch { }
        }

        string Tooltip()
        {
            var sb = new System.Text.StringBuilder(AppName);
            foreach (var d in mon.Devices)
                if (Prefs.Visible(d) && !d.Unsupported) sb.Append("\n" + Prefs.DisplayName(d) + " " + d.Level + "%");
            string s = sb.ToString();
            return s.Length > 63 ? s.Substring(0, 63) : s;   // NotifyIcon limit
        }

        ContextMenuStrip BuildMenu()
        {
            Theme t = Theme.Current();
            var m = new ContextMenuStrip();
            MenuStyle.Apply(m, new MenuRenderer(t));
            m.ShowCheckMargin = false;
            var open = MenuStyle.Item(Strings.Open);
            open.Font = MenuStyle.Font(true);
            open.Click += delegate { if (popup == null || popup.IsDisposed) TogglePopup(); };
            var settings = MenuStyle.Item(Strings.SettingsMenu);
            settings.Click += delegate { OpenSettings(); };
            var quit = MenuStyle.Item(Strings.Quit);
            quit.Click += delegate { tray.Visible = false; Application.Exit(); };
            foreach (ToolStripMenuItem it in new[] { open, settings, quit }) it.Padding = new Padding(4, 7, 16, 7);
            m.Items.Add(open);
            m.Items.Add(settings);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(quit);
            m.Opened += delegate { Native.RoundAndTint(m.Handle, t.Dark, t.Stroke); };
            m.Closed += delegate { Native.TrimMemory(); };
            return m;
        }

        internal void OpenSettings()
        {
            SettingsWindow.Show(new SettingsHost
            {
                Devices = delegate { return mon.Devices; },
                AutostartOn = AutostartEnabled,
                ToggleAutostart = ToggleAutostart,
                Changed = delegate { UpdateUi(); if (popup != null && !popup.IsDisposed) popup.Refresh2(); },
                ThemeChanged = ApplyTheme,
                ChoosePicture = ChoosePicture,
                SetHotkey = delegate (Keys k)
                {
                    if (!Hotkey.Register(msg.Handle, k)) { Hotkey.Register(msg.Handle, Prefs.Hotkey); return false; }
                    Prefs.Hotkey = k; Prefs.Save(); return true;
                },
                PauseHotkey = delegate (bool pause) { if (pause) Hotkey.Unregister(msg.Handle); else Hotkey.Register(msg.Handle, Prefs.Hotkey); },
                Icon = tray.Icon
            });
        }

        // the theme changed (in Windows or in the settings): rebuild the menu, the icon and the popup
        void ApplyTheme()
        {
            shownState = (LogoState)(-1);
            var old = menu; menu = BuildMenu(); tray.ContextMenuStrip = menu; if (old != null) old.Dispose();
            UpdateUi();
            if (popup != null && !popup.IsDisposed) popup.ThemeChanged();
        }

        void ChoosePicture(Device d)
        {
            using (var dlg = new OpenFileDialog { Filter = Strings.PictureFilter.Replace("|", "") + "|*.png;*.jpg;*.jpeg;*.bmp", Title = Strings.ChoosePicture.TrimEnd('…') + " — " + d.Model })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                string err = DeviceImages.Import(d.Key, dlg.FileName);
                if (err != null) MessageBox.Show(err, Strings.PictureFailed, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                UpdateUi();
            }
        }

        // one-time: v1 (BatteryTray) started with Windows; start GearBattery in its place instead
        static void MigrateAutostart()
        {
            try
            {
                bool had = false;
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (k != null && k.GetValue("BatteryTray") != null) { k.DeleteValue("BatteryTray"); had = true; }
                string lnk = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "BatteryTray.lnk");
                if (System.IO.File.Exists(lnk)) { System.IO.File.Delete(lnk); had = true; }
                if (had && !AutostartEnabled()) ToggleAutostart();
                if (had) Log("autostart moved from BatteryTray to GearBattery");
            }
            catch (Exception e) { Log("autostart migration failed: " + e.Message); }
        }

        static bool AutostartEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(AppName) != null;
        }

        static void ToggleAutostart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k.GetValue(AppName) != null) k.DeleteValue(AppName);
                else k.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tray.Visible = false; tray.Dispose(); msg.Dispose();
            }
            base.Dispose(disposing);
        }

        [STAThread]
        static void Main(string[] args)
        {
#if DEVTOOLS
            if (args.Length > 1 && args[0] == "--readme") { ReadmeShots.Write(args[1]); return; }
#endif
            if (args.Length > 1 && args[0] == "--icons") { Logo.WriteSheet(args[1]); return; }        // tray icons as PNG
            if (args.Length > 2 && args[0] == "--import")   // --import <key> <image>: same as the "Device pictures" menu
            { string err = DeviceImages.Import(args[1], args[2]); if (err != null) Console.Error.WriteLine(err); return; }
            if (args.Length > 1 && args[0] == "--preview") { Preview.Popups(args[1]); return; }      // popups as PNG
#if DEVTOOLS
            if (args.Length > 1 && args[0] == "--langcheck") { Environment.ExitCode = LangCheck.Run(args[1]); return; }   // all languages
#endif
#if DEVTOOLS
            if (args.Length > 1 && args[0] == "--leak")   // diagnostics: handles after many polls, before and after a GC
            {
                var m = new Monitor(); m.History.ReadOnly = true; m.Start(); Thread.Sleep(3000);
                var p = System.Diagnostics.Process.GetCurrentProcess();
                var sb = new System.Text.StringBuilder();
                for (int round = 0; round < 4; round++)
                {
                    int every = args.Length > 2 ? int.Parse(args[2]) : 1500;
                    for (int i = 0; i < (every > 5000 ? 2 : 10); i++) { m.QueryAll(); Thread.Sleep(every); }
                    p.Refresh(); int before = p.HandleCount;
                    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                    p.Refresh(); sb.AppendFormat("round {0}: {1} handles, {2} after GC\r\n", round + 1, before, p.HandleCount);
                }
                System.IO.File.WriteAllText(args[1], sb.ToString());
                Environment.Exit(0);
            }
            if (args.Length > 1 && args[0] == "--hidlist")   // diagnostics: every USB HID device the generic reader sees
            {
                var sb = new System.Text.StringBuilder();
                foreach (var d in HidScan.All())
                {
                    sb.AppendFormat("{0:X4}:{1:X4} \"{2}\" wireless={3} claimed={4} power={5}\r\n", d.Vid, d.Pid, d.Product, Generic.LooksWireless(d.Product), Monitor.IsClaimed(d), Generic.IsPowerDevice(d));
                    foreach (var c in d.Cols)
                    {
                        sb.AppendFormat("   mi={0} page={1:X4} usage={2:X4} in={3} out={4} feat={5}\r\n", c.Mi, c.Page, c.Usage, c.InLen, c.OutLen, c.FeatLen);
                        foreach (var bc in c.Battery) sb.AppendFormat("      battery {0:X4}/{1:X4} type={2} id={3} {4}..{5} value={6}\r\n", bc.Page, bc.Usage, bc.Type, bc.Report, bc.Min, bc.Max, HidScan.ReadValue(c, bc));
                    }
                }
                foreach (var b in HidScan.Bluetooth()) sb.AppendFormat("BT \"{0}\" {1}% connected={2}\r\n", b.Name, b.Level, b.Connected);
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }
#endif
            if (args.Length > 1 && args[0] == "--check")   // diagnostics: write the state to a file
            {
                var m = new Monitor(); m.History.ReadOnly = true; m.Start();
                Thread.Sleep(3500);
                var sb = new System.Text.StringBuilder();
                foreach (var d in m.Devices)
                    sb.Append(d.Model + ": " + d.State + " " + d.Level + "% charging=" + d.Charging + " full=" + d.Full + "\r\n");
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }
#if DEVTOOLS
            if (args.Length > 1 && args[0] == "--uitest") { UiTestOut = args[1]; args = new[] { "--demo" }; }
#endif
            bool created;
            using (var mutex = new Mutex(true, @"Local\GearBattery", out created))
            {
                if (!created) return;
                try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
                catch { try { Native.SetProcessDPIAware(); } catch { } }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // Errors on the UI thread: log and continue (no dialog); on other threads: log before closing.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log("UI error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("fatal error: " + e.ExceptionObject);
                Application.ApplicationExit += delegate { Log("exit"); };
                Log("start");
                MenuNow = Array.IndexOf(args, "--menu") >= 0;
                SettingsNow = Array.IndexOf(args, "--settings") >= 0;
                Application.Run(new App(Array.IndexOf(args, "--demo") >= 0, Array.IndexOf(args, "--open") >= 0, Array.IndexOf(args, "--low") >= 0));
            }
        }

        // Minimal log in %LOCALAPPDATA%\GearBattery\log.txt (startup, exit and errors only; truncated at 64 KB).
        public static void Log(string msg)
        {
            try
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearBattery");
                System.IO.Directory.CreateDirectory(dir);
                string f = System.IO.Path.Combine(dir, "log.txt");
                if (System.IO.File.Exists(f) && new System.IO.FileInfo(f).Length > 65536) System.IO.File.Delete(f);
                System.IO.File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n");
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Preview (to review the design)
    static class Preview
    {
        static Device D(string key, string model, DeviceKind k, int lvl, bool chg, bool full)
        {
            return new Device { Key = key, Model = model, Kind = k, State = DevState.Ok, Level = lvl, Charging = chg, Full = full };
        }

        // all popup states, to review the UI/UX at once
        public static void Popups(string dir)
        {
            Func<Device, string> est = delegate (Device d)
            {
                if (d.Key == "learn") return null;
                return d.Charging ? string.Format(Strings.FullIn, History.Fmt(1.17)) : string.Format(Strings.Left, History.Fmt(d.Level < 15 ? 0.66 : 14));
            };
            // the wireless gear most used by CS2 and VALORANT pros (prosettings.net, December 2026)
            var scen = new Dictionary<string, List<Device>>
            {
                { "1_normal", new List<Device> { D("m1", "PRO X2 SUPERSTRIKE", DeviceKind.Mouse, 62, false, false), D("h1", "PRO X 2 LIGHTSPEED", DeviceKind.Headset, 41, true, false) } },
                { "2_low", new List<Device> { D("m1", "PRO X2 SUPERSTRIKE", DeviceKind.Mouse, 9, false, false), D("h2", "BlackShark V3 Pro", DeviceKind.Headset, 41, false, false) } },
                { "3_lowcharging", new List<Device> { D("m1", "PRO X2 SUPERSTRIKE", DeviceKind.Mouse, 9, true, false), D("h3", "Arctis Nova Pro Wireless", DeviceKind.Headset, 12, false, false) } },
                { "4_full", new List<Device> { D("m2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 100, true, true), D("learn", "PRO X 2 LIGHTSPEED", DeviceKind.Headset, 77, false, false) } },
                { "5_one", new List<Device> { D("m3", "ZOWIE EC2-DW", DeviceKind.Mouse, 54, false, false) } },
                { "6_many", new List<Device> { D("m1", "PRO X2 SUPERSTRIKE", DeviceKind.Mouse, 62, false, false), D("h2", "BlackShark V3 Pro", DeviceKind.Headset, 41, true, false),
                                               D("k1", "PRO X TKL LIGHTSPEED", DeviceKind.Keyboard, 3, false, false), D("m3", "ZOWIE EC2-DW", DeviceKind.Mouse, 100, false, false) } },
                { "7_empty", new List<Device>() },
                { "8_unsupported", new List<Device> { D("m2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 62, false, false), new Device { Key = "gen-x", Model = "Kone XP Air Dongle", Kind = DeviceKind.Mouse, State = DevState.Ok, Unsupported = true } } },
            };
            foreach (var sc in scen)
                foreach (bool dark in new[] { true, false })
                    Save(dir, sc.Key + "_" + (dark ? "dark" : "light") + "_100.png", 1f, Theme.Make(dark), Rows.Build(sc.Value, est));
            foreach (float k in new[] { 1.25f, 1.5f, 2f })
                Save(dir, "1_normal_dark_" + (k * 100) + ".png", k, Theme.Make(true), Rows.Build(scen["6_many"], est));
        }

        static void Save(string dir, string name, float k, Theme th, List<Row> rows)
        {
            int w = (int)(Popup.W * k), h = (int)(Popup.HeightDip(rows.Count) * k);
            using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb))   // ClearType text needs an opaque background
            using (var g = Graphics.FromImage(bmp))
            {
                Popup.Draw(g, k, th, rows, w);
                Popup.DrawGear(g, k, th, w, false);
                bmp.Save(System.IO.Path.Combine(dir, name));
            }
        }
    }
}
