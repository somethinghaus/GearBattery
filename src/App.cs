// GearBattery: um ícone na tray; o clique abre o popup com a bateria de cada periférico ligado.
// Processo normal em modo utilizador: sem hooks, sem drivers, sem tocar noutros processos (seguro com anti-cheats).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GearBattery
{
    // janela invisível que recebe os avisos de dispositivos ligados/desligados (WM_DEVICECHANGE)
    class MessageWindow : NativeWindow, IDisposable
    {
        readonly Action deviceChange;
        public MessageWindow(Action deviceChange)
        {
            this.deviceChange = deviceChange;
            CreateHandle(new CreateParams { Caption = "GearBattery", ExStyle = 0x80 });
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0219 && deviceChange != null) deviceChange();
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }

    partial class App : ApplicationContext
    {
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
        readonly System.Windows.Forms.Timer remindLater = new System.Windows.Forms.Timer { Interval = 60000 };   // só corre com um lembrete à espera
        internal readonly List<string> sentReminders = new List<string>();
        internal static bool MenuNow;

        public App(bool demo, bool openNow, bool low)
        {
            ui = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(ui);
            Risk.Load();
            Reminder.Load();
            if (!demo) MigrateAutostart();
            // o Windows manda os avisos de dispositivos em rajada: junta-os e procura uma só vez
            var devTimer = new System.Windows.Forms.Timer { Interval = 400 };
            devTimer.Tick += delegate { devTimer.Stop(); mon.RetryOpen(); };
            msg = new MessageWindow(delegate { devTimer.Stop(); devTimer.Start(); });

            tray = new NotifyIcon { Text = AppName };
            menu = BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.MouseUp += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) TogglePopup(); };
            SystemEvents.UserPreferenceChanged += delegate
            {
                ui.Post(delegate { shownState = (LogoState)(-1); var old = menu; menu = BuildMenu(); tray.ContextMenuStrip = menu; if (old != null) old.Dispose(); UpdateUi(); if (popup != null && !popup.IsDisposed) popup.ThemeChanged(); }, null);
            };
            SystemEvents.DisplaySettingsChanged += delegate { ui.Post(delegate { shownState = (LogoState)(-1); UpdateUi(); }, null); };
            mon.Changed = delegate { ui.Post(delegate { UpdateUi(); }, null); };

            if (demo)   // estados falsos para ver o desenho (sem tocar nos dispositivos)
            {
                mon.Logitech.State = DevState.Ok; mon.Logitech.Level = 62;
                mon.Headset.State = DevState.Ok; mon.Headset.Level = 41; mon.Headset.Charging = true;
                if (low) { mon.Logitech.Level = 9; mon.Headset.Charging = false; mon.Headset.Level = 41; }   // --low: rato quase sem bateria
            }
            UpdateUi();
            remindLater.Tick += delegate { TryRemind(); };
            tray.BalloonTipClicked += delegate { if (popup == null || popup.IsDisposed) TogglePopup(); };
            tray.Visible = true;
            ui.Post(delegate { TryRemind(); }, null);
            if (!demo) mon.Start();
            if (UiTestOut != null) { ui.Post(delegate { RunUiTest(); }, null); return; }
            if (openNow) { Popup.StayOpen = true; ui.Post(delegate { TogglePopup(); }, null); }   // --open: abre o popup logo (para rever o desenho)
            if (MenuNow) ui.Post(delegate   // --menu: abre o menu do botão direito e o submenu do alerta (para rever o desenho)
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                menu.Show(new Point(wa.Right - 40, wa.Bottom - 4), ToolStripDropDownDirection.AboveLeft);
                foreach (ToolStripItem it in menu.Items)
                    if (it.Text == Strings.LowBatteryAlert) { ((ToolStripMenuItem)it).Select(); ((ToolStripMenuItem)it).ShowDropDown(); }
            }, null);
        }

        void TogglePopup()
        {
            if (popup != null && !popup.IsDisposed) { popup.Close(); return; }
            if ((DateTime.Now - Popup.LastClosed).TotalMilliseconds < 250) return;   // o clique que o fechou
            popup = Popup.Open(mon, Cursor.Position);
            popup.FormClosed += delegate { popup = null; ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(300); Native.TrimMemory(); }); };
            ThreadPool.QueueUserWorkItem(delegate { mon.QueryAll(); });   // leitura fresca ao abrir
        }

        void UpdateUi()
        {
            LogoState st = Risk.Any(mon.Devices) ? LogoState.Risk : LogoState.Normal;
            bool light = Theme.ReadLight("SystemUsesLightTheme");
            int size = SystemInformation.SmallIconSize.Width;
            if (st != shownState || light != shownLight || size != shownSize)   // só redesenha quando muda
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
            else Native.TrimMemory();   // devolve ao Windows a memória que já não é precisa
        }

        // lembrete para carregar: uma vez por descarga, nunca com um jogo à frente (volta a ver a cada minuto)
        void TryRemind()
        {
            if (!tray.Visible) return;   // o Windows só aceita o aviso depois de o ícone estar na barra
            bool gaming = Reminder.Pending(mon.Devices) && Notify.Gaming();
            foreach (var d in Reminder.Due(mon.Devices, gaming))
            {
                string title = string.Format(Strings.ReminderTitle, d.Model, d.Level);
                sentReminders.Add(title);
                if (UiTestOut == null) Notify.Silent(tray, title, Strings.ReminderText);
            }
            if (Reminder.Pending(mon.Devices)) { if (!remindLater.Enabled) remindLater.Start(); }
            else remindLater.Stop();
        }

        string Tooltip()
        {
            var sb = new System.Text.StringBuilder(AppName);
            foreach (var d in mon.Devices)
                if (d.Connected) sb.Append("\n" + d.Model + " " + d.Level + "%");
            string s = sb.ToString();
            return s.Length > 63 ? s.Substring(0, 63) : s;   // limite do NotifyIcon
        }

        ContextMenuStrip BuildMenu()
        {
            Theme t = Theme.Current();
            var r = new MenuRenderer(t);
            var m = new ContextMenuStrip();
            MenuStyle.Apply(m, r);
            Action<ToolStripMenuItem> sub = delegate (ToolStripMenuItem it)
            {
                MenuStyle.Apply((ToolStripDropDownMenu)it.DropDown, r);
                it.DropDownOpened += delegate { Native.RoundAndTint(it.DropDown.Handle, t.Dark, t.Stroke); };
            };

            var open = MenuStyle.Item(Strings.Open);
            open.Font = MenuStyle.Font(true);
            open.Click += delegate { if (popup == null || popup.IsDisposed) TogglePopup(); };

            var auto = MenuStyle.Item(Strings.StartWithWindows);
            auto.Click += delegate { ToggleAutostart(); };

            var low = MenuStyle.Item(Strings.LowBatteryAlert);
            sub(low);
            foreach (int pct in Risk.Choices)
            {
                int p = pct;
                var it = MenuStyle.Item(string.Format(Strings.Below, p));
                it.Tag = p;
                it.Click += delegate { Risk.Save(p); UpdateUi(); };
                low.DropDownItems.Add(it);
            }
            low.DropDownItems.Add(new ToolStripSeparator());
            var remind = MenuStyle.Item(Strings.RemindMe);
            remind.Click += delegate { Reminder.Save(!Reminder.Enabled); UpdateUi(); };
            low.DropDownItems.Add(remind);
            low.DropDownOpening += delegate
            {
                foreach (ToolStripItem it in low.DropDownItems)
                {
                    var mi = it as ToolStripMenuItem;
                    if (mi == null) continue;
                    if (mi.Tag is int) mi.Checked = (int)mi.Tag == Risk.Threshold;
                    else mi.Checked = Reminder.Enabled;
                }
            };

            // fotos dos periféricos: um submenu por dispositivo ligado, com "Escolher imagem…" e "Ícone padrão"
            var pics = MenuStyle.Item(Strings.DevicePictures);
            sub(pics);
            pics.DropDownItems.Add(MenuStyle.Item("-"));   // o menu só mostra a seta se tiver um item
            pics.DropDownOpening += delegate
            {
                pics.DropDownItems.Clear();
                foreach (var d in mon.Devices)
                {
                    if (!d.Connected) continue;
                    var dev = d;
                    var item = MenuStyle.Item(dev.Model);
                    sub(item);
                    var choose = MenuStyle.Item(Strings.ChoosePicture);
                    choose.Click += delegate { ChoosePicture(dev); };
                    var def = MenuStyle.Item(Strings.DefaultIcon);
                    def.Enabled = DeviceImages.HasCustom(dev.Key);
                    def.Click += delegate { DeviceImages.RemoveCustom(dev.Key); UpdateUi(); };
                    item.DropDownItems.Add(choose);
                    item.DropDownItems.Add(def);
                    pics.DropDownItems.Add(item);
                }
                if (pics.DropDownItems.Count == 0) { var none = MenuStyle.Item(Strings.NoDevicesYet); none.Enabled = false; pics.DropDownItems.Add(none); }
            };

            var quit = MenuStyle.Item(Strings.Quit);
            quit.Click += delegate { tray.Visible = false; Application.Exit(); };

            m.Items.Add(open);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(auto);
            m.Items.Add(low);
            m.Items.Add(pics);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(quit);
            m.Opening += delegate { auto.Checked = AutostartEnabled(); };
            m.Opened += delegate { Native.RoundAndTint(m.Handle, t.Dark, t.Stroke); };
            m.Closed += delegate { Native.TrimMemory(); };
            return m;
        }

        void ChoosePicture(Device d)
        {
            using (var dlg = new OpenFileDialog { Filter = Strings.PictureFilter, Title = Strings.ChoosePicture.TrimEnd('…') + " — " + d.Model })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                string err = DeviceImages.Import(d.Key, dlg.FileName);
                if (err != null) MessageBox.Show(err, Strings.PictureFailed, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                UpdateUi();
            }
        }

        // uma vez: a v1 (BatteryTray) arrancava com o Windows; passa a arrancar o GearBattery no lugar dela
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
            if (args.Length > 1 && args[0] == "--icons") { Logo.WriteSheet(args[1]); return; }        // ícones da tray em PNG
            if (args.Length > 2 && args[0] == "--import")   // --import <chave> <imagem>: o mesmo que o menu "Device pictures"
            { string err = DeviceImages.Import(args[1], args[2]); if (err != null) Console.Error.WriteLine(err); return; }
            if (args.Length > 1 && args[0] == "--preview") { Preview.Popups(args[1]); return; }      // popups em PNG
            if (args.Length > 1 && args[0] == "--check")   // diagnóstico: escreve o estado num ficheiro
            {
                var m = new Monitor(); m.History.ReadOnly = true; m.Start();
                Thread.Sleep(3500);
                var sb = new System.Text.StringBuilder();
                foreach (var d in m.Devices)
                    sb.Append(d.Model + ": " + d.State + " " + d.Level + "% charging=" + d.Charging + " full=" + d.Full + "\r\n");
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }
            if (args.Length > 1 && args[0] == "--uitest") { UiTestOut = args[1]; args = new[] { "--demo" }; }
            bool created;
            using (var mutex = new Mutex(true, @"Local\GearBattery", out created))
            {
                if (!created) return;
                try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
                catch { try { Native.SetProcessDPIAware(); } catch { } }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // Erros na thread da UI: regista e continua (sem diálogo); noutras threads: regista antes de fechar.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log("UI error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("fatal error: " + e.ExceptionObject);
                Application.ApplicationExit += delegate { Log("exit"); };
                Log("start");
                MenuNow = Array.IndexOf(args, "--menu") >= 0;
                Application.Run(new App(Array.IndexOf(args, "--demo") >= 0, Array.IndexOf(args, "--open") >= 0, Array.IndexOf(args, "--low") >= 0));
            }
        }

        // Registo mínimo em %LOCALAPPDATA%\GearBattery\log.txt (só arranque, saída e erros; corta a 64 KB).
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

    // ------------------------------------------------------------------ Pré-visualização (para rever o desenho)
    static class Preview
    {
        static Device D(string key, string model, DeviceKind k, int lvl, bool chg, bool full)
        {
            return new Device { Key = key, Model = model, Kind = k, State = DevState.Ok, Level = lvl, Charging = chg, Full = full };
        }

        // todos os estados do popup, para rever o UI/UX de uma vez
        public static void Popups(string dir)
        {
            Func<Device, string> est = delegate (Device d)
            {
                if (d.Key == "learn") return null;
                return d.Charging ? "full in ~1 h 10" : d.Level < 15 ? "~40 min left" : "~14 h left";
            };
            var scen = new Dictionary<string, List<Device>>
            {
                { "1_normal", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 62, false, false), D("mchose-v9", "MCHOSE V9 PRO", DeviceKind.Headset, 41, true, false) } },
                { "2_low", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 9, false, false), D("mchose-v9", "MCHOSE V9 PRO", DeviceKind.Headset, 41, false, false) } },
                { "3_lowcharging", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 9, true, false), D("mchose-v9", "MCHOSE V9 PRO", DeviceKind.Headset, 12, false, false) } },
                { "4_full", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 100, true, true), D("learn", "MCHOSE V9 PRO", DeviceKind.Headset, 77, false, false) } },
                { "5_one", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 54, false, false) } },
                { "6_many", new List<Device> { D("lg-sl2", "PRO X SUPERLIGHT 2", DeviceKind.Mouse, 62, false, false), D("mchose-v9", "MCHOSE V9 PRO", DeviceKind.Headset, 41, true, false),
                                               D("kb", "Wireless Mechanical Keyboard Ultra Long Name", DeviceKind.Keyboard, 3, false, false), D("aula", "AULA X5 Ultra", DeviceKind.Mouse, 100, false, false) } },
                { "7_empty", new List<Device>() },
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
            using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb))   // texto ClearType precisa de fundo opaco
            using (var g = Graphics.FromImage(bmp))
            {
                Popup.Draw(g, k, th, rows, w);
                bmp.Save(System.IO.Path.Combine(dir, name));
            }
        }
    }
}
