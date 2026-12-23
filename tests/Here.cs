using System;
using System.Linq;
using StuckAt60;

/// <summary>Reads the monitors of this computer. Changes nothing.</summary>
static class Here
{
    static int Main()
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
        return all.Count > 0 && all.All(d => d.Width > 0 && d.Height > 0) ? 0 : 1;
    }
}
