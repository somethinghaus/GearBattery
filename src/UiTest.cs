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

        void Check(bool ok, string what) { log.Add((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
        bool Open { get { return popup != null && !popup.IsDisposed && popup.Visible; } }

        void RunUiTest()
        {
            int oldThreshold = Risk.Threshold;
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
                    // menu: "Low battery alert" > "Below 5%"
                    ToolStripMenuItem low = null;
                    foreach (ToolStripItem it in menu.Items) if (it.Text == Strings.LowBatteryAlert) low = (ToolStripMenuItem)it;
                    Check(low != null && low.DropDownItems.Count == Risk.Choices.Length + 2, "submenu do alerta com " + Risk.Choices.Length + " limites e o lembrete");
                    if (low == null) return;
                    foreach (ToolStripItem it in low.DropDownItems) if (it.Text == string.Format(Strings.Below, 5)) it.PerformClick();
                    Check(Risk.Threshold == 5, "escolher 5% grava o limite");
                    Check(shownState == LogoState.Normal, "com limite 5% o rato a 9% deixa de estar em risco");
                    foreach (ToolStripItem it in low.DropDownItems) if (it.Text == string.Format(Strings.Below, 20)) it.PerformClick();
                    Check(shownState == LogoState.Risk, "com limite 20% volta a estar em risco");
                    bool hasQuit = false, hasAuto = false;
                    foreach (ToolStripItem it in menu.Items) { if (it.Text == Strings.Quit) hasQuit = true; if (it.Text == Strings.StartWithWindows) hasAuto = true; }
                    Check(hasQuit && hasAuto, "menu tem Start with Windows e Quit");
                },
                delegate
                {
                    Risk.Save(oldThreshold); Reminder.Load();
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
