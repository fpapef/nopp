using System;
using System.Collections.Generic;

namespace Nopp
{
    public enum NoiseMode { Off = 0, Anc = 1, Ambient = 2 }

    public enum Placement { Unknown = -1, Disconnected = 0, Wearing = 1, Idle = 2, Case = 3, ClosedCase = 4 }

    public enum ChangeKind { None, Status, ModeFromBuds, Ack, Local }

    /// <summary>Identifiants des messages du protocole série des Galaxy Buds.</summary>
    public static class MsgId
    {
        public const byte Ack = 66;
        public const byte StatusUpdated = 96;
        public const byte ExtendedStatusUpdated = 97;
        public const byte NoiseControlsUpdate = 119;
        public const byte NoiseControls = 120;
        public const byte CustomizeAmbient = 130;
        public const byte AmbientVolume = 132;
        public const byte ManagerInfo = 136;
        public const byte ExtraHighAmbient = 150;
    }

    /// <summary>CRC-16 (polynôme 0x1021, valeur initiale 0) utilisé par les Buds.</summary>
    public static class Crc16
    {
        static readonly ushort[] Table = BuildTable();

        static ushort[] BuildTable()
        {
            var t = new ushort[256];
            for (int i = 0; i < 256; i++)
            {
                int c = i << 8;
                for (int j = 0; j < 8; j++)
                    c = (c & 0x8000) != 0 ? (c << 1) ^ 0x1021 : c << 1;
                t[i] = (ushort)(c & 0xFFFF);
            }
            return t;
        }

        public static ushort Compute(byte[] data, int offset, int count)
        {
            int crc = 0;
            for (int i = offset; i < offset + count; i++)
                crc = (Table[((crc >> 8) ^ data[i]) & 0xFF] ^ (crc << 8)) & 0xFFFF;
            return (ushort)crc;
        }
    }

    /// <summary>
    /// Trame : FD | taille (2 octets, little-endian) | id | données | CRC16 (LE) | DD.
    /// La taille compte l'id, les données et le CRC.
    /// </summary>
    public sealed class Frame
    {
        public const byte Som = 0xFD;
        public const byte Eom = 0xDD;

        public byte Id;
        public byte[] Payload = new byte[0];
        public bool IsFragment;

        public static byte[] Encode(byte id, params byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            int size = 1 + payload.Length + 2;
            var buf = new byte[size + 4];
            buf[0] = Som;
            buf[1] = (byte)(size & 0xFF);
            buf[2] = (byte)((size >> 8) & 0x03);
            buf[3] = id;
            Array.Copy(payload, 0, buf, 4, payload.Length);
            ushort crc = Crc16.Compute(buf, 3, 1 + payload.Length);
            buf[4 + payload.Length] = (byte)(crc & 0xFF);
            buf[5 + payload.Length] = (byte)(crc >> 8);
            buf[buf.Length - 1] = Eom;
            return buf;
        }
    }

    /// <summary>Découpe le flux d'octets reçu en trames valides.</summary>
    public sealed class FrameParser
    {
        readonly List<byte> buf = new List<byte>();
        public int Dropped;

        public List<Frame> Feed(byte[] data, int offset, int count)
        {
            for (int i = offset; i < offset + count; i++) buf.Add(data[i]);
            var result = new List<Frame>();

            while (true)
            {
                int start = buf.IndexOf(Frame.Som);
                if (start < 0) { Dropped += buf.Count; buf.Clear(); break; }
                if (start > 0) { Dropped += start; buf.RemoveRange(0, start); }
                if (buf.Count < 3) break;

                int header = buf[1] | (buf[2] << 8);
                int size = header & 0x3FF;
                if (size < 3) { DropOne(); continue; }
                int total = size + 4;
                if (buf.Count < total) break;
                if (buf[total - 1] != Frame.Eom) { DropOne(); continue; }

                var raw = buf.GetRange(0, total).ToArray();
                ushort crc = Crc16.Compute(raw, 3, size - 2);
                ushort got = (ushort)(raw[total - 3] | (raw[total - 2] << 8));
                if (crc != got) { DropOne(); continue; }

                var f = new Frame
                {
                    Id = raw[3],
                    Payload = new byte[size - 3],
                    IsFragment = (header & 0x2000) != 0
                };
                Array.Copy(raw, 4, f.Payload, 0, size - 3);
                buf.RemoveRange(0, total);
                result.Add(f);
            }

            if (buf.Count > 8192) { Dropped += buf.Count; buf.Clear(); }
            return result;
        }

