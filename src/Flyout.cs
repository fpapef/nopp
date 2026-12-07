using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nopp
{
    /// <summary>Le panneau qui s'ouvre au-dessus de l'horloge.</summary>
    sealed class Flyout : Form
    {
        readonly TrayApp app;
        readonly float S;
        const float W = 372, H = 466, P = 20;
        const float BatY = 76, BatH = 98, ModesLabelY = 190, TilesY = 214, TilesH = 108, AmbY = 336, AmbH = 80, FootY = 432;

        LinkState state = LinkState.Starting;
        BudsStatus st = new BudsStatus();
        string name = "";
        Hotkey cycleKey = Hotkey.None;

        static readonly NoiseMode[] Modes = { NoiseMode.Anc, NoiseMode.Ambient, NoiseMode.Off };
        static readonly string[] TileLabels = { "Réduction\nde bruit", "Son ambiant", "Désactivé" };
        static readonly string[] SegLabels = { "Faible", "Moyen", "Fort", "Max" };

        readonly RectangleF[] tileR = new RectangleF[3];
        readonly RectangleF[] segR = new RectangleF[4];
        RectangleF gearR, linkR = RectangleF.Empty;
        Action linkAction;
        int hTile = -1, hSeg = -1;
        bool hGear, hLink;

        public DateTime HiddenAt = DateTime.MinValue;
        readonly Timer anim = new Timer { Interval = 15 };
        DateTime animStart;
        int targetTop, slideDir = 1;

        public Flyout(TrayApp app)
        {
            this.app = app;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Bg;
            KeyPreview = true;
            Text = "Nopp";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            S = Theme.ScaleOf(this);
            ClientSize = new Size(Px(W), Px(H));
            Layout0();
            anim.Tick += OnAnim;
        }

        int Px(float v) { return (int)Math.Round(v * S); }
        float X(float v) { return v * S; }
        RectangleF R(float x, float y, float w, float h) { return new RectangleF(x * S, y * S, w * S, h * S); }
        static RectangleF Inset(RectangleF r, float d) { return new RectangleF(r.X + d, r.Y + d, r.Width - 2 * d, r.Height - 2 * d); }

        bool Connected { get { return state == LinkState.Connected; } }
        bool AmbientOn { get { return Connected && st.ModeKnown && st.Mode == NoiseMode.Ambient; } }

        void Layout0()
        {
            gearR = R(W - P - 36, 18, 36, 36);
            float tw = (W - 2 * P - 2 * 10) / 3f;
            for (int i = 0; i < 3; i++) tileR[i] = R(P + i * (tw + 10), TilesY, tw, TilesH);
            float sw = (W - 2 * P - 28) / 4f;
            for (int i = 0; i < 4; i++) segR[i] = R(P + 14 + i * sw, AmbY + 38, sw, 30);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;   // ombre
                cp.ExStyle |= 0x80;         // pas dans Alt+Tab
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        public void UpdateView(LinkState s, string devName, BudsStatus status, Hotkey cycle)
        {
            state = s;
            name = devName ?? "";
            st = status ?? new BudsStatus();
            cycleKey = cycle;
            Invalidate();
        }

        // ---------- Affichage ----------

        public void ShowFlyout()
        {
            Place();
            try { Opacity = 0; } catch { }
            Show();
            Activate();
            try { Native.SetForegroundWindow(Handle); } catch { }
            animStart = DateTime.Now;
            anim.Start();
        }

        public void HideFlyout()
        {
            anim.Stop();
            Hide();
            HiddenAt = DateTime.Now;
            hTile = hSeg = -1;
            hGear = hLink = false;
        }

        void Place()
        {
            var scr = Screen.FromPoint(Cursor.Position);
            var wa = scr.WorkingArea;
            var b = scr.Bounds;
            int m = Px(12);
            int x = wa.Right - Width - m;
            int y = wa.Bottom - Height - m;
            slideDir = 1;
            if (wa.Top > b.Top) { y = wa.Top + m; slideDir = -1; }
            if (wa.Left > b.Left) x = wa.Left + m;
            if (y < wa.Top) y = wa.Top;
            targetTop = y;
            Location = new Point(x, y + slideDir * Px(10));
        }

        void OnAnim(object sender, EventArgs e)
        {
            double t = (DateTime.Now - animStart).TotalMilliseconds / 170.0;
            if (t >= 1) { t = 1; anim.Stop(); }
            double ease = 1 - Math.Pow(1 - t, 3);
            try { Opacity = ease; } catch { }
            Top = targetTop + (int)Math.Round((1 - ease) * X(10) * slideDir);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible) HideFlyout();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) HideFlyout();
        }

        // ---------- Dessin ----------

        protected override void OnPaint(PaintEventArgs e) { Render(e.Graphics); }

        public void Render(Graphics g)
        {
            Theme.Smooth(g);
            g.Clear(Theme.Bg);
            using (var pen = new Pen(Theme.Line, 1)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            DrawHeader(g);
            DrawBatteries(g);
            DrawModes(g);
            DrawAmbient(g);
            DrawFooter(g);
        }

        void DrawHeader(Graphics g)
        {
            Theme.DrawText(g, BtDevice.CleanName(name), Theme.F(12.5f, true), Theme.Text, R(P, 17, W - 2 * P - 46, 26), StringAlignment.Near, StringAlignment.Center);
            Color dot = Theme.Faint;
            switch (state)
            {
                case LinkState.Connected: dot = Theme.Good; break;
                case LinkState.Connecting: dot = Theme.Warn; break;
                case LinkState.Failed:
                case LinkState.NoDevice:
                case LinkState.Unavailable: dot = Theme.Bad; break;
            }
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, X(P + 1), X(49), X(7), X(7));
            string text = TrayApp.StateText(state);
            if (Connected && st.ModeKnown) text += "  ·  " + Theme.ModeHint(st.Mode);
            Theme.DrawText(g, text, Theme.F(8.75f), Theme.Sub, R(P + 14, 45, W - 2 * P - 60, 18), StringAlignment.Near, StringAlignment.Center);

            if (hGear) Theme.FillRound(g, gearR, X(10), Theme.Card2);
            Theme.Sliders(g, Inset(gearR, X(9)), hGear ? Theme.Text : Theme.Sub, X(1.6f));
        }

        static string PlacementText(Placement p)
        {
            switch (p)
            {
                case Placement.Wearing: return "Dans l'oreille";
                case Placement.Idle: return "Hors de l'oreille";
                case Placement.Case:
                case Placement.ClosedCase: return "Dans le boîtier";
                case Placement.Disconnected: return "Non relié";
            }
            return "";
        }

        void DrawBatteries(Graphics g)
        {
            var card = R(P, BatY, W - 2 * P, BatH);
            Theme.FillRound(g, card, X(14), Theme.Card);
            linkR = RectangleF.Empty;
            linkAction = null;
            if (!Connected) { DrawMessage(g); return; }

            float colW = (W - 2 * P - 28) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float x0 = P + 16 + i * colW;
                string label = i == 0 ? "Gauche" : i == 1 ? "Droite" : "Boîtier";
                int v = i == 0 ? st.BatteryL : i == 1 ? st.BatteryR : st.BatteryCase;
                var pl = i == 0 ? st.PlacementL : i == 1 ? st.PlacementR : Placement.Unknown;
                bool chg = i == 0 ? st.ChargingL : i == 1 ? st.ChargingR : st.ChargingCase;
                bool known = v > 0 && v <= 100 && (i == 2 || pl != Placement.Disconnected);

                Theme.DrawText(g, label, Theme.F(8.5f), Theme.Sub, R(x0, BatY + 13, colW - 12, 16));
                string val = known ? v + " %" : "—";
                var vf = Theme.F(16f, true);
                var vr = R(x0, BatY + 31, colW - 12, 28);
                Theme.DrawText(g, val, vf, known ? Theme.Text : Theme.Faint, vr, StringAlignment.Near, StringAlignment.Center);
                if (chg && known)
                {
                    float w = Theme.Measure(g, val, vf).Width;
                    Theme.Bolt(g, new RectangleF(vr.X + w + X(5), vr.Y + X(7), X(9), X(14)), Theme.Warn);
                }
                var bar = R(x0, BatY + 66, colW - 20, 5);
                Theme.FillRound(g, bar, X(2.5f), Theme.Card2);
                if (known)
                {
                    var fill = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * v / 100f), bar.Height);
                    Theme.FillRound(g, fill, X(2.5f), Theme.BatteryColor(v));
                }
                string sub = chg ? "En charge" : i == 2 ? "" : PlacementText(pl);
                Theme.DrawText(g, sub, Theme.F(7.75f), Theme.Faint, R(x0, BatY + 77, colW - 6, 15));
            }
        }

        void DrawMessage(Graphics g)
        {
            string title, sub, link = null;
            Action act = null;
            switch (state)
            {
                case LinkState.NoDevice:
                    title = "Aucuns Buds trouvés";
                    sub = "Associe d'abord tes Galaxy Buds2 Pro au PC dans les paramètres Bluetooth de Windows.";
                    link = "Ouvrir les paramètres Bluetooth";
                    act = TrayApp.OpenBluetoothSettings;
                    break;
                case LinkState.Connecting:
                case LinkState.Starting:
                    title = "Connexion à tes Buds…";
                    sub = "Ça prend quelques secondes.";
                    break;
                case LinkState.Failed:
                    title = "Les Buds refusent la liaison";
                    sub = "Ferme l'appli Galaxy Buds ou GalaxyBudsClient si elle est ouverte, puis réessaie.";
                    link = "Réessayer";
                    act = () => { if (app != null) app.Link.Reconnect(); };
                    break;
                case LinkState.Unavailable:
                    title = "Bluetooth indisponible";
                    sub = "Active le Bluetooth du PC : Nopp se reconnecte tout seul.";
                    link = "Ouvrir les paramètres Bluetooth";
                    act = TrayApp.OpenBluetoothSettings;
                    break;
                default:
                    title = "Tes Buds ne sont pas reliés au PC";
                    sub = "Ouvre le boîtier près du PC : dès qu'ils sont connectés en Bluetooth, Nopp les prend en main.";
                    link = "Ouvrir les paramètres Bluetooth";
                    act = TrayApp.OpenBluetoothSettings;
                    break;
            }
            Theme.DrawText(g, title, Theme.F(10.5f, true), Theme.Text, R(P + 16, BatY + 13, W - 2 * P - 32, 20));
            Theme.DrawText(g, sub, Theme.F(8.5f), Theme.Sub, R(P + 16, BatY + 37, W - 2 * P - 32, 34), StringAlignment.Near, StringAlignment.Near, true);
            if (link != null)
            {
                var f = Theme.F(8.75f, true);
                float w = Theme.Measure(g, link + "  ›", f).Width;
                linkR = new RectangleF(X(P + 16), X(BatY + 74), w + X(2), X(18));
                linkAction = act;
                Theme.DrawText(g, link + "  ›", f, hLink ? Theme.Mix(Theme.Anc, Color.White, 0.3f) : Theme.Anc, linkR, StringAlignment.Near, StringAlignment.Center);
            }
        }

        void DrawModes(Graphics g)
        {
            Theme.DrawText(g, "Contrôle du bruit", Theme.F(9f, true), Theme.Sub, R(P + 2, ModesLabelY, 200, 18));
            for (int i = 0; i < 3; i++)
            {
                var r = tileR[i];
                var m = Modes[i];
                var mc = Theme.ModeColor(m);
                bool sel = Connected && st.ModeKnown && st.Mode == m;
                bool hov = Connected && hTile == i;
                Color bg = sel ? Theme.Mix(Theme.Card, mc, 0.17f) : hov ? Theme.Card2 : Theme.Card;
                Theme.FillRound(g, r, X(14), bg);
                if (sel) Theme.StrokeRound(g, Inset(r, X(0.75f)), X(14), Theme.Alpha(mc, 230), X(1.5f));

                float d = X(46);
                var cr = new RectangleF(r.X + (r.Width - d) / 2, r.Y + X(14), d, d);
                using (var b = new SolidBrush(sel ? mc : Theme.Card2)) g.FillEllipse(b, cr);
                Color gc = sel ? Theme.Bg : Connected ? (hov ? Theme.Text : Theme.Sub) : Theme.Faint;
                Theme.Glyph(g, m, Inset(cr, X(11)), gc, X(2f));

                var lr = new RectangleF(r.X + X(4), r.Y + X(68), r.Width - X(8), X(36));
                Color lc = sel ? Theme.Text : Connected ? Theme.Sub : Theme.Faint;
                Theme.DrawText(g, TileLabels[i], Theme.F(9f, sel), lc, lr, StringAlignment.Center, StringAlignment.Near, true);
            }
        }

        void DrawAmbient(Graphics g)
        {
            bool on = AmbientOn;
            var card = R(P, AmbY, W - 2 * P, AmbH);
            Theme.FillRound(g, card, X(14), Theme.Card);
            Theme.DrawText(g, "Volume du son ambiant", Theme.F(9f, true), on ? Theme.Text : Theme.Faint, R(P + 16, AmbY + 12, 200, 18));
            if (!on) Theme.DrawText(g, "en mode Son ambiant", Theme.F(8f), Theme.Faint, R(P + 16, AmbY + 12, W - 2 * P - 32, 18), StringAlignment.Far);

            var track = R(P + 14, AmbY + 38, W - 2 * P - 28, 30);
            Theme.FillRound(g, track, X(9), Theme.Card2);
            int level = Math.Min(3, st.AmbientVolume);
            for (int i = 0; i < 4; i++)
            {
                var sr = segR[i];
                bool sel = on && level == i;
                bool hov = on && hSeg == i && !sel;
                if (sel) Theme.FillRound(g, Inset(sr, X(3)), X(7), Theme.Amb);
                else if (hov) Theme.FillRound(g, Inset(sr, X(3)), X(7), Theme.Line);
                Color c = sel ? Theme.Bg : on ? Theme.Sub : Theme.Faint;
                Theme.DrawText(g, SegLabels[i], Theme.F(8.5f, sel), c, sr, StringAlignment.Center, StringAlignment.Center);
            }
        }

        void DrawFooter(Graphics g)
        {
            var f = Theme.F(8f, true);
            if (!cycleKey.IsEmpty)
            {
                float w = Theme.Keycaps(g, cycleKey.Parts(), f, X(P + 2), X(FootY), X(22), S);
                Theme.DrawText(g, "mode suivant", Theme.F(8.5f), Theme.Faint, new RectangleF(X(P + 2) + w + X(9), X(FootY), X(150), X(22)), StringAlignment.Near, StringAlignment.Center);
            }
            else
            {
                Theme.DrawText(g, "Clic droit sur l'icône pour plus d'options", Theme.F(8.5f), Theme.Faint, R(P + 2, FootY, 260, 22), StringAlignment.Near, StringAlignment.Center);
            }
            Theme.DrawText(g, "nopp", Theme.F(9f, true), Theme.Faint, R(W - P - 80, FootY, 78, 22), StringAlignment.Far, StringAlignment.Center);
        }

        // ---------- Souris ----------

        static int HitIndex(RectangleF[] rs, Point p)
        {
            for (int i = 0; i < rs.Length; i++) if (rs[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int t = Connected ? HitIndex(tileR, e.Location) : -1;
            int s = AmbientOn ? HitIndex(segR, e.Location) : -1;
            bool gr = gearR.Contains(e.Location);
            bool lk = !linkR.IsEmpty && linkR.Contains(e.Location);
            if (t != hTile || s != hSeg || gr != hGear || lk != hLink)
            {
                hTile = t; hSeg = s; hGear = gr; hLink = lk;
                Invalidate();
            }
            Cursor = (t >= 0 || s >= 0 || gr || lk) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hTile = hSeg = -1;
            hGear = hLink = false;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || app == null) return;
            int t = Connected ? HitIndex(tileR, e.Location) : -1;
            if (t >= 0) { app.SetMode(Modes[t], false); return; }
            int s = AmbientOn ? HitIndex(segR, e.Location) : -1;
            if (s >= 0) { app.SetAmbient(s); return; }
            if (gearR.Contains(e.Location)) { app.ShowSettings(); return; }
            if (!linkR.IsEmpty && linkR.Contains(e.Location) && linkAction != null) linkAction();
        }
    }

    /// <summary>La bulle qui apparaît en bas de l'écran quand le mode change.</summary>
    sealed class Osd : Form
    {
        readonly float S;
        NoiseMode mode;
        string title = "", sub = "";
        bool dim;
        readonly Timer timer = new Timer { Interval = 15 };
        DateTime start;
        int baseTop;

        public Osd()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Card;
            Text = "Nopp";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            S = Theme.ScaleOf(this);
            ClientSize = new Size((int)(260 * S), (int)(68 * S));
            timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x8; // sans activation, outil, traversable, au premier plan
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        public void Set(NoiseMode m, string t, string s, bool dimmed)
        {
            mode = m;
            title = t ?? "";
            sub = s ?? "";
            dim = dimmed;
            using (var g = CreateGraphics())
            {
                float tw = Math.Max(Theme.Measure(g, title, Theme.F(11.5f, true)).Width, Theme.Measure(g, sub, Theme.F(8.5f)).Width);
                Width = (int)Math.Max(220 * S, 70 * S + tw + 30 * S);
            }
        }

        public void Flash(NoiseMode m, string t, string s, bool dimmed)
        {
            Set(m, t, s, dimmed);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Left = wa.Left + (wa.Width - Width) / 2;
            baseTop = wa.Bottom - Height - (int)(56 * S);
            Top = baseTop + (int)(8 * S);
            try { Opacity = 0; } catch { }
            if (!Visible) Show();
            Invalidate();
            start = DateTime.Now;
            timer.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            double ms = (DateTime.Now - start).TotalMilliseconds;
            double op;
            if (ms < 150) op = ms / 150;
            else if (ms < 1500) op = 1;
            else if (ms < 1800) op = 1 - (ms - 1500) / 300;
            else { timer.Stop(); Hide(); return; }
            try { Opacity = 0.97 * op; } catch { }
            double slide = Math.Min(1, ms / 150);
            Top = baseTop + (int)Math.Round((1 - (1 - Math.Pow(1 - slide, 3))) * 8 * S);
        }

        protected override void OnPaint(PaintEventArgs e) { Render(e.Graphics); }

        public void Render(Graphics g)
        {
            Theme.Smooth(g, false);
            g.Clear(Theme.Card);
            using (var pen = new Pen(Theme.Line, 1)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            float d = 42 * S;
            var cr = new RectangleF(14 * S, (ClientSize.Height - d) / 2, d, d);
            var mc = Theme.ModeColor(mode);
            using (var b = new SolidBrush(dim ? Theme.Card2 : mc)) g.FillEllipse(b, cr);
            Theme.Glyph(g, mode, new RectangleF(cr.X + 10 * S, cr.Y + 10 * S, d - 20 * S, d - 20 * S), dim ? Theme.Faint : Theme.Bg, 2f * S);
            Theme.DrawText(g, title, Theme.F(11.5f, true), Theme.Text, new RectangleF(70 * S, 13 * S, ClientSize.Width - 80 * S, 24 * S), StringAlignment.Near, StringAlignment.Center);
            Theme.DrawText(g, sub, Theme.F(8.5f), Theme.Sub, new RectangleF(70 * S, 38 * S, ClientSize.Width - 80 * S, 18 * S), StringAlignment.Near, StringAlignment.Center);
        }
    }
}
