// Janela de definições ao estilo das Definições do Windows 11: uma página, as mudanças aplicam-se logo.
// Só existe enquanto está aberta (fecha e liberta tudo), para a app continuar leve.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GearBattery
{
    // ligações da janela à app (para não depender da classe App inteira)
    class SettingsHost
    {
        public Func<IEnumerable<Device>> Devices;
        public Func<bool> AutostartOn;
        public Action ToggleAutostart, Changed, ThemeChanged;
        public Action<Device> ChoosePicture;
        public Func<Keys, bool> SetHotkey;
        public Action<bool> PauseHotkey;
        public Icon Icon;
    }

    class SettingsWindow : Form, IMessageFilter
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        public static SettingsWindow Current;
        public const int W = 600;
        readonly SettingsHost host;
        Theme th;
        float k = 1f;
        Panel body;
        int y;
        internal readonly Dictionary<string, Control> Named = new Dictionary<string, Control>();   // para os testes de interface
        internal readonly List<Tile> Tiles = new List<Tile>();

        public static void Show(SettingsHost host)
        {
            if (Current != null && !Current.IsDisposed) { Current.WindowState = FormWindowState.Normal; Current.Activate(); return; }
            Current = new SettingsWindow(host);
            Current.Show();
            Current.Activate();
        }

        SettingsWindow(SettingsHost host)
        {
            this.host = host;
            Text = Strings.SettingsTitle;
            Icon = host.Icon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            CreateHandle();
            try { k = Native.GetDpiForWindow(Handle) / 96f; } catch { k = 1f; }
            Build();
            Application.AddMessageFilter(this);
        }

        int Px(float dip) { return (int)Math.Round(dip * k); }

        void Build()
        {
            th = Theme.Current();
            BackColor = th.Bg;
            int dark = th.Dark ? 1 : 0;
            Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);   // barra de título escura ou clara
            int cap = th.Bg.R | (th.Bg.G << 8) | (th.Bg.B << 16);
            Native.DwmSetWindowAttribute(Handle, 35, ref cap, 4);    // barra de título da cor da página

            SuspendLayout();
            var oldBody = body;
            Controls.Clear();
            if (oldBody != null) oldBody.Dispose();
            Named.Clear();
            Tiles.Clear();
            body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = th.Bg };
            Controls.Add(body);
            if (th.Dark) SetWindowTheme(body.Handle, "DarkMode_Explorer", null);   // barras de deslocamento escuras
            y = Px(20);

            Title(Strings.SettingsTitle);

            Section(Strings.General);
            var auto = new Toggle(th, k) { Checked = host.AutostartOn() };
            auto.CheckedChanged += delegate { host.ToggleAutostart(); };
            Tile(Strings.StartWithWindows, null, auto, "autostart");
            var codes = Lang.Codes();
            var langNames = new List<string> { Strings.LanguageSystem };
            foreach (var c in codes) langNames.Add(Lang.NativeName(c));
            var lang = new DropButton(th, k, langNames.ToArray(), Prefs.Language == "" ? 0 : codes.IndexOf(Prefs.Language) + 1);
            lang.Chosen += delegate (int i)
            {
                Prefs.Language = i == 0 ? "" : codes[i - 1]; Prefs.Save();
                Lang.Apply(Prefs.Language);
                Text = Strings.SettingsTitle;
                host.ThemeChanged(); Rebuild();
            };
            Tile(Strings.Language, null, lang, "language");
            var theme = new DropButton(th, k, new[] { Strings.ThemeSystem, Strings.ThemeDark, Strings.ThemeLight }, (int)Prefs.Theme);
            theme.Chosen += delegate (int i) { Prefs.Theme = (ThemeMode)i; Prefs.Save(); host.ThemeChanged(); Rebuild(); };
            Tile(Strings.Theme, null, theme, "theme");
            var times = new Toggle(th, k) { Checked = Prefs.ShowTimes };
            times.CheckedChanged += delegate { Prefs.ShowTimes = times.Checked; Prefs.Save(); host.Changed(); };
            Tile(Strings.ShowTimes, Strings.ShowTimesSub, times, "times");
            var hk = new HotkeyBox(th, k, host);
            Tile(Strings.Shortcut, Strings.ShortcutSub, hk, "hotkey");

            Section(Strings.Alerts);
            var levels = new List<string>();
            foreach (int p in Risk.Choices) levels.Add(string.Format(Strings.Below, p));
            var low = new DropButton(th, k, levels.ToArray(), Array.IndexOf(Risk.Choices, Risk.Threshold));
            low.Chosen += delegate (int i) { Risk.Save(Risk.Choices[i]); host.Changed(); Rebuild(); };
            Tile(Strings.LowBatteryAlert, Strings.LowBatterySub, low, "low");
            var remind = new Toggle(th, k) { Checked = Reminder.Enabled };
            remind.CheckedChanged += delegate { Reminder.Save(remind.Checked); host.Changed(); };
            Tile(Strings.RemindMe, Strings.RemindSub, remind, "remind");
            var full = new Toggle(th, k) { Checked = Prefs.NotifyFull };
            full.CheckedChanged += delegate { Prefs.NotifyFull = full.Checked; Prefs.Save(); host.Changed(); };
            Tile(Strings.NotifyFull, Strings.NotifyFullSub, full, "full");

            Section(Strings.DevicesTitle);
            foreach (var d in host.Devices()) DeviceGroup(d);

            Section(Strings.About);
            Tile(Strings.AppName + " " + App.Version, Strings.AboutSub, null, null);
            var reset = new FlatButton(th, k, Strings.ResetShort);
            reset.Click += delegate
            {
                if (MessageBox.Show(this, Strings.ResetAsk, Strings.Reset, MessageBoxButtons.OKCancel, MessageBoxIcon.None) != DialogResult.OK) return;
                Prefs.ResetAll();
                host.SetHotkey(Keys.None);
                Lang.Apply("");
                Text = Strings.SettingsTitle;
                host.ThemeChanged();
                Rebuild();
            };
            Tile(Strings.Reset, Strings.ResetSub, reset, "reset");
            y += Px(24);
            body.Controls.Add(new Panel { Bounds = new Rectangle(0, y, 1, 1), BackColor = th.Bg });   // margem no fundo

            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int h = Math.Min(Px(760), wa.Height - Px(48));
            ClientSize = new Size(Px(W), h);
            if (Location == Point.Empty || !wa.Contains(Bounds))
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            ResumeLayout();
        }

        // muda o tema ou repõe as definições: refaz a página no mesmo sítio
        void Rebuild()
        {
            int scroll = -body.AutoScrollPosition.Y;
            Build();
            body.AutoScrollPosition = new Point(0, scroll);
        }

        internal void RebuildForTest() { Rebuild(); }

        internal void ScrollTo(int y) { body.AutoScrollPosition = new Point(0, Math.Max(0, y)); }

        int Inner { get { return Px(W) - Px(24) * 2 - SystemInformation.VerticalScrollBarWidth; } }

        void Title(string s)
        {
            var l = Text_(s, Fonts.Get(Px(28), true), th.Text, th.Bg);
            l.Location = new Point(Px(24), y);
            body.Controls.Add(l);
            y += l.Height + Px(16);
        }

        void Section(string s)
        {
            y += Px(12);
            var l = Text_(s, Fonts.Get(Px(14), true), th.Text, th.Bg);
            l.Location = new Point(Px(24), y);
            body.Controls.Add(l);
            y += l.Height + Px(8);
        }

        Label Text_(string s, Font f, Color c, Color back)
        {
            return new Label { Text = s, Font = f, ForeColor = c, BackColor = back, AutoSize = true, UseMnemonic = false };
        }

        // uma linha: texto à esquerda (com explicação opcional), controlo à direita
        Tile Tile(string title, string sub, Control right, string name)
        {
            // o texto ocupa o que sobra do controlo da direita e quebra linha se for preciso (línguas longas)
            int avail = Inner - Px(16) - (right == null ? Px(16) : right.Width + Px(32));
            var lt = Text_(title, Fonts.Get(Px(14), false), th.Text, th.Card);
            lt.MaximumSize = new Size(avail, 0);
            Label ls = null;
            if (sub != null) { ls = Text_(sub, Fonts.Get(Px(12), false), th.Text2, th.Card); ls.MaximumSize = new Size(avail, 0); }
            int textH = lt.PreferredHeight + (ls == null ? 0 : ls.PreferredHeight);
            lt.Size = lt.PreferredSize; if (ls != null) ls.Size = ls.PreferredSize;
            textH = lt.Height + (ls == null ? 0 : ls.Height);
            int h = Math.Max(Px(sub == null ? 52 : 64), Math.Max(textH, right == null ? 0 : right.Height) + Px(24));
            var t = new Tile(th, k) { Bounds = new Rectangle(Px(24), y, Inner, h) };
            t.Controls.Add(lt);
            if (ls != null) t.Controls.Add(ls);
            lt.Location = new Point(Px(16), (t.Height - textH) / 2);
            if (ls != null) ls.Location = new Point(Px(16), lt.Bottom);
            if (right != null)
            {
                right.Location = new Point(t.Width - Px(16) - right.Width, (t.Height - right.Height) / 2);
                t.Controls.Add(right);
                if (name != null) Named[name] = right;
            }
            Tiles.Add(t);
            body.Controls.Add(t);
            y += t.Height + Px(3);
            return t;
        }

        void DeviceGroup(Device d)
        {
            var p = Prefs.Device(d.Key);
            y += Px(4);
            // cabeçalho do dispositivo: foto ou ícone, nome e estado
            var head = new Tile(th, k) { Bounds = new Rectangle(Px(24), y, Inner, Px(72)) };
            var pic = new DevicePic(th, k, d) { Bounds = new Rectangle(Px(12), Px(12), Px(48), Px(48)) };
            head.Controls.Add(pic);
            var name = Text_(Prefs.DisplayName(d), Fonts.Get(Px(15), true), th.Text, th.Card);
            name.AutoSize = false; name.AutoEllipsis = true; name.Size = new Size(Inner - Px(88), name.PreferredHeight);
            string state = d.Connected ? string.Format(Strings.ConnectedAt, d.Level) : Strings.NotConnected;
            if (Prefs.DisplayName(d) != d.Model) state = d.Model + " · " + state;
            var st = Text_(state, Fonts.Get(Px(12), false), th.Text2, th.Card);
            st.AutoSize = false; st.AutoEllipsis = true; st.Size = new Size(Inner - Px(88), st.PreferredHeight);
            head.Controls.Add(name); head.Controls.Add(st);
            name.Location = new Point(Px(72), (head.Height - name.Height - st.Height) / 2);
            st.Location = new Point(Px(72), name.Bottom);
            body.Controls.Add(head);
            y += head.Height + Px(3);

            // nome
            var box = new NameBox(th, k, p.Name, d.Model) { Width = Px(220) };
            box.Committed += delegate (string s)
            {
                p.Name = s.Trim(); Prefs.Save(); host.Changed();
                name.Text = Prefs.DisplayName(d);
            };
            Tile(Strings.DeviceName, Strings.DeviceNameSub, box, "name:" + d.Key);

            // foto
            var choose = new FlatButton(th, k, Strings.ChooseShort);
            choose.Click += delegate { host.ChoosePicture(d); pic.Invalidate(); Rebuild(); };
            var def = new FlatButton(th, k, Strings.DefaultShort) { Enabled = DeviceImages.HasCustom(d.Key) };
            def.Click += delegate { DeviceImages.RemoveCustom(d.Key); host.Changed(); Rebuild(); };
            var pics = new Panel { BackColor = th.Card, Size = new Size(choose.Width + Px(8) + def.Width, choose.Height) };
            choose.Location = Point.Empty; def.Location = new Point(choose.Width + Px(8), 0);
            pics.Controls.Add(choose); pics.Controls.Add(def);
            Tile(Strings.Picture, Strings.PictureSub, pics, null);

            // alerta próprio
            var opts = new List<string> { string.Format(Strings.SameAsGeneral, Risk.Threshold) };
            foreach (int v in Risk.Choices) opts.Add(string.Format(Strings.Below, v));
            int sel = p.Threshold == 0 ? 0 : Array.IndexOf(Risk.Choices, p.Threshold) + 1;
            var own = new DropButton(th, k, opts.ToArray(), Math.Max(0, sel));
            own.Chosen += delegate (int i) { p.Threshold = i == 0 ? 0 : Risk.Choices[i - 1]; Prefs.Save(); host.Changed(); };
            Tile(Strings.LowBatteryAlert, Strings.OwnAlertSub, own, "own:" + d.Key);

            // mostrar
            var show = new Toggle(th, k) { Checked = !p.Hidden };
            show.CheckedChanged += delegate { p.Hidden = !show.Checked; Prefs.Save(); host.Changed(); };
            Tile(Strings.ShowDevice, Strings.ShowDeviceSub, show, "show:" + d.Key);
        }

        // a roda do rato desloca a página esteja o rato onde estiver dentro da janela
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A || IsDisposed || !Visible) return false;
            if (!Bounds.Contains(Cursor.Position) || Form.ActiveForm != this) return false;
            int delta = (short)((long)m.WParam >> 16);
            int pos = -body.AutoScrollPosition.Y - delta * Px(48) / 120;
            body.AutoScrollPosition = new Point(0, Math.Max(0, pos));
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && !(ActiveControl is TextBox)) Close();
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Application.RemoveMessageFilter(this);
            Validate();   // grava o nome que estava a ser escrito
            Current = null;
            base.OnFormClosed(e);
            BeginInvoke(new Action(delegate { Dispose(); DeviceImages.Release(); Native.TrimMemory(); }));
        }
    }

    // ------------------------------------------------------------------ peças da janela
    class Tile : Panel
    {
        readonly Theme th; readonly float k;
        public Tile(Theme th, float k) { this.th = th; this.k = k; BackColor = th.Card; DoubleBuffered = true; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(th.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Glyphs.RoundRect(0, 0, Width - 1, Height - 1, 6 * k))
            using (var b = new SolidBrush(th.Card)) g.FillPath(b, p);
        }
    }

    class Toggle : Control
    {
        readonly Theme th; readonly float k;
        bool on, hover;
        public event EventHandler CheckedChanged;
        public Toggle(Theme th, float k)
        {
            this.th = th; this.k = k;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Size = new Size((int)(40 * k), (int)(20 * k));
            Cursor = Cursors.Hand; TabStop = true; BackColor = th.Card;
        }
        public bool Checked { get { return on; } set { if (on == value) return; on = value; Invalidate(); } }
        void Flip() { on = !on; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { Focus(); Flip(); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Flip(); base.OnKeyDown(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(th.Card); g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Width - 2, h = Height - 2, r = h / 2;
            using (var path = Glyphs.RoundRect(1, 1, w - 1, h - 1, r - 0.5f))
            {
                if (on) using (var b = new SolidBrush(th.Accent)) g.FillPath(b, path);
                else using (var p = new Pen(hover ? th.Text : th.Text2, 1.2f * k)) g.DrawPath(p, path);
            }
            float d = h - (hover ? 7 : 8) * k;
            float cx = on ? w - r + 1 : r + 1, cy = h / 2 + 1;
            using (var b = new SolidBrush(on ? th.Bg : th.Text2)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(th.Text, 1)) g.DrawPath(p, Glyphs.RoundRect(0, 0, Width - 1, Height - 1, r));
        }
    }

    class FlatButton : Control
    {
        protected readonly Theme th; protected readonly float k;
        bool hover;
        public FlatButton(Theme th, float k, string text)
        {
            this.th = th; this.k = k; Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Font = Fonts.Get(13 * k, false);
            BackColor = th.Card; TabStop = true; Cursor = Cursors.Hand;
            Size = new Size(TextRenderer.MeasureText(text, Font).Width + (int)(28 * k), (int)(32 * k));
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(e); base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected Color Fill { get { return !Enabled ? th.Card : hover ? Blend(th.Track, th.Text, 0.08f) : th.Track; } }
        static Color Blend(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(th.Card); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Glyphs.RoundRect(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 4 * k))
            {
                using (var b = new SolidBrush(Fill)) g.FillPath(b, p);
                using (var pen = new Pen(Focused && ShowFocusCues ? th.Text : th.Stroke, 1)) g.DrawPath(pen, p);
            }
            PaintContent(g);
        }
        protected virtual void PaintContent(Graphics g)
        {
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? th.Text : th.Text2, Fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // botão com lista: mostra a escolha e abre um menu com o mesmo desenho do menu da tray
    class DropButton : FlatButton
    {
        readonly string[] options;
        int index;
        public event Action<int> Chosen;
        public DropButton(Theme th, float k, string[] options, int index) : base(th, k, options[Math.Max(0, index)])
        {
            this.options = options; this.index = Math.Max(0, index);
            int w = 0;
            foreach (var o in options) w = Math.Max(w, TextRenderer.MeasureText(o, Font).Width);
            Width = w + (int)(48 * k);
        }
        public int Index { get { return index; } }
        public void Choose(int i) { index = i; Text = options[i]; Invalidate(); if (Chosen != null) Chosen(i); }
        protected override void OnClick(EventArgs e)
        {
            var m = new ContextMenuStrip();
            MenuStyle.Apply(m, new MenuRenderer(th));
            m.MinimumSize = new Size(Width, 0);
            for (int i = 0; i < options.Length; i++)
            {
                int n = i;
                var it = MenuStyle.Item(options[i]);
                it.Checked = i == index;
                it.Click += delegate { Choose(n); };
                m.Items.Add(it);
            }
            m.Opened += delegate { Native.RoundAndTint(m.Handle, th.Dark, th.Stroke); };
            m.Closed += delegate { BeginInvoke(new Action(m.Dispose)); };
            m.Show(this, new Point(0, Height + (int)(2 * k)));
            base.OnClick(e);
        }
        protected override void PaintContent(Graphics g)
        {
            var r = new Rectangle((int)(12 * k), 0, Width - (int)(40 * k), Height);
            TextRenderer.DrawText(g, Text, Font, r, th.Text, Fill, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            float cx = Width - 18 * k, cy = Height / 2f;
            using (var pen = Glyphs.MakePen(th.Text2, 1.3f * k))
                g.DrawLines(pen, new[] { new PointF(cx - 4 * k, cy - 2 * k), new PointF(cx, cy + 2 * k), new PointF(cx + 4 * k, cy - 2 * k) });
        }
    }

    // gravador de atalho: clicar, premir as teclas; Backspace desliga; Esc cancela
    class HotkeyBox : FlatButton
    {
        readonly SettingsHost host;
        bool recording;
        public HotkeyBox(Theme th, float k, SettingsHost host) : base(th, k, Hotkey.Text(Prefs.Hotkey))
        {
            this.host = host;
            int w = Math.Max(TextRenderer.MeasureText("Ctrl + Shift + Page Down", Font).Width, TextRenderer.MeasureText(Strings.ShortcutTaken, Font).Width);
            Width = w + (int)(32 * k);
        }
        public bool Recording { get { return recording; } }
        void Start() { recording = true; Text = Strings.PressKeys; host.PauseHotkey(true); Invalidate(); }
        void Stop(string text) { if (!recording) return; recording = false; Text = text; host.PauseHotkey(false); Invalidate(); }
        protected override void OnClick(EventArgs e) { Focus(); if (recording) Stop(Hotkey.Text(Prefs.Hotkey)); else Start(); base.OnClick(e); }
        protected override void OnLostFocus(EventArgs e) { Stop(Hotkey.Text(Prefs.Hotkey)); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) { return recording || base.IsInputKey(keyData); }
        protected override bool ProcessDialogKey(Keys keyData) { if (recording) return false; return base.ProcessDialogKey(keyData); }

        // aplica uma combinação (o mesmo que premir as teclas; usado também pelos testes)
        public void Press(Keys keys)
        {
            Keys code = keys & Keys.KeyCode;
            if (code == Keys.Escape && (keys & Keys.Modifiers) == 0) { Stop(Hotkey.Text(Prefs.Hotkey)); return; }
            if ((code == Keys.Back || code == Keys.Delete) && (keys & Keys.Modifiers) == 0)
            {
                host.SetHotkey(Keys.None); Stop(Hotkey.Text(Keys.None)); return;
            }
            if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu) { Text = Hotkey.Partial(keys & Keys.Modifiers); Invalidate(); return; }
            if (!Hotkey.Valid(keys)) { Text = Strings.ShortcutHint; Invalidate(); return; }
            recording = false;
            host.PauseHotkey(false);
            bool ok = host.SetHotkey(keys);
            Text = ok ? Hotkey.Text(keys) : Strings.ShortcutTaken;
            Invalidate();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!recording) { base.OnKeyDown(e); return; }
            e.Handled = e.SuppressKeyPress = true;
            Press(e.KeyData);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (recording && Text != Strings.ShortcutHint) { Text = e.Modifiers == Keys.None ? Strings.PressKeys : Hotkey.Partial(e.Modifiers); Invalidate(); }
            base.OnKeyUp(e);
        }
        protected override void PaintContent(Graphics g)
        {
            Color c = recording ? th.Accent : Prefs.Hotkey == Keys.None && !recording ? th.Text2 : th.Text;
            if (Text == Strings.ShortcutTaken || Text == Strings.ShortcutHint) c = th.Risk;
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, c, Fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // caixa de texto com o desenho do Windows 11 (linha de baixo na cor da marca quando ativa)
    class NameBox : Panel
    {
        readonly Theme th; readonly float k;
        readonly TextBox box;
        string committed;
        public event Action<string> Committed;
        public NameBox(Theme th, float k, string value, string placeholder)
        {
            this.th = th; this.k = k; committed = value ?? "";
            BackColor = th.Card; DoubleBuffered = true;
            Height = (int)(32 * k);
            box = new TextBox
            {
                BorderStyle = BorderStyle.None, BackColor = th.Track, ForeColor = th.Text,
                Font = Fonts.Get(13 * k, false), Text = committed, MaxLength = 40
            };
            SetCue(box, placeholder);
            Controls.Add(box);
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); Commit(); };
            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; box.Text = committed; }
            };
        }
        public TextBox Box { get { return box; } }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        static void SetCue(TextBox b, string s) { b.HandleCreated += delegate { SendMessage(b.Handle, 0x1501, new IntPtr(1), s); }; }   // EM_SETCUEBANNER
        public void Commit() { if (box.Text == committed) return; committed = box.Text; if (Committed != null) Committed(committed); }
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (box == null) { base.OnLayout(e); return; }
            int pad = (int)(10 * k);
            box.SetBounds(pad, (Height - box.Height) / 2, Width - 2 * pad, box.Height);
            base.OnLayout(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(th.Card); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Glyphs.RoundRect(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 4 * k))
            {
                using (var b = new SolidBrush(th.Track)) g.FillPath(b, p);
                using (var pen = new Pen(th.Stroke, 1)) g.DrawPath(pen, p);
            }
            if (box.Focused)
                using (var b = new SolidBrush(th.Accent)) g.FillRectangle(b, 3 * k, Height - 2 * k, Width - 6 * k, 2 * k);
        }
    }

    // foto do utilizador ou ícone do dispositivo, como no popup
    class DevicePic : Control
    {
        readonly Theme th; readonly float k; readonly Device d;
        public DevicePic(Theme th, float k, Device d)
        {
            this.th = th; this.k = k; this.d = d;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = th.Card;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(th.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Bitmap photo = DeviceImages.Get(d.Key, Width);
            if (photo != null) { g.DrawImage(photo, 0, 0, Width, Height); return; }
            using (var p = Glyphs.RoundRect(0, 0, Width - 1, Height - 1, 10 * k))
            using (var b = new SolidBrush(th.Track)) g.FillPath(b, p);
            DeviceGlyphs.Draw(g, d.Kind, th.Text, th.Track, ClientRectangle, 28 * k);
        }
    }
}
