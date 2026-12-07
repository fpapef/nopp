using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using Nopp;

static class NativeTests
{
    static int Main()
    {
        int fails = 0;
        var bt = typeof(BtDevice).Assembly.GetType("Nopp.Bt");
        var sp = bt.GetNestedType("SEARCH_PARAMS", BindingFlags.NonPublic);
        var di = bt.GetNestedType("DEVICE_INFO", BindingFlags.NonPublic);
        int s1 = Marshal.SizeOf(sp), s2 = Marshal.SizeOf(di);
        Console.WriteLine("SEARCH_PARAMS = " + s1 + " (attendu 40 en 64 bits)");
        Console.WriteLine("DEVICE_INFO   = " + s2 + " (attendu 560)");
        if (s1 != 40 || s2 != 560) fails++;
        Console.WriteLine("Décalage Address = " + Marshal.OffsetOf(di, "Address") + " (attendu 8), szName = " + Marshal.OffsetOf(di, "szName") + " (attendu 64)");
        if ((int)Marshal.OffsetOf(di, "Address") != 8 || (int)Marshal.OffsetOf(di, "szName") != 64) fails++;

        var ep = Activator.CreateInstance(typeof(BtDevice).Assembly.GetType("Nopp.BthEndPoint"), new object[] { 0x64037F2E5A3FUL, new Guid("2e73a4ad-332d-41fc-90e2-16bef06523f2"), 0 });
        var sa = (SocketAddress)ep.GetType().GetMethod("Serialize").Invoke(ep, null);
        var b = new byte[sa.Size];
        for (int i = 0; i < sa.Size; i++) b[i] = sa[i];
        Console.WriteLine("SOCKADDR_BTH (" + sa.Size + " o) : " + BitConverter.ToString(b));
        if (sa.Size != 30 || b[0] != 32 || b[2] != 0x3F || b[7] != 0x64 || b[10] != 0xAD) fails++;
        var back = ep.GetType().GetMethod("Create").Invoke(ep, new object[] { sa });
        ulong addr = (ulong)back.GetType().GetField("Address").GetValue(back);
        Guid g = (Guid)back.GetType().GetField("Service").GetValue(back);
        Console.WriteLine("Relu : " + addr.ToString("X") + " / " + g);
        if (addr != 0x64037F2E5A3FUL || g != new Guid("2e73a4ad-332d-41fc-90e2-16bef06523f2")) fails++;

        var d = new BtDevice { Address = 0x64037F2E5A3FUL, Name = "Galaxy Buds2 Pro (5A3F)" };
        Console.WriteLine(d.AddressText + " -> « " + BtDevice.CleanName(d.Name) + " »");
        if (d.AddressText != "64:03:7F:2E:5A:3F" || BtDevice.CleanName(d.Name) != "Galaxy Buds2 Pro") fails++;

        var hk = new Hotkey(Hotkey.Ctrl | Hotkey.Alt, System.Windows.Forms.Keys.N);
        var hk2 = Hotkey.Parse(hk.Serialize(), Hotkey.None);
        Console.WriteLine("Raccourci : " + hk + " -> " + hk.Serialize() + " -> " + hk2);
        if (hk2.Mods != hk.Mods || hk2.Key != hk.Key) fails++;

        var st = new AppSettings { CycleAnc = true, CycleAmbient = false, CycleOff = true };
        Console.WriteLine("Cycle sans ambiant : " + string.Join(", ", st.CycleModes()));
        st.CycleAnc = false;
        Console.WriteLine("Cycle avec un seul mode coché -> repli : " + string.Join(", ", st.CycleModes()));

        Console.WriteLine(fails == 0 ? "Tout est bon." : fails + " échec(s)");
        return fails;
    }
}