        void DropOne()
        {
            Dropped++;
            buf.RemoveAt(0);
        }
    }

    /// <summary>État connu des écouteurs (batteries, port, mode).</summary>
    public sealed class BudsStatus
    {
        public int BatteryL = -1, BatteryR = -1, BatteryCase = -1;
        public Placement PlacementL = Placement.Unknown, PlacementR = Placement.Unknown;
        public bool ChargingL, ChargingR, ChargingCase;
        public bool ModeKnown;
        public NoiseMode Mode = NoiseMode.Off;
        public int AmbientVolume = -1;
        public bool ExtraHighAmbient;
        public bool AmbientCustomOn;
        public int AmbientLeft = -1, AmbientRight = -1, AmbientTone = -1;
        public int Revision = -1;

        /// <summary>
        /// Niveau du son ambiant des Buds2 Pro, de 0 à 4 (−2, −1, normal, +1, +2).
        /// Il passe par le « son ambiant personnalisé » ; +1 et +2 demandent l'option « très fort ».
        /// </summary>
        public int AmbientLevel
        {
            get
            {
                if (AmbientLeft < 0) return -1;
                if (!AmbientCustomOn) return 2;
                int lvl = (AmbientLeft + AmbientRight + 1) / 2;
                if (lvl < 0) lvl = 0;
                if (lvl > 4) lvl = 4;
                if (!ExtraHighAmbient && lvl > 2) lvl = 2;
                return lvl;
            }
        }

        public BudsStatus Clone() { return (BudsStatus)MemberwiseClone(); }

        static Placement P(int v) { return v >= 0 && v <= 4 ? (Placement)v : Placement.Unknown; }

        void SetCharging(byte b)
        {
            ChargingL = (b & 16) != 0;
            ChargingR = (b & 4) != 0;
            ChargingCase = (b & 1) != 0;
        }

        public ChangeKind Apply(Frame f)
        {
            var p = f.Payload;
            switch (f.Id)
            {
                case MsgId.ExtendedStatusUpdated:
                    if (p.Length < 8) return ChangeKind.None;
                    Revision = p[0];
                    BatteryL = p[2];
                    BatteryR = p[3];
                    PlacementL = P(p[6] >> 4);
                    PlacementR = P(p[6] & 0x0F);
                    BatteryCase = p[7];
                    if (p.Length > 12 && p[12] <= 2) { Mode = (NoiseMode)p[12]; ModeKnown = true; }
                    if (p.Length > 23) AmbientVolume = p[23];
                    if (p.Length > 31)
                    {
                        AmbientCustomOn = p[29] == 1;
                        AmbientLeft = p[30] >> 4;
                        AmbientRight = p[30] & 0x0F;
                        AmbientTone = p[31];
                    }
                    // Champs propres aux Buds2 Pro, selon la révision du micrologiciel.
                    if (Revision >= 11 && p.Length > 43) SetCharging(p[43]);
                    if (Revision >= 13 && p.Length > 45) ExtraHighAmbient = p[45] == 1;
                    return ChangeKind.Status;

                case MsgId.StatusUpdated:
                    if (p.Length < 7) return ChangeKind.None;
                    BatteryL = p[1];
                    BatteryR = p[2];
                    PlacementL = P(p[5] >> 4);
                    PlacementR = P(p[5] & 0x0F);
                    BatteryCase = p[6];
                    if (p.Length > 7 && Revision >= 11) SetCharging(p[7]);
                    return ChangeKind.Status;

                case MsgId.NoiseControlsUpdate:
                    if (p.Length < 1 || p[0] > 2) return ChangeKind.None;
                    bool changed = !ModeKnown || Mode != (NoiseMode)p[0];
                    Mode = (NoiseMode)p[0];
                    ModeKnown = true;
                    return changed ? ChangeKind.ModeFromBuds : ChangeKind.Status;

                case MsgId.Ack:
                    if (p.Length < 2) return ChangeKind.None;
                    if (p[0] == MsgId.NoiseControls && p[1] <= 2)
                    {
                        Mode = (NoiseMode)p[1];
                        ModeKnown = true;
                        return ChangeKind.Ack;
                    }
                    if (p[0] == MsgId.AmbientVolume) { AmbientVolume = p[1]; return ChangeKind.Ack; }
                    if (p[0] == MsgId.ExtraHighAmbient) { ExtraHighAmbient = p[1] == 1; return ChangeKind.Ack; }
                    if (p[0] == MsgId.CustomizeAmbient && p.Length >= 5)
                    {
                        AmbientCustomOn = p[1] == 1;
                        AmbientLeft = p[2];
                        AmbientRight = p[3];
                        AmbientTone = p[4];
                        return ChangeKind.Ack;
                    }
                    return ChangeKind.None;
            }
            return ChangeKind.None;
        }
    }

