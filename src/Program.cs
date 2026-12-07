using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Nopp
{
    static class Program
    {
        public const string Version = "1.1";

        [STAThread]
        static int Main(string[] args)
        {
            var list = new List<string>(args);
            int si = list.IndexOf("--shots");
            if (si >= 0)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Shots.Run(list.Count > si + 1 ? list[si + 1] : ".");
                return 0;
            }

            bool demo = list.Contains("--demo");
            bool trayOnly = list.Contains("--tray");

            Mutex mutex = null;
            EventWaitHandle showEvt = null;
            try
            {
                bool created;
                mutex = new Mutex(true, @"Local\Nopp.Instance", out created);
                showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Nopp.Show");
                if (!created)
                {
                    // Nopp tourne déjà : on lui demande d'ouvrir son panneau.
                    showEvt.Set();
                    return 0;
                }
            }
            catch { }

            Native.DpiAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Log.Write("Erreur : " + e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Erreur fatale : " + e.ExceptionObject);
            Log.Write("Nopp " + Version + " démarre" + (demo ? " (démo)" : ""));

            var settings = AppSettings.Load();
            LinkBase link = demo ? (LinkBase)new DemoLink(false) : new RealLink();
            var app = new TrayApp(link, settings, !trayOnly);

            if (showEvt != null)
            {
                var evt = showEvt;
                var t = new Thread(() => { while (true) { evt.WaitOne(); app.PostShow(); } }) { IsBackground = true };
                t.Start();
            }

            Application.Run(app);
            GC.KeepAlive(mutex);
            return 0;
        }
    }

    /// <summary>Captures de l'interface en mode démo (pour vérifier le rendu).</summary>
    static class Shots
    {
        static void Pump()
        {
            for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); }
        }

        static void SaveForm(Form f, string path)
        {
            if (!f.Visible) f.Show();
            Pump();
            f.Activate();
            Pump();
            var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, f.ClientSize);
            bmp.Save(path, ImageFormat.Png);
            bmp.Dispose();
        }

        static void Render(Size size, Action<Graphics> draw, string path)
        {
            using (var bmp = new Bitmap(size.Width, size.Height))
            {
                using (var g = Graphics.FromImage(bmp)) draw(g);
                bmp.Save(path, ImageFormat.Png);
            }
        }

        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            var link = new DemoLink(true);
            var settings = new AppSettings();
            var app = new TrayApp(link, settings, false, true);
            Pump();
            var fl = app.FlyoutForm;
            fl.Location = new Point(40, 40);
            fl.Show();
            Pump();

            Render(fl.ClientSize, fl.Render, Path.Combine(dir, "flyout-anc.png"));
            app.SetMode(NoiseMode.Ambient, false);
            Pump();
            Render(fl.ClientSize, fl.Render, Path.Combine(dir, "flyout-ambient.png"));
            app.SetMode(NoiseMode.Off, false);
            link.Status.ChargingL = true;
            link.Status.BatteryR = 22;
            link.Status.PlacementR = Placement.Idle;
            link.SetAmbientLevel(1);
            app.SetMode(NoiseMode.Off, false);
            Pump();
            Render(fl.ClientSize, fl.Render, Path.Combine(dir, "flyout-off.png"));
            link.Force(LinkState.Waiting);
            Pump();
            Render(fl.ClientSize, fl.Render, Path.Combine(dir, "flyout-waiting.png"));
            link.Force(LinkState.Failed);
            Pump();
            Render(fl.ClientSize, fl.Render, Path.Combine(dir, "flyout-failed.png"));
            fl.Hide();

            var osd = app.OsdForm;
            osd.Set(NoiseMode.Ambient, "Son ambiant", "Galaxy Buds2 Pro", false);
            Render(osd.ClientSize, osd.Render, Path.Combine(dir, "osd-ambient.png"));
            osd.Set(NoiseMode.Anc, "Réduction de bruit", "Galaxy Buds2 Pro", false);
            Render(osd.ClientSize, osd.Render, Path.Combine(dir, "osd-anc.png"));
            osd.Set(NoiseMode.Off, "Buds non connectés", "En attente des écouteurs", true);
            Render(osd.ClientSize, osd.Render, Path.Combine(dir, "osd-off.png"));

            link.Force(LinkState.Connected);
            var sf = new SettingsForm(app);
            sf.StartPosition = FormStartPosition.Manual;
            sf.Location = new Point(20, 20);
            SaveForm(sf, Path.Combine(dir, "settings.png"));
            sf.Close();

            foreach (NoiseMode m in new[] { NoiseMode.Anc, NoiseMode.Ambient, NoiseMode.Off })
            {
                using (var b = Theme.TrayBitmap(m, true, 32)) b.Save(Path.Combine(dir, "tray-" + m + ".png"), ImageFormat.Png);
                using (var b = Theme.TrayBitmap(m, true, 16)) b.Save(Path.Combine(dir, "tray16-" + m + ".png"), ImageFormat.Png);
            }
            using (var b = Theme.TrayBitmap(NoiseMode.Off, false, 32)) b.Save(Path.Combine(dir, "tray-disconnected.png"), ImageFormat.Png);
            Console.WriteLine("Captures enregistrées dans " + dir);
        }
    }
}
