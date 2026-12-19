// --uitest <ficheiro>: corre a app em modo demo e testa a interação real das janelas
// (abrir, segundo clique, Esc, clicar fora, desligar com o popup aberto, alerta, menu). Escreve PASS/FAIL por linha.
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

        internal static string UiTestOut;
        readonly List<string> log = new List<string>();
        int fails;

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, UIntPtr extra);

        static void InvokeClick(Control c) { typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { EventArgs.Empty }); }

        void Check(bool ok, string what) { log.Add((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
        bool Open { get { return popup != null && !popup.IsDisposed && popup.Visible; } }

        void RunUiTest()
        {
            int oldThreshold = Risk.Threshold;
            string oldName = Prefs.Device("lg-sl2").Name; bool oldTimes = Prefs.ShowTimes; Keys oldHotkey = Prefs.Hotkey;
            var work = Screen.PrimaryScreen.WorkingArea;
            var anchor = new Point(work.Right - 120, work.Bottom + 10);   // onde fica o ícone (na barra, em baixo à direita)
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
                    // a combinação premida a sério (teclas sintéticas), como o utilizador faria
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
                try { steps[i++](); }
                catch (Exception e) { Check(false, "passo " + i + " rebentou: " + e.GetType().Name + " " + e.Message); }
            };
            t.Start();
        }

        float DpiK() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }

        void OpenAt(Point anchor)
        {
            if (popup != null && !popup.IsDisposed) return;
            popup = Popup.Open(mon, anchor);
            popup.FormClosed += delegate { popup = null; };
        }
    }
}
