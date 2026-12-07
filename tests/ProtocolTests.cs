using System;
using System.Collections.Generic;
using Nopp;

static class ProtocolTests
{
    static int fails;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "OK   " : "ÉCHEC ") + what);
        if (!ok) fails++;
    }

    static byte[] Hex(string s)
    {
        var parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var b = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++) b[i] = Convert.ToByte(parts[i], 16);
        return b;
    }

    static string ToHex(byte[] b) { return BitConverter.ToString(b).Replace("-", " "); }

    static int Main()
    {
        // Trame réelle d'état complet envoyée par des Galaxy Buds2 Pro (révision 13).
        var real = Hex("FD 31 00 61 0D 04 64 64 01 00 33 58 00 01 BF 22 00 01 46 01 46 01 00 00 03 35 00 03 00 10 01 01 01 01 32 03 01 01 01 00 0C AE 01 00 03 00 01 00 01 01 B6 37 DD");

        // 1. Le CRC calculé doit être celui de la trame réelle.
        ushort crc = Crc16.Compute(real, 3, real.Length - 6);
        Check(crc == 0x37B6, "CRC16 de la trame réelle = 0x" + crc.ToString("X4"));

        // 2. Ré-encoder id + données doit redonner exactement la même trame.
        var payload = new byte[real.Length - 7];
        Array.Copy(real, 4, payload, 0, payload.Length);
        var again = Frame.Encode(0x61, payload);
        Check(ToHex(again) == ToHex(real), "Encodage identique à la trame réelle");

        // 3. Décodage, y compris découpée en morceaux et entourée de bruit.
        var parser = new FrameParser();
        var frames = new List<Frame>();
        var noisy = new List<byte> { 0x00, 0x13, 0xDD };
        noisy.AddRange(real);
        noisy.AddRange(new byte[] { 0xFD, 0x02 });
        var arr = noisy.ToArray();
        for (int i = 0; i < arr.Length; i += 7)
            frames.AddRange(parser.Feed(arr, i, Math.Min(7, arr.Length - i)));
        Check(frames.Count == 1 && frames[0].Id == 0x61 && frames[0].Payload.Length == 46, "Trame retrouvée dans un flux découpé et bruité");

        // 4. Lecture de l'état.
        var st = new BudsStatus();
        var kind = st.Apply(frames[0]);
        Check(kind == ChangeKind.Status, "Message reconnu comme état complet");
        Check(st.BatteryL == 100 && st.BatteryR == 100, "Batteries G/D = 100 %");
        Check(st.BatteryCase == 88, "Batterie boîtier = 88 %");
        Check(st.PlacementL == Placement.Case && st.PlacementR == Placement.Case, "Écouteurs dans le boîtier");
        Check(st.ModeKnown && st.Mode == NoiseMode.Off, "Mode = Désactivé");
        Check(st.AmbientVolume == 3, "Volume ambiant = 3");
        Check(st.ExtraHighAmbient, "Son ambiant très fort activé");
        Check(!st.ChargingL && !st.ChargingR && !st.ChargingCase, "Aucune charge en cours");

        // 5. Ordres envoyés.
        var anc = Frame.Encode(MsgId.NoiseControls, 1);
        Console.WriteLine("     Ordre « réduction de bruit » : " + ToHex(anc));
        Check(anc.Length == 8 && anc[0] == 0xFD && anc[1] == 4 && anc[2] == 0 && anc[3] == 120 && anc[4] == 1 && anc[7] == 0xDD, "Format de l'ordre de mode");
        var back = new FrameParser().Feed(anc, 0, anc.Length);
        Check(back.Count == 1 && back[0].Id == 120 && back[0].Payload[0] == 1, "L'ordre se relit avec un CRC valide");

        // 6. Session complète : état reçu -> réponse de présentation -> changements.
        var sent = new List<byte[]>();
        var session = new Session(b => sent.Add(b));
        var events = new List<ChangeKind>();
        session.Changed += (s, k) => events.Add(k);
        session.Feed(real, real.Length);
        Check(sent.Count == 1 && sent[0][3] == MsgId.ManagerInfo, "Présentation envoyée après l'état complet");

        // Les écouteurs passent en son ambiant (toucher long).
        var touch = Frame.Encode(MsgId.NoiseControlsUpdate, 2);
        session.Feed(touch, touch.Length);
        Check(events[events.Count - 1] == ChangeKind.ModeFromBuds && session.Snapshot().Mode == NoiseMode.Ambient, "Changement depuis les écouteurs détecté");

        // Accusé de réception après un ordre.
        session.SetMode(NoiseMode.Anc);
        Check(sent[sent.Count - 1][3] == MsgId.NoiseControls && sent[sent.Count - 1][4] == 1, "Ordre réduction de bruit envoyé");
        var ack = Frame.Encode(MsgId.Ack, MsgId.NoiseControls, 1);
        session.Feed(ack, ack.Length);
        Check(session.Snapshot().Mode == NoiseMode.Anc, "Accusé de réception pris en compte");

        // Son ambiant personnalisé lu dans l'état complet : G 3, D 2, tonalité 3, très fort activé.
        var sa = session.Snapshot();
        Check(sa.AmbientCustomOn && sa.AmbientLeft == 3 && sa.AmbientRight == 2 && sa.AmbientTone == 3, "Son ambiant personnalisé lu (G 3, D 2, tonalité 3)");
        Check(sa.AmbientLevel == 3, "Niveau affiché = Fort (+1)");

        // Passage à « Très bas » : coupe le très fort, puis règle les deux côtés à 0 en gardant la tonalité.
        int before = sent.Count;
        session.SetAmbientLevel(0);
        Check(sent.Count == before + 2, "Deux ordres envoyés pour Très bas");
        Check(sent[before][3] == MsgId.ExtraHighAmbient && sent[before][4] == 0, "Très fort désactivé");
        Check(sent[before + 1][3] == MsgId.CustomizeAmbient && sent[before + 1][4] == 1 && sent[before + 1][5] == 0 && sent[before + 1][6] == 0 && sent[before + 1][7] == 3, "Personnalisation 0/0, tonalité gardée");
        Check(session.Snapshot().AmbientLevel == 0, "Niveau affiché = Très bas");

        // Passage à « Max » : active le très fort puis +2 des deux côtés.
        before = sent.Count;
        session.SetAmbientLevel(4);
        Check(sent.Count == before + 2 && sent[before][3] == MsgId.ExtraHighAmbient && sent[before][4] == 1 && sent[before + 1][5] == 4 && sent[before + 1][6] == 4, "Max : très fort + niveau 4");
        Check(session.Snapshot().AmbientLevel == 4, "Niveau affiché = Max");

        // Retour à « Normal » : rend la main au réglage d'origine.
        before = sent.Count;
        session.SetAmbientLevel(2);
        Check(sent[sent.Count - 1][3] == MsgId.CustomizeAmbient && sent[sent.Count - 1][4] == 0, "Normal : personnalisation désactivée");
        Check(session.Snapshot().AmbientLevel == 2, "Niveau affiché = Normal");

        // Accusé de réception des écouteurs pour la personnalisation.
        var ackC = Frame.Encode(MsgId.Ack, MsgId.CustomizeAmbient, 1, 1, 1, 2, 0, 0);
        session.Feed(ackC, ackC.Length);
        Check(session.Snapshot().AmbientLevel == 1, "Accusé de personnalisation lu (niveau Bas)");

        // Mise à jour courte (batteries).
        var shortSt = Frame.Encode(MsgId.StatusUpdated, 13, 57, 61, 1, 0, 0x11, 40, 0x10);
        session.Feed(shortSt, shortSt.Length);
        var s2 = session.Snapshot();
        Check(s2.BatteryL == 57 && s2.BatteryR == 61 && s2.BatteryCase == 40 && s2.PlacementL == Placement.Wearing, "Mise à jour des batteries");
        Check(s2.ChargingL && !s2.ChargingR, "État de charge lu");

        Console.WriteLine(fails == 0 ? "\nTout est bon." : "\n" + fails + " échec(s).");
        return fails == 0 ? 0 : 1;
    }
}
