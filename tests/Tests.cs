using System;
using System.Collections.Generic;
using System.Linq;
using StuckAt60;

static class Tests
{
    static int failed, passed;

    static void Is(object want, object got, string what)
    {
        if (Equals(want, got)) { passed++; return; }
        failed++;
        Console.WriteLine("FAILED {0}\n  want {1}\n  got  {2}", what, want, got);
    }

    static Mode M(int w, int h, double hz, double clock = 0) { return new Mode { Width = w, Height = h, Hz = hz, PixelClock = clock }; }

    static Edid E(int maxHz, int missing, params Mode[] modes)
    {
        var e = new Edid { MaxHz = maxHz, MissingBlocks = missing };
        e.Modes.AddRange(modes);
        return e;
    }

    static Situation S(Plug plug, int w, int h, double hz, Edid edid, params Mode[] offered)
    {
        return new Situation { Plug = plug, Width = w, Height = h, Hz = hz, Edid = edid, Offered = offered.ToList() };
    }

    static int Main()
    {
        var qhd = new[] { M(2560, 1440, 60, 241.5), M(2560, 1440, 143.97, 586.6) };
        var d = Doctor.Examine(S(Plug.DisplayPort, 2560, 1440, 59.95, E(144, 0, qhd), qhd));
        Is(Cause.NotChosen, d.Cause, "faster rate offered");
        Is(143.97, d.CanSet.Hz, "the fastest is set");

        d = Doctor.Examine(S(Plug.DisplayPort, 2560, 1440, 143.97, E(144, 0, qhd), qhd));
        Is(Cause.Fine, d.Cause, "runs at full speed");
        Is(null, d.CanSet, "nothing to set");

        d = Doctor.Examine(S(Plug.Hdmi, 2560, 1440, 59.95, E(144, 0, qhd), qhd[0]));
        Is(Cause.NotOffered, d.Cause, "in the EDID, not in Windows");
        Is(true, d.Why.Contains("14.1 Gbit/s") && d.Why.Contains("HDMI 2.0"), d.Why);

        d = Doctor.Examine(S(Plug.Hdmi, 2560, 1440, 59.95, E(144, 0, qhd[0]), qhd[0]));
        Is(Cause.InputHidesIt, d.Cause, "range says 144, the modes do not");
        Is(true, d.Steps.Any(s => s.Contains("DisplayPort")), "points to the other plug");

        d = Doctor.Examine(S(Plug.Hdmi, 3840, 2160, 60, E(0, 1, M(3840, 2160, 60)), M(3840, 2160, 60)));
        Is(Cause.InputHidesIt, d.Cause, "a block is missing");

        d = Doctor.Examine(S(Plug.Hdmi, 3840, 2160, 60, E(0, 0, M(3840, 2160, 60), M(1920, 1080, 120)), M(3840, 2160, 60)));
        Is(Cause.OnlySmaller, d.Cause, "TV with 120 Hz in Full HD");

        // 640x480@75 of every old monitor is no reason to say that a smaller resolution is faster
        d = Doctor.Examine(S(Plug.Hdmi, 1920, 1080, 60, E(75, 0, M(1920, 1080, 60), M(640, 480, 75)), M(1920, 1080, 60)));
        Is(Cause.Fine, d.Cause, "plain 60 Hz monitor");
        d = Doctor.Examine(S(Plug.Hdmi, 1920, 1080, 59.94, E(60, 0, M(1920, 1080, 60)), M(1920, 1080, 60), M(1920, 1080, 59)));
        Is(Cause.Fine, d.Cause, "59.94 is 60");
        d = Doctor.Examine(S(Plug.Vga, 1920, 1080, 60, null, M(1920, 1080, 60)));
        Is(Cause.Silent, d.Cause, "no EDID");

        d = Doctor.Examine(S(Plug.BuiltIn, 2560, 1440, 60, E(0, 0, qhd), qhd[0]));
        Is(Cause.NotOffered, d.Cause, "laptop screen held back");
        Is(false, (d.Why + string.Join(" ", d.Steps)).Contains("DisplayPort"), "nothing about plugs in a laptop");
        Is(Cause.Virtual, Doctor.Examine(S(Plug.Virtual, 1920, 1080, 60, null)).Cause, "remote desktop");

        var i = S(Plug.Hdmi, 1920, 1080, 60, E(0, 0, M(1920, 1080, 60)), M(1920, 1080, 60));
        i.Edid.Modes.Add(new Mode { Width = 1920, Height = 1080, Hz = 120, Interlaced = true });
        Is(Cause.Fine, Doctor.Examine(i).Cause, "interlaced modes do not count");

        Is(14.3, Math.Round(Link.Needs(M(3840, 2160, 60, 594)), 1), "4K 60");
        Is(true, Math.Abs(Link.Needs(M(2560, 1440, 144)) - 14.1) < 0.5, "estimated clock is close");

        foreach (var bad in new[] { null, new byte[0], new byte[127], new byte[128] })
            try { Edid.Parse(bad); Is("exception", "none", "bad EDID"); } catch (FormatException) { passed++; }
        // whatever arrives, the program must not crash
        var random = new Random(60);
        for (int n = 0; n < 50000; n++)
        {
            var data = new byte[128 * random.Next(1, 5)];
            random.NextBytes(data);
            new byte[] { 0, 255, 255, 255, 255, 255, 255, 0 }.CopyTo(data, 0);
            for (int b = 128; b < data.Length; b += 128) { data[b] = (byte)(random.Next(2) == 0 ? 2 : 0x70); data[b + 1] = 3; }
            try { Edid.Parse(data); } catch (Exception ex) { Is("no exception", ex.ToString(), "random data " + n); break; }
        }
        Console.WriteLine("{0} passed, {1} failed", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}
