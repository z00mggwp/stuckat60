using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StuckAt60
{
    public enum Plug { Unknown, Hdmi, DisplayPort, Dvi, Vga, BuiltIn, Virtual }

    /// <summary>One monitor as Windows drives it now.</summary>
    public class Situation
    {
        public string Name = "";
        public Plug Plug;
        public int Width, Height;
        public double Hz;
        /// <summary>The same picture is shown on another monitor too.</summary>
        public bool Duplicated;
        /// <summary>What Windows offers for this monitor.</summary>
        public List<Mode> Offered = new List<Mode>();
        /// <summary>null if the monitor told nothing.</summary>
        public Edid Edid;
    }

    public enum Cause
    {
        /// <summary>It runs as fast as it can.</summary>
        Fine,
        /// <summary>A faster rate is offered, it is only not chosen.</summary>
        NotChosen,
        /// <summary>The monitor has a faster mode for this resolution, Windows does not offer it.</summary>
        NotOffered,
        /// <summary>The input announces nothing faster, but there are signs that the monitor is.</summary>
        InputHidesIt,
        /// <summary>Faster only with a smaller resolution.</summary>
        OnlySmaller,
        /// <summary>The monitor could not be asked.</summary>
        Silent,
        /// <summary>No real monitor: remote desktop, a virtual machine, a streaming program.</summary>
        Virtual
    }

    public class Diagnosis
    {
        public Cause Cause;
        public string Title, Why;
        public List<string> Steps = new List<string>();
        /// <summary>A mode that can be switched on right away, or null.</summary>
        public Mode CanSet;
        /// <summary>The fastest rate the monitor has shown for this resolution.</summary>
        public double BestHz;
    }

    public class Link
    {
        public string Name;
        /// <summary>Gbit/s that are left for the picture.</summary>
        public double Capacity;
        public Plug Plug;

        public static readonly Link[] All = {
            new Link { Name = "HDMI 1.4", Capacity = 8.16, Plug = Plug.Hdmi },
            new Link { Name = "HDMI 2.0", Capacity = 14.4, Plug = Plug.Hdmi },
            new Link { Name = "DisplayPort 1.2", Capacity = 17.28, Plug = Plug.DisplayPort },
            new Link { Name = "DisplayPort 1.4", Capacity = 25.92, Plug = Plug.DisplayPort },
            new Link { Name = "HDMI 2.1", Capacity = 42.67, Plug = Plug.Hdmi },
            new Link { Name = "DisplayPort 2.1", Capacity = 77.37, Plug = Plug.DisplayPort } };

        /// <summary>Gbit/s of a mode with 8 bits for each colour, uncompressed.</summary>
        public static double Needs(Mode m)
        {
            double clock = m.PixelClock;
            if (clock <= 0)
            {
                // CVT with reduced blanking: 160 pixels beside the picture, 460 microseconds above it
                double lines = m.Height / (1 - 460e-6 * m.Hz);
                clock = (m.Width + 160) * lines * m.Hz / 1e6;
            }
            return clock * 24 / 1000;
        }
    }

    public static class Doctor
    {
        static string F(string text, params object[] values) { return string.Format(CultureInfo.InvariantCulture, text, values); }
        static string Hz(double hz) { return F("{0:0} Hz", hz); }

        // 59.94 and 60, 143.98 and 144 are the same for people
        static bool Faster(double a, double b) { return a > b + 1.5; }

        public static Diagnosis Examine(Situation s)
        {
            var here = s.Offered.Where(m => m.Width == s.Width && m.Height == s.Height && !m.Interlaced).OrderByDescending(m => m.Hz).FirstOrDefault();
            var told = s.Edid == null ? new List<Mode>() : s.Edid.Modes.Where(m => !m.Interlaced).ToList();
            var toldHere = told.Where(m => m.Width == s.Width && m.Height == s.Height).OrderByDescending(m => m.Hz).FirstOrDefault();
            double offered = here == null ? s.Hz : Math.Max(s.Hz, here.Hz);
            var d = new Diagnosis { BestHz = Math.Max(offered, toldHere == null ? 0 : toldHere.Hz) };

            if (here != null && Faster(here.Hz, s.Hz))
            {
                d.Cause = Cause.NotChosen;
                d.CanSet = here;
                d.Title = F("Windows is set to {0}. {1} is available.", Hz(s.Hz), Hz(here.Hz));
                d.Why = "Cable, port and graphics card are fine. Windows often starts a new monitor with 60 Hz, and goes back to it after a driver update.";
                if (s.Duplicated) d.Steps.Add("The picture is duplicated on another monitor. Both then share one rate. Choose \"Extend\" with Win+P first.");
                d.Steps.Add("Press the button below, or open Settings > System > Display > Advanced display.");
                d.Steps.Add("In a game, look for its own refresh rate or frame limit too.");
                return d;
            }
            if (s.Plug == Plug.Virtual)
            {
                d.Cause = Cause.Virtual;
                d.Title = "This is not a real monitor.";
                d.Why = "Windows draws this picture for another program, for example a remote desktop or game streaming. That program decides how fast it is.";
                d.Steps.Add("Look for the frame rate in the settings of that program.");
                return d;
            }
            if (s.Plug == Plug.BuiltIn)
            {
                bool slower = toldHere != null && Faster(toldHere.Hz, offered);
                d.Cause = slower ? Cause.NotOffered : Cause.Fine;
                d.Title = slower ? F("The screen can do {0}, Windows only offers {1}.", Hz(toldHere.Hz), Hz(offered)) : F("{0} is all this screen has.", Hz(s.Hz));
                d.Why = slower ? "There is no cable to blame in a laptop. The driver or a power setting holds the rate back." : "Neither the screen nor Windows knows a faster mode.";
                if (slower)
                {
                    d.Steps.Add("Plug in the charger and look again. Many laptops slow the screen down on battery.");
                    d.Steps.Add("Look into the maker's own program (Armoury Crate, Vantage, Omen Hub and so on) for the screen or power mode.");
                    d.Steps.Add("Install the graphics driver from the maker of the laptop.");
                }
                return d;
            }
            if (s.Edid == null)
            {
                d.Cause = Cause.Silent;
                d.Title = "The monitor does not say what it can do.";
                d.Why = "Every monitor sends a description of itself through the cable. None has arrived, so Windows only offers safe modes.";
                d.Steps.Add("Connect the monitor directly, without a switch, splitter, dock or adapter.");
                d.Steps.Add("Try another cable. The description has its own wires, they can be broken while the picture is fine.");
                return d;
            }
            if (toldHere != null && Faster(toldHere.Hz, offered))
            {
                d.Cause = Cause.NotOffered;
                double needs = Link.Needs(toldHere);
                d.Title = F("The monitor can do {0} here, Windows only offers {1}.", Hz(toldHere.Hz), Hz(offered));
                d.Why = F("{0} x {1} at {2} needs {3:0.0} Gbit/s.", s.Width, s.Height, Hz(toldHere.Hz), needs);
                var enough = Link.All.Where(l => l.Capacity >= needs).ToList();
                var same = enough.FirstOrDefault(l => l.Plug == s.Plug);
                if (same != null) d.Why += F(" {0} and later carry that. Something between the graphics card and the monitor is slower.", same.Name);
                else if (enough.Count > 0) d.Why += F(" {0} can carry it without compression.", enough[0].Name);
                else d.Why += " No connection carries that without compression (DSC), and all parts have to support it.";
                if (same != null) d.Steps.Add(F("Use a cable that is made for {0}. Old and long cables are the usual reason.", same.Name));
                if (s.Plug == Plug.Hdmi) d.Steps.Add("If the monitor has a DisplayPort, use it.");
                d.Steps.Add("Connect the cable to the graphics card, not to the mainboard, and leave out adapters and docks.");
                d.Steps.Add("Update the driver of the graphics card.");
                d.Steps.Add("Older graphics cards have slower ports. Look up the version of the port of yours.");
                return d;
            }
            var smaller = told.Concat(s.Offered.Where(m => !m.Interlaced)).Where(m => Faster(m.Hz, offered) && (long)m.Width * m.Height < (long)s.Width * s.Height && m.Height >= 720)
                .OrderByDescending(m => (long)m.Width * m.Height).ThenByDescending(m => m.Hz).FirstOrDefault();
            bool lost = s.Edid.MissingBlocks > 0;
            bool more = s.Edid.MaxHz > 0 && Faster(s.Edid.MaxHz, Math.Max(offered, 76));
            if (lost || more)
            {
                d.Cause = Cause.InputHidesIt;
                if (more) d.BestHz = s.Edid.MaxHz;
                d.Title = more ? F("The monitor reaches {0}, but not with this resolution on this input.", Hz(s.Edid.MaxHz)) : "Part of the monitor's description got lost.";
                d.Why = lost
                    ? F("It announces {0} more {1} of modes that never arrived. Switches, splitters and adapters do that. The fast modes are usually in there.", s.Edid.MissingBlocks, s.Edid.MissingBlocks == 1 ? "block" : "blocks")
                    : F("It gives {0} as its limit, but the fastest mode it lists for {1} x {2} is {3}.", Hz(s.Edid.MaxHz), s.Width, s.Height, Hz(offered));
                if (lost) d.Steps.Add("Connect the monitor directly, without a switch, splitter, dock or adapter.");
                if (s.Plug == Plug.Hdmi) d.Steps.Add("Use the DisplayPort. Many monitors have their full rate only there.");
                d.Steps.Add("Look into the menu of the monitor for \"DisplayPort version\", \"HDMI mode\", \"Overclock\" or \"Refresh rate\", and set the highest one.");
                if (smaller != null) d.Steps.Add(F("{0} x {1} runs at {2} with the connection you have.", smaller.Width, smaller.Height, Hz(smaller.Hz)));
                return d;
            }
            if (smaller != null)
            {
                d.Cause = Cause.OnlySmaller;
                d.Title = F("{0} is the limit for {1} x {2}. {3} x {4} goes up to {5}.", Hz(offered), s.Width, s.Height, smaller.Width, smaller.Height, Hz(smaller.Hz));
                d.Why = "This is what the monitor says about the input in use. Another input can have other limits.";
                if (s.Plug == Plug.Hdmi) d.Steps.Add("Try the DisplayPort, if there is one.");
                d.Steps.Add("In fast games the smaller resolution can be the better choice.");
                return d;
            }
            d.Cause = Cause.Fine;
            d.Title = F("{0} is all this monitor has.", Hz(s.Hz));
            d.Why = "Neither the monitor nor Windows knows a faster mode on this input.";
            if (s.Plug == Plug.Hdmi && s.Hz < 76) d.Steps.Add("If the box of the monitor says more, connect it with DisplayPort and look again. Some inputs hide the fast modes.");
            return d;
        }
    }
}