    /// <summary>Une session ouverte avec les écouteurs : lit les trames, tient l'état, envoie les ordres.</summary>
    public sealed class Session
    {
        readonly Action<byte[]> write;
        readonly FrameParser parser = new FrameParser();
        readonly BudsStatus status = new BudsStatus();
        readonly object gate = new object();

        public event Action<BudsStatus, ChangeKind> Changed;
        public Action<string> Trace;
        bool firstStatusLogged;

        public Session(Action<byte[]> write) { this.write = write; }

        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", " "); }

        void T(string msg) { var t = Trace; if (t != null) t(msg); }

        public BudsStatus Snapshot() { lock (gate) return status.Clone(); }

        public void Feed(byte[] data, int count)
        {
            foreach (var f in parser.Feed(data, 0, count))
            {
                if (f.IsFragment) continue;
                if (f.Id == MsgId.ExtendedStatusUpdated && !firstStatusLogged)
                {
                    firstStatusLogged = true;
                    T("État complet reçu : " + Hex(f.Payload));
                }
                else if (f.Id == MsgId.Ack || f.Id == MsgId.NoiseControlsUpdate)
                {
                    T("Reçu " + f.Id + " : " + Hex(f.Payload));
                }
                ChangeKind kind;
                BudsStatus snap;
                lock (gate)
                {
                    kind = status.Apply(f);
                    snap = status.Clone();
                }
                // Les écouteurs attendent qu'on se présente après leur état complet.
                if (f.Id == MsgId.ExtendedStatusUpdated) Send(MsgId.ManagerInfo, 1, 1, 34);
                if (kind != ChangeKind.None) Raise(snap, kind);
            }
        }

        public void Send(byte id, params byte[] payload)
        {
            T("Envoi " + id + " : " + Hex(payload ?? new byte[0]));
            write(Frame.Encode(id, payload));
        }

        public void SetMode(NoiseMode m)
        {
            Send(MsgId.NoiseControls, (byte)m);
            BudsStatus snap;
            lock (gate)
            {
                status.Mode = m;
                status.ModeKnown = true;
                snap = status.Clone();
            }
            Raise(snap, ChangeKind.Local);
        }

        /// <summary>
        /// Niveau 0 à 4 (−2, −1, normal, +1, +2), appliqué aux deux écouteurs.
        /// « Normal » rend la main au réglage d'origine de Samsung.
        /// </summary>
        public void SetAmbientLevel(int level)
        {
            if (level < 0) level = 0;
            if (level > 4) level = 4;
            bool extra = level >= 3;
            int tone;
            bool extraNow;
            lock (gate)
            {
                tone = status.AmbientTone >= 0 && status.AmbientTone <= 4 ? status.AmbientTone : 2;
                extraNow = status.ExtraHighAmbient;
            }
            if (extra != extraNow) Send(MsgId.ExtraHighAmbient, (byte)(extra ? 1 : 0));
            if (level == 2) Send(MsgId.CustomizeAmbient, 0, 2, 2, (byte)tone);
            else Send(MsgId.CustomizeAmbient, 1, (byte)level, (byte)level, (byte)tone);
            BudsStatus snap;
            lock (gate)
            {
                status.ExtraHighAmbient = extra;
                status.AmbientCustomOn = level != 2;
                status.AmbientLeft = status.AmbientRight = level;
                status.AmbientTone = tone;
                snap = status.Clone();
            }
            Raise(snap, ChangeKind.Local);
        }

        void Raise(BudsStatus s, ChangeKind k)
        {
            var h = Changed;
            if (h != null) h(s, k);
        }
    }
}
