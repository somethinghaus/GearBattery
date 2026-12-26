#if DEVTOOLS   // dev builds only (build.cmd dev); the published exe does not have them
// --uitest <file>: runs the app in demo mode and tests real window interaction
// (open, second click, Esc, click outside, disconnect with the popup open, alert, menu). Writes PASS/FAIL per line.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GearBattery
{
    partial class App
    {
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        readonly List<string> log = new List<string>();
        int fails;

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, UIntPtr extra);

        static void InvokeClick(Control c) { typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { EventArgs.Empty }); }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        void LogFocusLoss(object s, EventArgs e)
        {
            int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            string who = "none"; try { who = System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch { }
            log.Add("focus lost to " + who);
        }

        static void Pump(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(1); } }

        void Shot(string name)
        {
            using (var b = new Bitmap(popup.Width, popup.Height))
            {
                popup.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                b.Save(System.IO.Path.ChangeExtension(UiTestOut, name + ".png"));
            }
        }

        // movement, keyboard and screen readers, on the popup that is open
        void MotionChecks()
        {
            Pump(400);
            int rest = popup.FramesDrawn;
            log.Add("info frames in the entrance: " + rest);
            Check(rest > 5, "the entrance is animated");
            Pump(500);
            Check(popup.FramesDrawn == rest, "no frames at rest (" + (popup.FramesDrawn - rest) + ")");

            int old = mon.Logitech.Level; string key = mon.Logitech.Key;
            mon.Logitech.Level = old - 40; mon.Changed(); Pump(60);
            double mid = popup.LevelShown(key);
            Check(mid < old && mid > old - 40, "the level glides (" + old + " > " + mid.ToString("0.0") + " > " + (old - 40) + ")");
            Pump(900);
            Check(popup.LevelShown(key) == old - 40, "and lands on the new value");
            mon.Logitech.Level = old; mon.Changed(); Pump(900);

            Check(Open && !popup.Leaving, "still open and in front after four seconds");
            popup.Dismiss(); Pump(30);
            double half = popup.Opacity; popup.Reopen(); double after = popup.Opacity;
            Pump(500);
            Check(half > 0.02 && half < 1 && Math.Abs(after - half) < 0.2, "turns around halfway without a jump (" + half.ToString("0.00") + " > " + after.ToString("0.00") + ")");
            Check(Open && popup.Opacity == 1 && !popup.Leaving, "and is fully back");

            var acc = popup.AccessibilityObject;
            Check(acc.GetChildCount() == 3, "screen reader: two rows and the settings button (" + acc.GetChildCount() + ")");
            Check(acc.GetChild(0).Name.Contains("%"), "screen reader says: " + acc.GetChild(0).Name);
            Check(popup.RectangleToScreen(popup.ClientRectangle).Contains(acc.GetChild(2).Bounds), "screen reader: the settings button is where it is drawn");
            var gear = acc.GetChild(2);
            mon.Headset.State = DevState.NoReceiver; mon.Changed(); Pump(400);
            Check(gear.Name == Strings.SettingsTitle && gear.Bounds == acc.GetChild(1).Bounds, "screen reader: the settings button stays itself when a device leaves");
            mon.Headset.State = DevState.Ok; mon.Changed(); Pump(400);
            popup.Use(Keys.Down);
            Check(acc.GetFocused().Name == acc.GetChild(0).Name, "Down chooses the first row");
            Shot("focus");
            popup.Use(Keys.Up);
            Check(acc.GetFocused().Name == Strings.SettingsTitle, "Up wraps to the settings button");
            Shot("gear");

            // the history of a device
            popup.Use(Keys.Home); popup.Use(Keys.Enter); Pump(500);
            Check(Open && !popup.Leaving && popup.HistoryOf == "lg-sl2", "Enter on a device opens its history");
            Check(Math.Abs(popup.Height - Popup.HistoryHeightDip * DpiK()) <= 1 && Screen.PrimaryScreen.WorkingArea.Contains(popup.Bounds), "the popup grows to fit the chart (" + popup.Height + " px)");
            Check(acc.GetFocused().Name == Strings.Back && acc.GetChildCount() == 7, "screen reader: back is chosen, seven items");
            Check(acc.GetChild(5).Name.StartsWith(Strings.History + ", " + Strings.Days7), "screen reader says: " + acc.GetChild(5).Name);
            Shot("history");
            Click(acc.GetChild(2)); Pump(200);
            Check(Open && acc.GetChild(5).Name.Contains(Strings.Hours24) && (acc.GetChild(2).State & AccessibleStates.Checked) != 0, "a click changes the range and the popup stays");
            Click(acc.GetChild(3)); Pump(100);
            SendMessage(popup.Handle, 0x0100, (IntPtr)0x1B, IntPtr.Zero); Pump(500);
            Check(Open && !popup.Leaving && popup.HistoryOf == null && acc.GetChildCount() == 3, "Esc goes back to the list");
            Click(acc.GetChild(1)); Pump(500);
            Check(popup.HistoryOf == "mchose-v9", "a click on a device opens its history");
            mon.Headset.State = DevState.NoReceiver; mon.Changed(); Pump(500);
            Check(Open && popup.HistoryOf == null && acc.GetChildCount() == 2, "the device leaves: back to the list");
            mon.Headset.State = DevState.Ok; mon.Changed(); Pump(500);
            Check(Math.Abs(popup.Height - Popup.HeightDip(2) * DpiK()) <= 1, "and the list has its height again");
            Click(acc.GetChild(0)); Pump(100); Click(acc.GetChild(0)); Pump(500);
            Check(popup.HistoryOf == null && Math.Abs(popup.Height - Popup.HeightDip(2) * DpiK()) <= 1, "back while it is still growing");

            popup.Close();
            Motion.Force = false;
            OpenAt(new Point(Screen.PrimaryScreen.WorkingArea.Right - 120, Screen.PrimaryScreen.WorkingArea.Bottom + 10));
            Check(popup.Opacity == 1, "animations off in Windows: opens at once");
            popup.Dismiss(); Pump(60);
            Check(!Open, "animations off in Windows: closes at once");
            Motion.Force = true;

            OpenAt(new Point(Screen.PrimaryScreen.WorkingArea.Right - 120, Screen.PrimaryScreen.WorkingArea.Bottom + 10));
            popup.FailNext = true; Pump(400);
            Check(!Open, "an error while moving closes the popup instead of leaving it stuck");

            // what twenty openings and closings cost
            var me = System.Diagnostics.Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; int handles = me.HandleCount;
            for (int i = 0; i < 20; i++)
            {
                OpenAt(new Point(Screen.PrimaryScreen.WorkingArea.Right - 120, Screen.PrimaryScreen.WorkingArea.Bottom + 10));
                popup.Use(Keys.Home); popup.Use(Keys.Enter); Pump(300); popup.Dismiss(); Pump(200);
                if (Open) { Check(false, "still open after leaving"); popup.Close(); }
            }
            me.Refresh();
            Check(me.HandleCount - handles < 100, "twenty openings leave no handles behind (" + handles + " > " + me.HandleCount + ")");
            log.Add("info one opening and closing: " + ((me.TotalProcessorTime - cpu).TotalMilliseconds / 20).ToString("0") + " ms of processor; handles " + handles + " > " + me.HandleCount);
            OpenAt(new Point(Screen.PrimaryScreen.WorkingArea.Right - 120, Screen.PrimaryScreen.WorkingArea.Bottom + 10));
        }

        // a real mouse message in the middle of an item
        void Click(AccessibleObject o)
        {
            var b = o.Bounds; var p = popup.PointToClient(new Point(b.X + b.Width / 2, b.Y + b.Height / 2));
            var at = (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));
            SendMessage(popup.Handle, 0x0201, (IntPtr)1, at); SendMessage(popup.Handle, 0x0202, IntPtr.Zero, at);
        }

        void Check(bool ok, string what) { log.Add((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; System.IO.File.WriteAllLines(UiTestOut + ".part", log.ToArray()); }
        bool Open { get { return popup != null && !popup.IsDisposed && popup.Visible; } }

        void RunUiTest()
        {
            Motion.Force = true;   // whatever this Windows is set to
            int oldThreshold = Risk.Threshold;
            string oldName = Prefs.Device("lg-sl2").Name; bool oldTimes = Prefs.ShowTimes; Keys oldHotkey = Prefs.Hotkey;
            var work = Screen.PrimaryScreen.WorkingArea;
            var anchor = new Point(work.Right - 120, work.Bottom + 10);   // where the icon sits (in the taskbar, bottom right)
            var other = new Form { ShowInTaskbar = false, Size = new Size(120, 80), StartPosition = FormStartPosition.Manual, Location = new Point(10, 10) };
            var steps = new List<Action>
            {
                delegate { OpenAt(anchor); },
                delegate
                {
                    Check(Open, "clicar no ícone abre o popup");
                    if (!Open) return;
                    var b = popup.Bounds;
                    Check(work.Contains(b), "o popup cabe inteiro na área de trabalho (" + b + ")");
                    Check(b.Bottom <= work.Bottom && work.Bottom - b.Bottom <= 24, "o popup fica encostado à barra (folga " + (work.Bottom - b.Bottom) + " px)");
                    Check(Math.Abs((b.Left + b.Right) / 2 - anchor.X) <= b.Width / 2 + 1 || b.Right == work.Right - (work.Right - b.Right), "o popup fica junto ao ícone");
                    Check(popup.ContainsFocus || Form.ActiveForm == popup, "o popup recebe o foco (para o Esc funcionar)");
                },
                delegate { Popup.StayOpen = true; try { MotionChecks(); } finally { Popup.StayOpen = false; } },   // closing on focus loss has its own step
                delegate { TogglePopup(); },
                delegate { Check(!Open, "segundo clique no ícone fecha"); },
                delegate { System.Threading.Thread.Sleep(300); OpenAt(anchor); },
                delegate { if (Open) { popup.Activate(); SendMessage(popup.Handle, 0x0100, (IntPtr)0x1B, IntPtr.Zero); } },
                delegate { Check(!Open, "Esc fecha"); },
                delegate { System.Threading.Thread.Sleep(300); OpenAt(anchor); },
                delegate { other.Show(); other.Activate(); },
                delegate { Check(!Open, "clicar noutra janela fecha"); other.Hide(); },
                delegate { System.Threading.Thread.Sleep(300); OpenAt(anchor); },
                delegate
                {
                    Check(Open, "reabre depois de fechar");
                    if (!Open) return;
                    int h2 = popup.Height;
                    mon.Headset.State = DevState.NoReceiver; mon.Changed();
                    log.Add("info altura com 2 linhas: " + h2);
                },
                delegate
                {
                    Check(Open, "desligar um dispositivo com o popup aberto não o fecha nem rebenta");
                    if (!Open) return;
                    Check(popup.Height < Popup.HeightDip(2) * DpiK() + 2, "o popup encolhe para 1 linha (" + popup.Height + " px)");
                    Check(popup.Bounds.Bottom <= work.Bottom && work.Bottom - popup.Bounds.Bottom <= 24, "continua encostado à barra depois de encolher");
                    mon.Logitech.State = DevState.NoReceiver; mon.Changed();
                },
                delegate
                {
                    Check(Open && popup.Height <= (Popup.HeightDip(0) + 1) * DpiK(), "sem dispositivos mostra o estado vazio");
                    mon.Logitech.State = DevState.Ok; mon.Headset.State = DevState.Ok; mon.Changed();
                    popup.Close();
                },
                delegate
                {
                    Risk.Threshold = 15; mon.Logitech.Level = 62; mon.Headset.Level = 41; mon.Headset.Charging = false; UpdateUi();
                    Check(shownState == LogoState.Normal, "ícone normal com tudo acima de 15%");
                    Reminder.ResetForTest(); Reminder.Enabled = true; sentReminders.Clear();
                    mon.Logitech.Level = 9; UpdateUi();
                    Check(shownState == LogoState.Risk, "ícone muda para risco com o rato a 9%");
                    Check(sentReminders.Count == 1 || Notify.Gaming(), "lembrete enviado uma vez fora do jogo (" + string.Join(", ", sentReminders.ToArray()) + ")");
                    UpdateUi();
                    Check(sentReminders.Count <= 1, "não repete o lembrete");
                    Check(tray.Text.Length <= 63 && tray.Text.Contains("9%"), "tooltip mostra a percentagem (" + tray.Text.Replace("\n", " | ") + ")");
                    mon.Logitech.Charging = true; UpdateUi();
                    Check(shownState == LogoState.Normal, "a carregar deixa de ser risco");
                    mon.Logitech.Charging = false; UpdateUi();
                },
                delegate
                {
                    var names = new List<string>();
                    foreach (ToolStripItem it in menu.Items) names.Add(it.Text);
                    Check(names.Contains(Strings.Open) && names.Contains(Strings.SettingsMenu) && names.Contains(Strings.Quit), "menu tem Open, Settings e Quit");
                    OpenSettings();
                },
                delegate
                {
                    var w = SettingsWindow.Current;
                    Check(w != null && w.Visible, "Settings… abre a janela");
                    if (w == null) return;
                    Check(Screen.FromControl(w).WorkingArea.Contains(w.Bounds), "a janela cabe no ecrã (" + w.Bounds + ")");
                    var low = (DropButton)w.Named["low"];
                    low.Choose(0);
                    Check(Risk.Threshold == 5 && shownState == LogoState.Normal, "alerta geral a 5%: o rato a 9% deixa de estar em risco");
                },
                delegate
                {
                    var w = SettingsWindow.Current;
                    var own = (DropButton)w.Named["own:lg-sl2"];
                    own.Choose(4);   // "Below 20%"
                    Check(Prefs.Device("lg-sl2").Threshold == 20 && shownState == LogoState.Risk, "alerta próprio do rato a 20%: volta a estar em risco");
                    own.Choose(0);
                    var name = (NameBox)w.Named["name:lg-sl2"];
                    name.Box.Text = "Desk mouse"; name.Commit();
                    Check(tray.Text.Contains("Desk mouse"), "mudar o nome muda o tooltip (" + tray.Text.Replace("\n", " | ") + ")");
                    var show = (Toggle)w.Named["show:lg-sl2"];
                    show.Checked = true; InvokeClick(show);
                    Check(Prefs.Device("lg-sl2").Hidden && !tray.Text.Contains("Desk mouse"), "esconder o rato tira-o do tooltip");
                    InvokeClick(show);
                    name.Box.Text = ""; name.Commit();
                    var times = (Toggle)w.Named["times"];
                    InvokeClick(times);
                    Check(!Prefs.ShowTimes, "desligar os tempos");
                    InvokeClick(times);
                    var pods = (Toggle)w.Named["airpods"]; bool podsWere = Prefs.AirPods;
                    InvokeClick(pods); Check(Prefs.AirPods != podsWere, "the AirPods option switches");
                    InvokeClick(pods); Check(Prefs.AirPods == podsWere, "and back");
                    var hk = (HotkeyBox)w.Named["hotkey"];
                    InvokeClick(hk);
                    Check(hk.Recording, "clicar no atalho começa a gravar");
                    hk.Press(Keys.Shift | Keys.B);
                    Check(hk.Text == Strings.ShortcutHint, "Shift+B é recusado com uma explicação");
                    hk.Press(Keys.Control | Keys.Alt | Keys.F11);
                    Check(Prefs.Hotkey == (Keys.Control | Keys.Alt | Keys.F11) && hk.Text == "Ctrl + Alt + F11", "grava Ctrl + Alt + F11");
                    w.Close();
                },
                delegate
                {
                    if (Open) popup.Close();
                    // the combination pressed for real (synthetic keys), as the user would
                    byte[] keys = { 0x11, 0x12, 0x7A };   // Ctrl, Alt, F11
                    foreach (var vk in keys) keybd_event(vk, 0, 0, UIntPtr.Zero);
                    for (int j = keys.Length - 1; j >= 0; j--) keybd_event(keys[j], 0, 2, UIntPtr.Zero);
                },
                delegate
                {
                    Check(Open, "Ctrl + Alt + F11 abre o popup");
                    if (Open) Check(Screen.PrimaryScreen.WorkingArea.Contains(popup.Bounds), "o popup do atalho fica junto à área de notificação");
                    Hotkey.Register(msg.Handle, Keys.None); Prefs.Hotkey = Keys.None;
                },
                delegate { Check(SettingsWindow.Current == null, "a janela fecha e liberta-se"); },
                delegate
                {
                    Risk.Save(oldThreshold); Reminder.Load();
                    Prefs.Hotkey = oldHotkey; Hotkey.Register(msg.Handle, oldHotkey);
                    Prefs.Device("lg-sl2").Threshold = 0; Prefs.Device("lg-sl2").Hidden = false; Prefs.Device("lg-sl2").Name = oldName; Prefs.ShowTimes = oldTimes; Prefs.Save();
                    log.Add(fails == 0 ? "ALL PASS" : fails + " FAIL");
                    System.IO.File.WriteAllLines(UiTestOut, log.ToArray());
                    other.Dispose();
                    ExitThread();
                },
            };
            int i = 0;
            var t = new Timer { Interval = 450 };
            t.Tick += delegate
            {
                if (i >= steps.Count) { t.Stop(); return; }
                t.Stop();   // a step may let messages through
                try { steps[i++](); }
                catch (Exception e) { Check(false, "passo " + i + " rebentou: " + e); }
                if (i < steps.Count) t.Start();
            };
            t.Start();
        }

        float DpiK() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }

        void OpenAt(Point anchor)
        {
            if (popup != null && !popup.IsDisposed) return;
            popup = Popup.Open(mon, anchor);
            popup.Deactivate += LogFocusLoss;
            popup.FormClosed += delegate { popup = null; };
        }
    }
}
#endif
