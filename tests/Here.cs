using System;
using System.Linq;
using StuckAt60;

/// <summary>Reads the monitors of this computer. With --switch it also changes to another mode for a moment.</summary>
static class Here
{
    static int Main(string[] args)
    {
        Console.WriteLine("Sizes: " + Displays.Sizes());
        if (Displays.Sizes() != "72, 64, 84, 420, 220") return 1;
        var all = Displays.Read();
        Console.WriteLine(all.Count + " monitors");
        foreach (var d in all)
        {
            var x = Doctor.Examine(d);
            Console.WriteLine("{0} | {1} | {2}x{3} {4:0.##} Hz | {5} modes | EDID {6} | {7}: {8}", d.Name, d.Plug, d.Width, d.Height, d.Hz, d.Offered.Count,
                d.Edid == null ? "none" : d.Edid.Modes.Count + " modes, " + d.Edid.MissingBlocks + " missing", x.Cause, x.Title);
        }
        if (args.Contains("--switch"))
        {
            var d = all[0];
            var other = d.Offered.First(m => m.Width != d.Width && m.Height >= 600);
            Displays.Set(d.Device, other.Width, other.Height, (int)other.Hz, false);
            var then = Displays.Read()[0];
            Displays.Set(d.Device, d.Width, d.Height, (int)d.Offered.First(m => m.Width == d.Width && m.Height == d.Height).Hz, false);
            var back = Displays.Read()[0];
            Console.WriteLine("{0}x{1}, switched to {2}x{3}, back to {4}x{5}", d.Width, d.Height, then.Width, then.Height, back.Width, back.Height);
            if (then.Width != other.Width || then.Height != other.Height || back.Width != d.Width || back.Height != d.Height) return 1;
            try { Displays.Set(d.Device, d.Width, d.Height, 999, false); Console.WriteLine("999 Hz was accepted"); return 1; }
            catch (InvalidOperationException ex) { Console.WriteLine("999 Hz: " + ex.Message); }
        }
        return all.Count > 0 && all.All(d => d.Width > 0 && d.Height > 0) ? 0 : 1;
    }
}
