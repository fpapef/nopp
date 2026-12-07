using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace Nopp
{
    public sealed class BtDevice
    {
        public ulong Address;
        public string Name = "";
        public bool Connected;
        public uint ClassOfDevice;

        public string AddressText
        {
            get
            {
                var parts = new string[6];
                for (int i = 0; i < 6; i++) parts[5 - i] = ((Address >> (8 * i)) & 0xFF).ToString("X2");
                return string.Join(":", parts);
            }
        }

        /// <summary>« Galaxy Buds2 Pro (5A3F) » devient « Galaxy Buds2 Pro ».</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Galaxy Buds2 Pro";
            int p = name.LastIndexOf(" (", StringComparison.Ordinal);
            if (p > 0 && name.EndsWith(")")) return name.Substring(0, p);
            return name;
        }
    }

    /// <summary>Accès à la pile Bluetooth de Windows (appareils associés).</summary>
    static class Bt
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SEARCH_PARAMS
        {
            public int dwSize;
            public int fReturnAuthenticated;
            public int fReturnRemembered;
            public int fReturnUnknown;
            public int fReturnConnected;
            public int fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEMTIME
        {
            public ushort a, b, c, d, e, f, g, h;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVICE_INFO
        {
            public int dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            public int fConnected;
            public int fRemembered;
            public int fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [DllImport("bthprops.cpl", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr BluetoothFindFirstDevice(ref SEARCH_PARAMS p, ref DEVICE_INFO info);

        [DllImport("bthprops.cpl", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool BluetoothFindNextDevice(IntPtr h, ref DEVICE_INFO info);

        [DllImport("bthprops.cpl", SetLastError = true)]
        static extern bool BluetoothFindDeviceClose(IntPtr h);

        static DEVICE_INFO NewInfo()
        {
            var info = new DEVICE_INFO();
            info.dwSize = Marshal.SizeOf(typeof(DEVICE_INFO));
            info.szName = "";
            return info;
        }

        public static List<BtDevice> ListPaired()
        {
            var list = new List<BtDevice>();
            var p = new SEARCH_PARAMS();
            p.dwSize = Marshal.SizeOf(typeof(SEARCH_PARAMS));
            p.fReturnAuthenticated = 1;
            p.fReturnRemembered = 1;
            p.fReturnConnected = 1;
            p.fReturnUnknown = 0;
            p.fIssueInquiry = 0;
            p.cTimeoutMultiplier = 0;
            p.hRadio = IntPtr.Zero;

            var info = NewInfo();
            IntPtr h = BluetoothFindFirstDevice(ref p, ref info);
            if (h == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                if (err == 259) return list; // ERROR_NO_MORE_ITEMS : aucun appareil associé
                throw new Win32Exception(err);
            }
            try
            {
                do
                {
                    bool dup = false;
                    foreach (var d in list) if (d.Address == info.Address) { d.Connected |= info.fConnected != 0; dup = true; }
                    if (!dup)
                        list.Add(new BtDevice
                        {
                            Address = info.Address,
                            Name = info.szName ?? "",
                            Connected = info.fConnected != 0,
                            ClassOfDevice = info.ulClassofDevice
                        });
                    info = NewInfo();
                } while (BluetoothFindNextDevice(h, ref info));
            }
            finally
            {
                BluetoothFindDeviceClose(h);
            }
            return list;
        }

        public static List<BtDevice> ListPairedBuds()
        {
            var all = ListPaired();
            var buds = new List<BtDevice>();
            foreach (var d in all)
                if (d.Name.IndexOf("buds", StringComparison.OrdinalIgnoreCase) >= 0) buds.Add(d);
            return buds;
        }
    }

    /// <summary>Adresse de socket Bluetooth Windows (SOCKADDR_BTH, 30 octets).</summary>
    sealed class BthEndPoint : EndPoint
    {
        public const AddressFamily Family = (AddressFamily)32;
        public readonly ulong Address;
        public readonly Guid Service;
        public readonly int Port;

        public BthEndPoint(ulong address, Guid service, int port = 0)
        {
            Address = address;
            Service = service;
            Port = port;
        }

        public override AddressFamily AddressFamily { get { return Family; } }

        public override SocketAddress Serialize()
        {
            var sa = new SocketAddress(Family, 30);
            for (int i = 0; i < 8; i++) sa[2 + i] = (byte)((Address >> (8 * i)) & 0xFF);
            var g = Service.ToByteArray();
            for (int i = 0; i < 16; i++) sa[10 + i] = g[i];
            for (int i = 0; i < 4; i++) sa[26 + i] = (byte)((Port >> (8 * i)) & 0xFF);
            return sa;
        }

        public override EndPoint Create(SocketAddress sa)
        {
            ulong a = 0;
            for (int i = 0; i < 8; i++) a |= (ulong)sa[2 + i] << (8 * i);
            var g = new byte[16];
            for (int i = 0; i < 16; i++) g[i] = sa[10 + i];
            int port = 0;
            for (int i = 0; i < 4; i++) port |= sa[26 + i] << (8 * i);
            return new BthEndPoint(a, new Guid(g), port);
        }
    }

    public enum LinkState { Starting, NoDevice, Waiting, Connecting, Connected, Failed, Unavailable }

    public abstract class LinkBase
    {
        public event Action<LinkState, string> StateChanged;
        public event Action<BudsStatus, ChangeKind> StatusChanged;

        public volatile LinkState State = LinkState.Starting;
        public string DeviceName = "";
        public ulong PreferredAddress;

        public abstract void Start();
        public abstract void Stop();
        public abstract void Reconnect();
        public abstract bool SetMode(NoiseMode m);
        public abstract bool SetAmbientLevel(int level);
        public abstract List<BtDevice> Devices(bool refresh);

        protected void SetState(LinkState s, string name)
        {
            if (State == s && DeviceName == name) return;
            State = s;
            DeviceName = name ?? "";
            var h = StateChanged;
            if (h != null) h(s, DeviceName);
        }

        protected void RaiseStatus(BudsStatus st, ChangeKind k)
        {
            var h = StatusChanged;
            if (h != null) h(st, k);
        }
    }

    /// <summary>Liaison réelle avec les écouteurs, via le canal série Bluetooth (RFCOMM).</summary>
    public sealed class RealLink : LinkBase
    {
        static readonly Guid SppService = new Guid("2e73a4ad-332d-41fc-90e2-16bef06523f2");

        Thread thread;
        volatile bool running;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object sockLock = new object(), sessionLock = new object(), devLock = new object(), writeLock = new object();
        Socket sock;
        Session session;
        List<BtDevice> devices = new List<BtDevice>();
        int failures;
        string lastDeviceSig = "";

        public override void Start()
        {
            running = true;
            thread = new Thread(Run) { IsBackground = true, Name = "Nopp.Link" };
            thread.Start();
        }

        public override void Stop()
        {
            running = false;
            CloseSocket();
            wake.Set();
        }

        public override void Reconnect()
        {
            failures = 0;
            CloseSocket();
            wake.Set();
        }

        public override List<BtDevice> Devices(bool refresh)
        {
            if (refresh)
            {
                try
                {
                    var fresh = Bt.ListPairedBuds();
                    lock (devLock) devices = fresh;
                }
                catch (Exception ex) { Log.Write("Liste Bluetooth : " + ex.Message); }
            }
            lock (devLock) return new List<BtDevice>(devices);
        }

        public override bool SetMode(NoiseMode m)
        {
            Session s;
            lock (sessionLock) s = session;
            if (s == null) return false;
            try { s.SetMode(m); return true; }
            catch (Exception ex) { Log.Write("Envoi du mode : " + ex.Message); CloseSocket(); return false; }
        }

        public override bool SetAmbientLevel(int level)
        {
            Session s;
            lock (sessionLock) s = session;
            if (s == null) return false;
            try { s.SetAmbientLevel(level); return true; }
            catch (Exception ex) { Log.Write("Envoi du volume ambiant : " + ex.Message); CloseSocket(); return false; }
        }

        void Wait(int ms) { wake.WaitOne(ms); }

        BtDevice Choose(List<BtDevice> buds)
        {
            if (PreferredAddress != 0)
            {
                foreach (var d in buds) if (d.Address == PreferredAddress) return d;
            }
            foreach (var d in buds) if (d.Connected) return d;
            return buds.Count > 0 ? buds[0] : null;
        }

        void Run()
        {
            Log.Write("Démarrage de la liaison");
            while (running)
            {
                List<BtDevice> buds;
                try { buds = Bt.ListPairedBuds(); }
                catch (Exception ex)
                {
                    Log.Write("Bluetooth indisponible : " + ex.Message);
                    SetState(LinkState.Unavailable, "");
                    Wait(5000);
                    continue;
                }
                lock (devLock) devices = buds;
                string sig = "";
                foreach (var d in buds) sig += d.Name + " [" + d.AddressText + "] " + (d.Connected ? "connecté" : "non connecté") + " ; ";
                if (sig != lastDeviceSig) { lastDeviceSig = sig; Log.Write("Buds associés : " + (sig.Length > 0 ? sig : "aucun")); }

                var target = Choose(buds);
                if (target == null)
                {
                    failures = 0;
                    SetState(LinkState.NoDevice, "");
                    Wait(3000);
                    continue;
                }
                if (!target.Connected)
                {
                    failures = 0;
                    SetState(LinkState.Waiting, target.Name);
                    Wait(2500);
                    continue;
                }

                if (failures < 3) SetState(LinkState.Connecting, target.Name);
                bool hadSession = false;
                try
                {
                    var s = new Socket(BthEndPoint.Family, SocketType.Stream, (ProtocolType)3);
                    lock (sockLock) sock = s;
                    if (!running) break;
                    s.Connect(new BthEndPoint(target.Address, SppService));
                    Log.Write("Connecté à " + target.Name + " (" + target.AddressText + ")");
                    failures = 0;
                    hadSession = true;
                    RunSession(s, target);
                }
                catch (Exception ex)
                {
                    if (running && !hadSession)
                    {
                        failures++;
                        Log.Write("Échec de connexion n°" + failures + " : " + ex.Message);
                    }
                    else if (running)
                    {
                        Log.Write("Liaison interrompue : " + ex.Message);
                    }
                }
                finally
                {
                    CloseSocket();
                    lock (sessionLock) session = null;
                }
                if (!running) break;

                if (hadSession) SetState(LinkState.Waiting, target.Name);
                else if (failures >= 3) SetState(LinkState.Failed, target.Name);
                Wait(hadSession ? 1500 : Math.Min(2500 * failures, 12000));
            }
            Log.Write("Liaison arrêtée");
        }

        void RunSession(Socket s, BtDevice dev)
        {
            var ns = new NetworkStream(s, false);
            var sess = new Session(bytes => { lock (writeLock) ns.Write(bytes, 0, bytes.Length); });
            sess.Trace = Log.Write;
            sess.Changed += (st, k) => RaiseStatus(st, k);
            lock (sessionLock) session = sess;
            RaiseStatus(sess.Snapshot(), ChangeKind.Status);
            SetState(LinkState.Connected, dev.Name);

            var buf = new byte[4096];
            while (running)
            {
                int n = ns.Read(buf, 0, buf.Length);
                if (n <= 0) break;
                sess.Feed(buf, n);
            }
            Log.Write("Liaison fermée par les écouteurs");
        }

        void CloseSocket()
        {
            Socket s;
            lock (sockLock) { s = sock; sock = null; }
            if (s == null) return;
            try { s.Shutdown(SocketShutdown.Both); } catch { }
            try { s.Close(); } catch { }
        }
    }

    /// <summary>Écouteurs simulés, pour les aperçus et les essais sans Bluetooth.</summary>
    public sealed class DemoLink : LinkBase
    {
        readonly bool instant;
        readonly BudsStatus st = new BudsStatus
        {
            BatteryL = 82, BatteryR = 79, BatteryCase = 64,
            PlacementL = Placement.Wearing, PlacementR = Placement.Wearing,
            ModeKnown = true, Mode = NoiseMode.Anc, AmbientVolume = 3, Revision = 13,
            AmbientCustomOn = false, AmbientLeft = 2, AmbientRight = 2, AmbientTone = 2
        };
        Timer timer;

        public DemoLink(bool instant) { this.instant = instant; }

        public BudsStatus Status { get { return st; } }

        public override void Start()
        {
            if (instant)
            {
                SetState(LinkState.Connected, "Galaxy Buds2 Pro (5A3F)");
                RaiseStatus(st.Clone(), ChangeKind.Status);
                return;
            }
            SetState(LinkState.Connecting, "Galaxy Buds2 Pro (5A3F)");
            timer = new Timer(_ =>
            {
                SetState(LinkState.Connected, "Galaxy Buds2 Pro (5A3F)");
                RaiseStatus(st.Clone(), ChangeKind.Status);
            }, null, 1200, Timeout.Infinite);
        }

        public void Force(LinkState s) { SetState(s, "Galaxy Buds2 Pro (5A3F)"); }

        public override void Stop() { if (timer != null) timer.Dispose(); }
        public override void Reconnect() { Start(); }

        public override bool SetMode(NoiseMode m)
        {
            if (State != LinkState.Connected) return false;
            st.Mode = m;
            RaiseStatus(st.Clone(), ChangeKind.Local);
            return true;
        }

        public override bool SetAmbientLevel(int level)
        {
            if (State != LinkState.Connected) return false;
            st.ExtraHighAmbient = level >= 3;
            st.AmbientCustomOn = level != 2;
            st.AmbientLeft = st.AmbientRight = level;
            RaiseStatus(st.Clone(), ChangeKind.Local);
            return true;
        }

        public override List<BtDevice> Devices(bool refresh)
        {
            return new List<BtDevice>
            {
                new BtDevice { Address = 0x64037F2E5A3F, Name = "Galaxy Buds2 Pro (5A3F)", Connected = true }
            };
        }
    }

    static class Log
    {
        static readonly object gate = new object();

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nopp"); }
        }

        public static string FilePath { get { return Path.Combine(Folder, "nopp.log"); } }

        public static void Write(string msg)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Folder);
                    var f = new FileInfo(FilePath);
                    if (f.Exists && f.Length > 256 * 1024)
                    {
                        var old = FilePath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
                }
            }
            catch { }
        }
    }
}
