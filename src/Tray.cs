using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Nopp
{
    sealed class TrayApp : ApplicationContext
    {
        public readonly AppSettings Settings;
        public readonly LinkBase Link;
        public Icon AppIcon;
        public readonly bool[] HotkeyOk = { true, true, true, true };

        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly Flyout flyout;
        readonly Osd osd;
        readonly HotkeyWindow hot;
        readonly SynchronizationContext ui;
        SettingsForm settingsForm;

        LinkState state = LinkState.Starting;
        string devName = "";
        BudsStatus status = new BudsStatus();
        IntPtr lastHicon = IntPtr.Zero;
        ToolStripMenuItem headItem, ancItem, ambItem, offItem;

        public Flyout FlyoutForm { get { return flyout; } }
        public Osd OsdForm { get { return osd; } }

        public TrayApp(LinkBase link, AppSettings settings, bool showOnStart, bool headless = false)
        {
            Link = link;
            Settings = settings;
            if (SynchronizationContext.Current == null)
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            ui = SynchronizationContext.Current;
            try { AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            flyout = new Flyout(this);
            osd = new Osd();
            menu = BuildMenu();

            if (!headless)
            {
                tray = new NotifyIcon { ContextMenuStrip = menu, Text = "Nopp" };
                tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) TrayClick(); };
                hot = new HotkeyWindow();
                hot.Pressed += OnHotkey;
                ApplyHotkeys();
                SystemEvents.UserPreferenceChanged += OnPrefChanged;
            }

            Link.PreferredAddress = Settings.DeviceAddress;
            Link.StateChanged += (s, n) => ui.Post(_ => OnState(s, n), null);
            Link.StatusChanged += (st, k) => ui.Post(_ => OnStatus(st, k), null);
            RefreshVisuals();
            if (tray != null) tray.Visible = true;
            Link.Start();

            if (showOnStart && !headless)
            {
                var t = new System.Windows.Forms.Timer { Interval = 450 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); ShowFlyout(); };
                t.Start();
            }
        }

        public static string StateText(LinkState s)
        {
            switch (s)
            {
                case LinkState.Starting: return "Démarrage…";
                case LinkState.NoDevice: return "Aucuns Buds associés";
                case LinkState.Waiting: return "En attente des écouteurs";
                case LinkState.Connecting: return "Connexion…";
                case LinkState.Connected: return "Connectés";
                case LinkState.Failed: return "Liaison impossible";
                case LinkState.Unavailable: return "Bluetooth indisponible";
            }
            return "";
        }

        public static void OpenBluetoothSettings()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
        }

        string DisplayName { get { return BtDevice.CleanName(devName); } }
        bool Connected { get { return state == LinkState.Connected; } }

        // ---------- Événements de la liaison ----------

        void OnState(LinkState s, string name)
        {
            bool wasConnected = Connected;
            state = s;
            devName = name;
            if (!Connected) status = new BudsStatus();
            if (wasConnected != Connected) Log.Write("État : " + StateText(s));
            RefreshVisuals();
        }

        void OnStatus(BudsStatus st, ChangeKind kind)
        {
            status = st;
            RefreshVisuals();
            if (kind == ChangeKind.ModeFromBuds && Settings.ShowOsd && !flyout.Visible)
                osd.Flash(st.Mode, Theme.ModeName(st.Mode), DisplayName, false);
        }

        void OnPrefChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            ui.Post(_ => RefreshTrayIcon(), null);
        }

        void RefreshVisuals()
        {
            RefreshTrayIcon();
            if (tray != null) tray.Text = Tooltip();
            flyout.UpdateView(state, devName, status, Settings.CycleKey);
        }

        void RefreshTrayIcon()
        {
            if (tray == null) return;
            int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var bmp = Theme.TrayBitmap(status.Mode, Connected && status.ModeKnown, size))
            {
                IntPtr h = bmp.GetHicon();
                tray.Icon = Icon.FromHandle(h);
                if (lastHicon != IntPtr.Zero && Native.IsWindows) Native.DestroyIcon(lastHicon);
                lastHicon = h;
            }
        }

        string Tooltip()
        {
            string t;
            if (Connected)
            {
                t = "Nopp · " + (status.ModeKnown ? Theme.ModeName(status.Mode) : "Connectés");
                var parts = new List<string>();
                if (status.BatteryL > 0 && status.PlacementL != Placement.Disconnected) parts.Add("G " + status.BatteryL + " %");
                if (status.BatteryR > 0 && status.PlacementR != Placement.Disconnected) parts.Add("D " + status.BatteryR + " %");
                if (status.BatteryCase > 0) parts.Add("Boîtier " + status.BatteryCase + " %");
                if (parts.Count > 0) t += "\n" + string.Join(" · ", parts.ToArray());
            }
            else t = "Nopp · " + StateText(state);
            return t.Length > 63 ? t.Substring(0, 63) : t;
        }

        // ---------- Actions ----------

        void TrayClick()
        {
            if (Settings.ClickCycles) Cycle();
            else ToggleFlyout();
        }

        void ToggleFlyout()
        {
            if (flyout.Visible) { flyout.HideFlyout(); return; }
            if ((DateTime.Now - flyout.HiddenAt).TotalMilliseconds < 400) return;
            ShowFlyout();
        }

        public void ShowFlyout()
        {
            flyout.UpdateView(state, devName, status, Settings.CycleKey);
            flyout.ShowFlyout();
        }

        public void PostShow() { ui.Post(_ => ShowFlyout(), null); }

        public void Cycle()
        {
            if (!Connected) { OsdNotConnected(); return; }
            var list = Settings.CycleModes();
            int i = status.ModeKnown ? list.IndexOf(status.Mode) : -1;
            SetMode(list[(i + 1) % list.Count], true);
        }

        public void SetMode(NoiseMode m, bool fromKeyboard)
        {
            if (!Connected) { if (fromKeyboard) OsdNotConnected(); return; }
            bool ok = Link.SetMode(m);
            if (ok && fromKeyboard && Settings.ShowOsd && !flyout.Visible)
                osd.Flash(m, Theme.ModeName(m), DisplayName, false);
        }

        public void SetAmbient(int level)
        {
            if (Connected) Link.SetAmbientLevel(level);
        }

        void OsdNotConnected()
        {
            if (Settings.ShowOsd) osd.Flash(NoiseMode.Off, "Buds non connectés", StateText(state), true);
        }

        void OnHotkey(int id)
        {
            switch (id)
            {
                case 1: Cycle(); break;
                case 2: SetMode(NoiseMode.Anc, true); break;
                case 3: SetMode(NoiseMode.Ambient, true); break;
                case 4: SetMode(NoiseMode.Off, true); break;
            }
        }

        public void ApplyHotkeys()
        {
            if (hot == null) return;
            hot.UnregisterAll();
            var keys = new[] { Settings.CycleKey, Settings.AncKey, Settings.AmbientKey, Settings.OffKey };
            for (int i = 0; i < 4; i++)
            {
                HotkeyOk[i] = hot.Register(i + 1, keys[i]);
                if (!HotkeyOk[i]) Log.Write("Raccourci déjà pris : " + keys[i]);
            }
        }

        public void SuspendHotkeys()
        {
            if (hot != null) hot.UnregisterAll();
        }

        public void SettingsChanged()
        {
            Settings.Save();
            RefreshVisuals();
        }

        public void ChooseDevice(ulong address)
        {
            Settings.DeviceAddress = address;
            Settings.Save();
            Link.PreferredAddress = address;
            Link.Reconnect();
        }

        public void ShowSettings()
        {
            if (flyout.Visible) flyout.HideFlyout();
            if (settingsForm == null || settingsForm.IsDisposed) settingsForm = new SettingsForm(this);
            if (settingsForm.WindowState == FormWindowState.Minimized) settingsForm.WindowState = FormWindowState.Normal;
            settingsForm.Show();
            settingsForm.Activate();
        }

        void Quit()
        {
            Log.Write("Fermeture");
            try { Link.Stop(); } catch { }
            if (hot != null) hot.Dispose();
            SystemEvents.UserPreferenceChanged -= OnPrefChanged;
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            ExitThread();
        }

        // ---------- Menu clic droit ----------

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip
            {
                Renderer = new DarkRenderer(),
                ShowImageMargin = true,
                Font = Theme.F(9.5f),
                BackColor = Theme.Card,
                ForeColor = Theme.Text
            };
            int gs = Math.Max(16, (int)(16 * Theme.ScaleOf(flyout)));
            m.ImageScalingSize = new Size(gs, gs);
            headItem = new ToolStripMenuItem("Nopp") { Enabled = false };
            ancItem = new ToolStripMenuItem(Theme.ModeName(NoiseMode.Anc), Theme.MenuGlyph(NoiseMode.Anc, gs), (s, e) => SetMode(NoiseMode.Anc, false));
            ambItem = new ToolStripMenuItem(Theme.ModeName(NoiseMode.Ambient), Theme.MenuGlyph(NoiseMode.Ambient, gs), (s, e) => SetMode(NoiseMode.Ambient, false));
            offItem = new ToolStripMenuItem(Theme.ModeName(NoiseMode.Off), Theme.MenuGlyph(NoiseMode.Off, gs), (s, e) => SetMode(NoiseMode.Off, false));
            m.Items.Add(headItem);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(ancItem);
            m.Items.Add(ambItem);
            m.Items.Add(offItem);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Ouvrir le panneau", null, (s, e) => ShowFlyout()));
            m.Items.Add(new ToolStripMenuItem("Réglages…", null, (s, e) => ShowSettings()));
            m.Items.Add(new ToolStripMenuItem("Reconnecter", null, (s, e) => Link.Reconnect()));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Quitter Nopp", null, (s, e) => Quit()));
            m.Opening += (s, e) => UpdateMenu();
            return m;
        }

        void UpdateMenu()
        {
            headItem.Text = DisplayName + "  ·  " + StateText(state);
            var items = new[] { ancItem, ambItem, offItem };
            var modes = new[] { NoiseMode.Anc, NoiseMode.Ambient, NoiseMode.Off };
            for (int i = 0; i < 3; i++)
            {
                items[i].Enabled = Connected;
                items[i].Checked = Connected && status.ModeKnown && status.Mode == modes[i];
                items[i].Font = Theme.F(9.5f, items[i].Checked);
            }
        }
    }

    /// <summary>Fenêtre invisible qui reçoit les raccourcis clavier globaux.</summary>
    sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        public event Action<int> Pressed;
        readonly List<int> ids = new List<int>();

        public HotkeyWindow()
        {
            var cp = new CreateParams();
            if (Native.IsWindows) cp.Parent = new IntPtr(-3); // fenêtre « message seulement »
            try { CreateHandle(cp); } catch (Exception ex) { Log.Write("Fenêtre des raccourcis : " + ex.Message); }
        }

        public bool Register(int id, Hotkey hk)
        {
            if (hk.IsEmpty) return true;
            if (!Native.IsWindows || Handle == IntPtr.Zero) return true;
            bool ok = false;
            try { ok = Native.RegisterHotKey(Handle, id, hk.Mods | 0x4000, (int)hk.Key); } catch { }
            if (ok) ids.Add(id);
            return ok;
        }

        public void UnregisterAll()
        {
            foreach (var id in ids)
                try { Native.UnregisterHotKey(Handle, id); } catch { }
            ids.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                var h = Pressed;
                if (h != null) h(m.WParam.ToInt32());
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterAll();
            try { DestroyHandle(); } catch { }
        }
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Theme.Card2; } }
        public override Color MenuItemBorder { get { return Theme.Card2; } }
        public override Color MenuBorder { get { return Theme.Line; } }
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color SeparatorDark { get { return Theme.Line; } }
        public override Color SeparatorLight { get { return Theme.Card; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Card2; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Card2; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Card2; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Card2; } }
        public override Color CheckBackground { get { return Theme.Mix(Theme.Card, Theme.Anc, 0.22f); } }
        public override Color CheckSelectedBackground { get { return Theme.Mix(Theme.Card2, Theme.Anc, 0.3f); } }
        public override Color CheckPressedBackground { get { return Theme.Mix(Theme.Card2, Theme.Anc, 0.3f); } }
        public override Color ButtonSelectedBorder { get { return Theme.Line; } }
    }

    sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Sub;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Sub;
            base.OnRenderArrow(e);
        }
    }
}
