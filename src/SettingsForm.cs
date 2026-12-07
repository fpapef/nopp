using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Nopp
{
    // ---------- Commandes dessinées sur mesure ----------

    sealed class Card : Panel
    {
        readonly float S;
        public readonly List<float> Lines = new List<float>();

        public Card(float s)
        {
            S = s;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Theme.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, r, 12 * S, Theme.Card);
            Theme.StrokeRound(g, r, 12 * S, Theme.Line, 1);
            using (var pen = new Pen(Theme.Line, 1))
                foreach (var y in Lines) g.DrawLine(pen, 16 * S, y * S, Width - 16 * S, y * S);
        }

        protected override void OnPaint(PaintEventArgs e) { }
    }

    sealed class Toggle : Control
    {
        readonly float S;
        bool on, hover;
        public event EventHandler CheckedChanged;

        public Toggle(float s)
        {
            S = s;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            Size = new Size((int)(44 * s), (int)(24 * s));
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                var h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            Theme.Smooth(g);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            float rad = r.Height / 2;
            if (on) Theme.FillRound(g, r, rad, hover ? Theme.Mix(Theme.Anc, Color.White, 0.12f) : Theme.Anc);
            else
            {
                Theme.FillRound(g, r, rad, Theme.Card2);
                Theme.StrokeRound(g, r, rad, hover ? Theme.Sub : Theme.Line, 1.2f * S);
            }
            float d = r.Height - 8 * S;
            float x = on ? r.Right - 4 * S - d : r.X + 4 * S;
            using (var b = new SolidBrush(on ? Color.White : Theme.Sub)) g.FillEllipse(b, x, r.Y + 4 * S, d, d);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) Checked = !Checked;
        }
    }

    sealed class PillButton : Control
    {
        readonly float S;
        readonly bool primary;
        bool hover, down;

        public PillButton(float s, string text, bool primary)
        {
            S = s;
            this.primary = primary;
            Text = text;
            Font = Theme.F(9.5f, primary);
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Theme.Smooth(g);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            if (primary)
            {
                var c = down ? Theme.Mix(Theme.Anc, Theme.Bg, 0.15f) : hover ? Theme.Mix(Theme.Anc, Color.White, 0.12f) : Theme.Anc;
                Theme.FillRound(g, r, 10 * S, c);
            }
            else
            {
                Theme.FillRound(g, r, 10 * S, hover ? Theme.Line : Theme.Card2);
                Theme.StrokeRound(g, r, 10 * S, Theme.Line, 1);
            }
            Theme.DrawText(g, Text, Font, primary ? Color.White : Theme.Text, r, StringAlignment.Center, StringAlignment.Center);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }
    }

    sealed class ModeChip : Control
    {
        readonly float S;
        readonly NoiseMode mode;
        bool on, hover;
        public event EventHandler CheckedChanged;

        public ModeChip(float s, NoiseMode m)
        {
            S = s;
            mode = m;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }

        public NoiseMode Mode { get { return mode; } }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                var h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Theme.Smooth(g);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            var mc = Theme.ModeColor(mode);
            Theme.FillRound(g, r, 11 * S, on ? Theme.Mix(Theme.Card, mc, 0.17f) : hover ? Theme.Card2 : Theme.Card);
            Theme.StrokeRound(g, r, 11 * S, on ? Theme.Alpha(mc, 220) : Theme.Line, 1.2f * S);
            float gs = 18 * S;
            Theme.Glyph(g, mode, new RectangleF(r.X + 13 * S, r.Y + (r.Height - gs) / 2, gs, gs), on ? mc : Theme.Faint, 1.7f * S);
            Theme.DrawText(g, Theme.ModeName(mode), Theme.F(9f, on), on ? Theme.Text : Theme.Sub,
                new RectangleF(r.X + 40 * S, r.Y, r.Width - 46 * S, r.Height), StringAlignment.Near, StringAlignment.Center);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    }

    /// <summary>Case qui enregistre un raccourci clavier.</summary>
    sealed class HotkeyBox : Control
    {
        readonly float S;
        Hotkey value = Hotkey.None;
        string partial;
        bool error;

        public event EventHandler ValueChanged, CaptureStarted, CaptureEnded;

        public HotkeyBox(float s)
        {
            S = s;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public Hotkey Value { get { return value; } set { this.value = value; Invalidate(); } }
        public bool Error { get { return error; } set { error = value; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            partial = null;
            Invalidate();
            var h = CaptureStarted;
            if (h != null) h(this, e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            partial = null;
            Invalidate();
            var h = CaptureEnded;
            if (h != null) h(this, e);
        }

        protected override bool IsInputKey(Keys keyData) { return true; }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Focused) { HandleKey(keyData); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (partial != null && e.Modifiers == Keys.None) { partial = null; Invalidate(); }
        }

        static string ModsText(int m)
        {
            var p = new List<string>();
            if ((m & Hotkey.Ctrl) != 0) p.Add("Ctrl");
            if ((m & Hotkey.Alt) != 0) p.Add("Alt");
            if ((m & Hotkey.Shift) != 0) p.Add("Maj");
            return string.Join(" + ", p.ToArray());
        }

        void HandleKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys mods = keyData & Keys.Modifiers;
            int m = 0;
            if ((mods & Keys.Control) != 0) m |= Hotkey.Ctrl;
            if ((mods & Keys.Alt) != 0) m |= Hotkey.Alt;
            if ((mods & Keys.Shift) != 0) m |= Hotkey.Shift;

            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin ||
                key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.LShiftKey || key == Keys.RShiftKey ||
                key == Keys.LMenu || key == Keys.RMenu)
            {
                partial = m == 0 ? null : ModsText(m) + " + …";
                Invalidate();
                return;
            }
            if (m == 0 && (key == Keys.Back || key == Keys.Delete)) { Commit(Hotkey.None); return; }
            if (m == 0 && key == Keys.Escape) { Release(); return; }
            if (m == 0 && key == Keys.Tab)
            {
                if (Parent != null) Parent.SelectNextControl(this, true, true, true, true);
                return;
            }
            bool fkey = key >= Keys.F1 && key <= Keys.F24;
            if (!fkey && (m & (Hotkey.Ctrl | Hotkey.Alt)) == 0)
            {
                partial = "Ajoute Ctrl ou Alt";
                Invalidate();
                return;
            }
            Commit(new Hotkey(m, key));
        }

        void Commit(Hotkey hk)
        {
            value = hk;
            var h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
            Release();
        }

        void Release()
        {
            var f = FindForm();
            if (f != null) f.ActiveControl = null;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            Theme.Smooth(g);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            Theme.FillRound(g, r, 9 * S, Focused ? Theme.Bg : Theme.Card2);
            Color border = Focused ? Theme.Anc : error ? Theme.Bad : Theme.Line;
            Theme.StrokeRound(g, r, 9 * S, border, 1.3f * S);
            if (Focused)
            {
                Theme.DrawText(g, partial ?? "Tape ton raccourci…", Theme.F(9f), partial != null ? Theme.Text : Theme.Sub, r, StringAlignment.Center, StringAlignment.Center);
            }
            else if (value.IsEmpty)
            {
                Theme.DrawText(g, "Aucun", Theme.F(9f), Theme.Faint, r, StringAlignment.Center, StringAlignment.Center);
            }
            else
            {
                var f = Theme.F(8.5f, true);
                float kh = 22 * S;
                float w = Theme.Keycaps(g, value.Parts(), f, 0, 0, kh, S, false);
                Theme.Keycaps(g, value.Parts(), f, (Width - w) / 2, (Height - kh) / 2, kh, S);
            }
        }
    }

    sealed class DarkCombo : ComboBox
    {
        public DarkCombo(float s)
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            BackColor = Theme.Card2;
            ForeColor = Theme.Text;
            Font = Theme.F(9.5f);
            ItemHeight = (int)(26 * s);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(sel ? Theme.Mix(Theme.Card2, Theme.Anc, 0.35f) : Theme.Card2)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index < 0) return;
            var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, r, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // ---------- Fenêtre des réglages ----------

    sealed class SettingsForm : Form
    {
        sealed class DevItem
        {
            public ulong Address;
            public string Label;
            public override string ToString() { return Label; }
        }

        readonly TrayApp app;
        readonly float S;
        readonly DarkCombo devices;
        readonly HotkeyBox[] boxes = new HotkeyBox[4];
        readonly Label[] errs = new Label[4];
        readonly ModeChip[] chips = new ModeChip[3];
        readonly Toggle osdT, clickT, startT;
        bool loading;

        int Px(float v) { return (int)Math.Round(v * S); }

        Label Lbl(Control parent, string text, Font f, Color c, float x, float y, float w, float h, ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            var l = new Label
            {
                Text = text,
                Font = f,
                ForeColor = c,
                BackColor = parent.BackColor,
                AutoSize = false,
                UseMnemonic = false,
                TextAlign = align,
                Bounds = new Rectangle(Px(x), Px(y), Px(w), Px(h))
            };
            parent.Controls.Add(l);
            return l;
        }

        Card CardAt(float x, float y, float w, float h)
        {
            var c = new Card(S) { Bounds = new Rectangle(Px(x), Px(y), Px(w), Px(h)) };
            Controls.Add(c);
            return c;
        }

        void Section(string text, float y)
        {
            Lbl(this, text, Theme.F(8f, true), Theme.Faint, 24, y, 480, 18);
        }

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            loading = true;
            Text = "Réglages de Nopp";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.None;
            AutoScroll = true;
            Font = Theme.F(9.5f);
            if (app != null && app.AppIcon != null) Icon = app.AppIcon;
            S = Theme.ScaleOf(this);
            var set = app != null ? app.Settings : new AppSettings();

            Lbl(this, "Réglages", Theme.F(17f, true), Theme.Text, 24, 14, 400, 40);
            Lbl(this, "Nopp " + Program.Version + "  ·  le contrôle du bruit de tes Galaxy Buds, depuis le PC", Theme.F(9f), Theme.Sub, 24, 54, 490, 20);

            // Écouteurs
            Section("ÉCOUTEURS", 92);
            var c1 = CardAt(20, 112, 500, 62);
            devices = new DarkCombo(S) { Bounds = new Rectangle(Px(16), Px(15), Px(330), Px(32)) };
            c1.Controls.Add(devices);
            var refresh = new PillButton(S, "Actualiser", false) { Bounds = new Rectangle(Px(360), Px(13), Px(124), Px(36)) };
            c1.Controls.Add(refresh);
            refresh.Click += (s, e) => FillDevices(true);
            devices.SelectedIndexChanged += (s, e) =>
            {
                if (loading || app == null) return;
                var it = devices.SelectedItem as DevItem;
                if (it != null) app.ChooseDevice(it.Address);
            };

            // Raccourcis
            Section("RACCOURCIS CLAVIER", 192);
            var c2 = CardAt(20, 212, 500, 4 * 46 + 4);
            c2.Lines.AddRange(new float[] { 2 + 46, 2 + 92, 2 + 138 });
            string[] names = { "Mode suivant", "Réduction de bruit", "Son ambiant", "Désactivé" };
            Hotkey[] keys = { set.CycleKey, set.AncKey, set.AmbientKey, set.OffKey };
            for (int i = 0; i < 4; i++)
            {
                float y = 2 + i * 46;
                Lbl(c2, names[i], Theme.F(9.5f, i == 0), Theme.Text, 16, y + 4, 190, 38);
                errs[i] = Lbl(c2, "Déjà utilisé", Theme.F(8.25f), Theme.Bad, 196, y + 4, 96, 38, ContentAlignment.MiddleRight);
                errs[i].Visible = false;
                var box = new HotkeyBox(S) { Bounds = new Rectangle(Px(300), Px(y + 7), Px(184), Px(32)), Value = keys[i] };
                int idx = i;
                box.CaptureStarted += (s, e) => { if (app != null) app.SuspendHotkeys(); };
                box.CaptureEnded += (s, e) => { if (app != null) { app.ApplyHotkeys(); ShowHotkeyErrors(); } };
                box.ValueChanged += (s, e) => OnHotkeyChanged(idx);
                boxes[i] = box;
                c2.Controls.Add(box);
            }
            Lbl(this, "Clique sur une case puis tape ton raccourci, avec Ctrl ou Alt (une touche F1 à F24 marche seule). Retour arrière pour l'effacer.",
                Theme.F(8.25f), Theme.Faint, 24, 212 + 188 + 6, 492, 34, ContentAlignment.TopLeft);

            // Cycle
            Section("« MODE SUIVANT » PASSE PAR", 450);
            var modes = new[] { NoiseMode.Anc, NoiseMode.Ambient, NoiseMode.Off };
            bool[] on = { set.CycleAnc, set.CycleAmbient, set.CycleOff };
            for (int i = 0; i < 3; i++)
            {
                var chip = new ModeChip(S, modes[i]) { Bounds = new Rectangle(Px(20 + i * 170), Px(470), Px(160), Px(44)), Checked = on[i] };
                chip.CheckedChanged += OnChipChanged;
                chips[i] = chip;
                Controls.Add(chip);
            }

            // Options
            Section("OPTIONS", 534);
            var c3 = CardAt(20, 554, 500, 3 * 58);
            c3.Lines.AddRange(new float[] { 58, 116 });
            osdT = OptionRow(c3, 0, "Bulle à l'écran", "Affiche le nouveau mode en bas de l'écran", set.ShowOsd);
            clickT = OptionRow(c3, 1, "Clic sur l'icône = mode suivant", "Sinon, le clic ouvre le panneau", set.ClickCycles);
            startT = OptionRow(c3, 2, "Démarrer avec Windows", "Nopp se lance discrètement à l'ouverture de session", Startup.IsEnabled());
            osdT.CheckedChanged += (s, e) => { if (loading || app == null) return; app.Settings.ShowOsd = osdT.Checked; app.SettingsChanged(); };
            clickT.CheckedChanged += (s, e) => { if (loading || app == null) return; app.Settings.ClickCycles = clickT.Checked; app.SettingsChanged(); };
            startT.CheckedChanged += (s, e) => { if (loading) return; Startup.Set(startT.Checked); };

            // Pied
            float fy = 554 + 174 + 22;
            var logLink = Lbl(this, "Ouvrir le journal", Theme.F(8.5f), Theme.Faint, 24, fy, 200, 38);
            logLink.Cursor = Cursors.Hand;
            logLink.Click += (s, e) => OpenLog();
            var done = new PillButton(S, "Terminé", true) { Bounds = new Rectangle(Px(400), Px(fy), Px(120), Px(38)) };
            done.Click += (s, e) => Close();
            Controls.Add(done);

            var wanted = new Size(Px(540), Px(fy + 38 + 22));
            var wa = Screen.PrimaryScreen.WorkingArea;
            if (wanted.Height > wa.Height - Px(60)) wanted.Height = wa.Height - Px(60);
            ClientSize = wanted;

            FillDevices(false);
            ShowHotkeyErrors();
            loading = false;
        }

        Toggle OptionRow(Card c, int i, string title, string sub, bool value)
        {
            float y = i * 58;
            Lbl(c, title, Theme.F(9.5f), Theme.Text, 16, y + 9, 390, 22);
            Lbl(c, sub, Theme.F(8.25f), Theme.Sub, 16, y + 30, 390, 18);
            var t = new Toggle(S) { Location = new Point(Px(500 - 16 - 44), Px(y + 17)), Checked = value };
            c.Controls.Add(t);
            return t;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(Handle);
        }

        void FillDevices(bool refresh)
        {
            bool was = loading;
            loading = true;
            devices.Items.Clear();
            var auto = new DevItem { Address = 0, Label = "Automatique (les Buds connectés au PC)" };
            devices.Items.Add(auto);
            ulong chosen = app != null ? app.Settings.DeviceAddress : 0;
            int sel = 0;
            if (app != null)
            {
                foreach (var d in app.Link.Devices(refresh))
                {
                    var it = new DevItem
                    {
                        Address = d.Address,
                        Label = BtDevice.CleanName(d.Name) + "  ·  " + (d.Connected ? "connectés" : "non connectés") + "  ·  " + d.AddressText.Substring(12)
                    };
                    devices.Items.Add(it);
                    if (d.Address == chosen) sel = devices.Items.Count - 1;
                }
            }
            devices.SelectedIndex = sel;
            loading = was;
        }

        void OnHotkeyChanged(int i)
        {
            if (app == null) return;
            var v = boxes[i].Value;
            switch (i)
            {
                case 0: app.Settings.CycleKey = v; break;
                case 1: app.Settings.AncKey = v; break;
                case 2: app.Settings.AmbientKey = v; break;
                case 3: app.Settings.OffKey = v; break;
            }
            app.SettingsChanged();
        }

        void ShowHotkeyErrors()
        {
            if (app == null) return;
            for (int i = 0; i < 4; i++)
            {
                bool bad = !app.HotkeyOk[i];
                errs[i].Visible = bad;
                boxes[i].Error = bad;
            }
        }

        void OnChipChanged(object sender, EventArgs e)
        {
            if (loading) return;
            int count = 0;
            foreach (var c in chips) if (c.Checked) count++;
            if (count < 2)
            {
                // Il faut au moins deux modes pour alterner.
                loading = true;
                ((ModeChip)sender).Checked = true;
                loading = false;
                return;
            }
            if (app == null) return;
            app.Settings.CycleAnc = chips[0].Checked;
            app.Settings.CycleAmbient = chips[1].Checked;
            app.Settings.CycleOff = chips[2].Checked;
            app.SettingsChanged();
        }

        static void OpenLog()
        {
            try
            {
                if (!File.Exists(Log.FilePath)) Log.Write("Journal ouvert");
                Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true });
            }
            catch { }
        }
    }
}
