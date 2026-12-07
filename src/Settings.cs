using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Nopp
{
    public struct Hotkey
    {
        public const int Alt = 1, Ctrl = 2, Shift = 4, Win = 8;

        public int Mods;
        public Keys Key;

        public Hotkey(int mods, Keys key) { Mods = mods; Key = key; }

        public bool IsEmpty { get { return Key == Keys.None; } }

        public static readonly Hotkey None = new Hotkey(0, Keys.None);

        public List<string> Parts()
        {
            var p = new List<string>();
            if (IsEmpty) return p;
            if ((Mods & Ctrl) != 0) p.Add("Ctrl");
            if ((Mods & Alt) != 0) p.Add("Alt");
            if ((Mods & Shift) != 0) p.Add("Maj");
            if ((Mods & Win) != 0) p.Add("Win");
            p.Add(KeyName(Key));
            return p;
        }

        public override string ToString()
        {
            return IsEmpty ? "Aucun" : string.Join(" + ", Parts().ToArray());
        }

        public static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)k - (int)Keys.D0).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Pavé " + ((int)k - (int)Keys.NumPad0);
            switch (k)
            {
                case Keys.Space: return "Espace";
                case Keys.Enter: return "Entrée";
                case Keys.Up: return "Haut";
                case Keys.Down: return "Bas";
                case Keys.Left: return "Gauche";
                case Keys.Right: return "Droite";
                case Keys.PageUp: return "Page préc.";
                case Keys.PageDown: return "Page suiv.";
                case Keys.Home: return "Début";
                case Keys.End: return "Fin";
                case Keys.Insert: return "Inser";
                case Keys.Pause: return "Pause";
                case Keys.Scroll: return "Arrêt défil";
                case Keys.MediaPlayPause: return "Lecture";
                case Keys.Multiply: return "Pavé *";
                case Keys.Add: return "Pavé +";
                case Keys.Subtract: return "Pavé -";
                case Keys.Divide: return "Pavé /";
            }
            return k.ToString();
        }

        public string Serialize() { return Mods + ":" + (int)Key; }

        public static Hotkey Parse(string s, Hotkey fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            var p = s.Split(':');
            int m, k;
            if (p.Length == 2 && int.TryParse(p[0], out m) && int.TryParse(p[1], out k)) return new Hotkey(m, (Keys)k);
            return fallback;
        }
    }

    public sealed class AppSettings
    {
        public ulong DeviceAddress;              // 0 = automatique
        public Hotkey CycleKey = new Hotkey(Hotkey.Ctrl | Hotkey.Alt, Keys.N);
        public Hotkey AncKey = Hotkey.None;
        public Hotkey AmbientKey = Hotkey.None;
        public Hotkey OffKey = Hotkey.None;
        public bool CycleAnc = true, CycleAmbient = true, CycleOff = true;
        public bool ShowOsd = true;
        public bool ClickCycles;

        static string FilePath { get { return Path.Combine(Log.Folder, "settings.ini"); } }

        public List<NoiseMode> CycleModes()
        {
            var l = new List<NoiseMode>();
            if (CycleAnc) l.Add(NoiseMode.Anc);
            if (CycleAmbient) l.Add(NoiseMode.Ambient);
            if (CycleOff) l.Add(NoiseMode.Off);
            if (l.Count < 2) l = new List<NoiseMode> { NoiseMode.Anc, NoiseMode.Ambient, NoiseMode.Off };
            return l;
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                string v;
                ulong addr;
                if (d.TryGetValue("device", out v) && ulong.TryParse(v, out addr)) s.DeviceAddress = addr;
                if (d.TryGetValue("cycle", out v)) s.CycleKey = Hotkey.Parse(v, s.CycleKey);
                if (d.TryGetValue("anc", out v)) s.AncKey = Hotkey.Parse(v, s.AncKey);
                if (d.TryGetValue("ambient", out v)) s.AmbientKey = Hotkey.Parse(v, s.AmbientKey);
                if (d.TryGetValue("off", out v)) s.OffKey = Hotkey.Parse(v, s.OffKey);
                if (d.TryGetValue("cycleAnc", out v)) s.CycleAnc = v == "1";
                if (d.TryGetValue("cycleAmbient", out v)) s.CycleAmbient = v == "1";
                if (d.TryGetValue("cycleOff", out v)) s.CycleOff = v == "1";
                if (d.TryGetValue("osd", out v)) s.ShowOsd = v == "1";
                if (d.TryGetValue("clickCycles", out v)) s.ClickCycles = v == "1";
            }
            catch (Exception ex) { Log.Write("Lecture des réglages : " + ex.Message); }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Log.Folder);
                var sb = new StringBuilder();
                sb.AppendLine("device=" + DeviceAddress);
                sb.AppendLine("cycle=" + CycleKey.Serialize());
                sb.AppendLine("anc=" + AncKey.Serialize());
                sb.AppendLine("ambient=" + AmbientKey.Serialize());
                sb.AppendLine("off=" + OffKey.Serialize());
                sb.AppendLine("cycleAnc=" + (CycleAnc ? 1 : 0));
                sb.AppendLine("cycleAmbient=" + (CycleAmbient ? 1 : 0));
                sb.AppendLine("cycleOff=" + (CycleOff ? 1 : 0));
                sb.AppendLine("osd=" + (ShowOsd ? 1 : 0));
                sb.AppendLine("clickCycles=" + (ClickCycles ? 1 : 0));
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { Log.Write("Écriture des réglages : " + ex.Message); }
        }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "Nopp";

        static string Command { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        public static bool IsEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    var v = k == null ? null : k.GetValue(Name) as string;
                    return v != null && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(Name, Command);
                    else if (k.GetValue(Name) != null) k.DeleteValue(Name);
                }
            }
            catch (Exception ex) { Log.Write("Démarrage automatique : " + ex.Message); }
        }
    }
}
