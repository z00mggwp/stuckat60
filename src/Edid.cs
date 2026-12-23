using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace StuckAt60
{
    /// <summary>One resolution with one refresh rate, as the monitor describes it.</summary>
    public class Mode
    {
        public int Width, Height;
        public double Hz;
        /// <summary>MHz, with the blanking. 0 if the monitor does not say it.</summary>
        public double PixelClock;
        public bool Interlaced;
        public string Source;

        public override string ToString()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}x{1}{2} {3:0.###} Hz", Width, Height, Interlaced ? "i" : "", Hz);
        }
    }

    /// <summary>What a monitor tells the computer about itself on one of its inputs.</summary>
    public class Edid
    {
        public string Name = "", Maker = "";
        public int Year;
        public bool Digital;
        public bool IsHdmi;
        /// <summary>MHz. The fastest HDMI signal (TMDS) this input takes, 0 if it is not said.</summary>
        public int MaxTmds;
        /// <summary>Gbit/s of HDMI 2.1 (FRL), 0 for none.</summary>
        public int MaxFrl;
        /// <summary>From the range limits, 0 if there are none.</summary>
        public int MinHz, MaxHz, MaxPixelClock;
        /// <summary>Blocks that are announced but were not delivered. Fast modes are often in them.</summary>
        public int MissingBlocks;
        public int BadChecksums;
        public readonly List<Mode> Modes = new List<Mode>();

        public static Edid Parse(byte[] data)
        {
            if (data == null || data.Length < 128) throw new FormatException("An EDID has at least 128 bytes.");
            byte[] magic = { 0, 255, 255, 255, 255, 255, 255, 0 };
            for (int i = 0; i < 8; i++) if (data[i] != magic[i]) throw new FormatException("This is not an EDID.");
            var e = new Edid();
            e.ReadBase(data);
            int blocks = data.Length / 128;
            e.MissingBlocks = Math.Max(0, data[126] - (blocks - 1));
            for (int b = 0; b < blocks; b++)
            {
                int start = b * 128, sum = 0;
                for (int i = 0; i < 128; i++) sum += data[start + i];
                if (sum % 256 != 0) e.BadChecksums++;
                if (b == 0) continue;
                if (data[start] == 0x02) e.ReadCta(data, start);
                else if (data[start] == 0x70) e.ReadDisplayId(data, start + 1, start + 127);
            }
            e.RemoveDuplicates();
            return e;
        }

        void ReadBase(byte[] d)
        {
            int id = d[8] << 8 | d[9];
            Maker = new string(new[] { (char)('@' + (id >> 10 & 31)), (char)('@' + (id >> 5 & 31)), (char)('@' + (id & 31)) });
            Year = 1990 + d[17];
            Digital = (d[20] & 0x80) != 0;
            string[] old = { "800x600@60", "800x600@56", "640x480@75", "640x480@72", "640x480@67", "640x480@60", "720x400@88", "720x400@70",
                "1280x1024@75", "1024x768@75", "1024x768@70", "1024x768@60", "1024x768i@87", "832x624@75", "800x600@75", "800x600@72" };
            for (int i = 0; i < 16; i++)
                if ((d[35 + i / 8] >> (i % 8) & 1) != 0) AddText(old[i], "established");
            if ((d[37] & 0x80) != 0) AddText("1152x870@75", "established");
            for (int i = 38; i < 54; i += 2) AddStandard(d[i], d[i + 1], d[18] > 1 || d[19] >= 3);
            for (int i = 54; i < 126; i += 18)
            {
                if (d[i] != 0 || d[i + 1] != 0) { AddDetailed(d, i, "detailed"); continue; }
                if (d[i + 3] == 0xFC) Name = Encoding.ASCII.GetString(d, i + 5, 13).Split('\n')[0].Trim();
                else if (d[i + 3] == 0xFD)
                {
                    int more = d[i + 4];
                    MinHz = d[i + 5] + ((more & 3) == 3 ? 255 : 0);
                    MaxHz = d[i + 6] + ((more & 2) != 0 ? 255 : 0);
                    MaxPixelClock = d[i + 9] == 255 ? 0 : d[i + 9] * 10;
                }
                else if (d[i + 3] == 0xFA)
                    for (int k = i + 5; k < i + 17; k += 2) AddStandard(d[k], d[k + 1], true);
                else if (d[i + 3] == 0xF7)
                    for (int k = 0; k < Established3.Length; k++)
                    {
                        if ((d[i + 6 + k / 8] >> (7 - k % 8) & 1) != 0) AddText(Established3[k], "established III");
                    }
                else if (d[i + 3] == 0xF8)
                    for (int k = i + 6; k < i + 18; k += 3) AddCvt(d[k], d[k + 1], d[k + 2]);
            }
        }

        static readonly string[] Established3 = {
            "640x350@85", "640x400@85", "720x400@85", "640x480@85", "848x480@60", "800x600@85", "1024x768@85", "1152x864@75",
            "1280x768@60", "1280x768@60", "1280x768@75", "1280x768@85", "1280x960@60", "1280x960@85", "1280x1024@60", "1280x1024@85",
            "1360x768@60", "1440x900@60", "1440x900@60", "1440x900@75", "1440x900@85", "1400x1050@60", "1400x1050@60", "1400x1050@75",
            "1400x1050@85", "1680x1050@60", "1680x1050@60", "1680x1050@75", "1680x1050@85", "1600x1200@60", "1600x1200@65", "1600x1200@70",
            "1600x1200@75", "1600x1200@85", "1792x1344@60", "1792x1344@75", "1856x1392@60", "1856x1392@75", "1920x1200@60", "1920x1200@60",
            "1920x1200@75", "1920x1200@85", "1920x1440@60", "1920x1440@75" };

        // The numbers 1 to 80 of the VESA list
        static readonly string[] Dmt = (
            "640x350@85 640x400@85 720x400@85 640x480@60 640x480@72 640x480@75 640x480@85 800x600@56 800x600@60 800x600@72 800x600@75 800x600@85 800x600@120 " +
            "848x480@60 1024x768i@87 1024x768@60 1024x768@70 1024x768@75 1024x768@85 1024x768@120 1152x864@75 1280x768@60 1280x768@60 1280x768@75 1280x768@85 1280x768@120 " +
            "1280x800@60 1280x800@60 1280x800@75 1280x800@85 1280x800@120 1280x960@60 1280x960@85 1280x960@120 1280x1024@60 1280x1024@75 1280x1024@85 1280x1024@120 " +
            "1360x768@60 1360x768@120 1400x1050@60 1400x1050@60 1400x1050@75 1400x1050@85 1400x1050@120 1440x900@60 1440x900@60 1440x900@75 1440x900@85 1440x900@120 " +
            "1600x1200@60 1600x1200@65 1600x1200@70 1600x1200@75 1600x1200@85 1600x1200@120 1680x1050@60 1680x1050@60 1680x1050@75 1680x1050@85 1680x1050@120 " +
            "1792x1344@60 1792x1344@75 1792x1344@120 1856x1392@60 1856x1392@75 1856x1392@120 1920x1200@60 1920x1200@60 1920x1200@75 1920x1200@85 1920x1200@120 " +
            "1920x1440@60 1920x1440@75 1920x1440@120 2560x1600@60 2560x1600@60 2560x1600@75 2560x1600@85 2560x1600@120").Split(' ');

        void AddCvt(byte a, byte b, byte c)
        {
            if (a == 0 && b == 0) return;
            int h = ((a | (b & 0xF0) << 4) + 1) * 2, shape = b >> 2 & 3;
            int w = (shape == 0 ? h * 4 / 3 : shape == 1 ? h * 16 / 9 : shape == 2 ? h * 16 / 10 : h * 15 / 9) / 8 * 8;
            int[] rates = { 60, 85, 75, 60, 50 };
            for (int k = 0; k < 5; k++) if ((c >> k & 1) != 0) Modes.Add(new Mode { Width = w, Height = h, Hz = rates[k], Source = "CVT" });
        }

        void AddText(string text, string source)
        {
            var p = text.Split('x', '@');
            Modes.Add(new Mode { Width = int.Parse(p[0]), Height = int.Parse(p[1].TrimEnd('i')), Interlaced = p[1].EndsWith("i"), Hz = int.Parse(p[2]), Source = source });
        }

        void AddStandard(byte a, byte b, bool sixteenByTen)
        {
            if (a <= 1) return; // unused
            int w = (a + 31) * 8, ratio = b >> 6;
            int h = ratio == 0 ? (sixteenByTen ? w * 10 / 16 : w) : ratio == 1 ? w * 3 / 4 : ratio == 2 ? w * 4 / 5 : w * 9 / 16;
            if (w == 1360 && h == 765) h = 768;
            int hz = (b & 63) + 60;
            if (w == 1024 && h == 768 && hz == 72) hz = 70; // the standard gives this code to the mode with 70 Hz
            Modes.Add(new Mode { Width = w, Height = h, Hz = hz, Source = "standard" });
        }

        void AddDetailed(byte[] d, int i, string source)
        {
            double clock = (d[i] | d[i + 1] << 8) / 100.0;
            int w = d[i + 2] | (d[i + 4] & 0xF0) << 4, hb = d[i + 3] | (d[i + 4] & 15) << 8;
            int h = d[i + 5] | (d[i + 7] & 0xF0) << 4, vb = d[i + 6] | (d[i + 7] & 15) << 8;
            bool interlaced = (d[i + 17] & 0x80) != 0;
            // Interlaced: the lines of one field, and half a line more
            Add(w, h, clock, w + hb, interlaced ? h + vb + 0.5 : h + vb, interlaced, source);
        }

        void Add(int w, int h, double clock, double htotal, double vtotal, bool interlaced, string source)
        {
            if (w == 0 || h == 0 || clock <= 0) return;
            Modes.Add(new Mode { Width = w, Height = interlaced ? h * 2 : h, PixelClock = clock, Hz = clock * 1e6 / htotal / vtotal, Interlaced = interlaced, Source = source });
        }

        void ReadCta(byte[] d, int s)
        {
            int details = d[s + 2];
            if (d[s + 1] >= 3)
                for (int i = s + 4; i < s + Math.Min(details, 127); i += (d[i] & 31) + 1)
                {
                    int tag = d[i] >> 5, n = d[i] & 31;
                    if (i + n >= s + 127) break;
                    if (tag == 2) for (int k = 1; k <= n; k++) AddVic(d[i + k] >= 129 && d[i + k] <= 192 ? d[i + k] & 127 : d[i + k]);
                    else if (tag == 3 && n >= 5 && d[i + 1] == 0x03 && d[i + 2] == 0x0C && d[i + 3] == 0) ReadHdmi(d, i, n);
                    else if (tag == 3 && n >= 5 && d[i + 1] == 0xD8 && d[i + 2] == 0x5D && d[i + 3] == 0xC4) ReadHdmiForum(d, i + 4, n >= 7);
                    else if (tag == 7 && n >= 5 && d[i + 1] == 0x79) ReadHdmiForum(d, i + 4, n >= 7);
                    else if (tag == 7 && n >= 2 && d[i + 1] == 14) for (int k = 2; k <= n; k++) AddVic(d[i + k]); // only in YCbCr 4:2:0
                    else if (tag == 7 && n >= 21 && d[i + 1] == 34) AddTiming(d, i + 3, 1000, "CTA DisplayID VII");
                }
            if (details >= 4)
                for (int i = s + details; i + 18 <= s + 127; i += 18)
                    if (d[i] != 0 || d[i + 1] != 0) AddDetailed(d, i, "CTA detailed");
        }

        void ReadHdmi(byte[] d, int i, int n)
        {
            IsHdmi = true;
            if (n >= 7) MaxTmds = Math.Max(MaxTmds, d[i + 7] * 5);
            if (MaxTmds == 0) MaxTmds = 165;
            if (n < 8) return;
            int p = i + 9;
            if ((d[i + 8] & 0x80) != 0) p += 2;
            if ((d[i + 8] & 0x40) != 0) p += 2;
            if ((d[i + 8] & 0x20) == 0 || p + 1 > i + n) return;
            int count = d[p + 1] >> 5;
            int[] vics = { 0, 95, 94, 93, 98 };
            for (int k = 0; k < count && p + 2 + k <= i + n; k++) if (d[p + 2 + k] < 5) AddVic(vics[d[p + 2 + k]]);
        }

        // p is where the version of the block is
        void ReadHdmiForum(byte[] d, int p, bool hasRate)
        {
            IsHdmi = true;
            MaxTmds = Math.Max(MaxTmds, d[p + 1] * 5);
            if (!hasRate) return;
            int[] rates = { 0, 9, 18, 24, 32, 40, 48 };
            int rate = d[p + 3] >> 4;
            MaxFrl = rate < rates.Length ? rates[rate] : 48;
        }

        void ReadDisplayId(byte[] d, int s, int end)
        {
            int stop = Math.Min(end, s + 4 + d[s + 1]);
            for (int i = s + 4; i + 3 <= stop; i += 3 + d[i + 2])
            {
                int tag = d[i], n = d[i + 2];
                if (tag == 0 && n == 0) break;
                if (i + 3 + n > stop) break;
                if (tag == 0x03) for (int k = i + 3; k + 20 <= i + 3 + n; k += 20) AddTiming(d, k, 100, "DisplayID I");
                else if (tag == 0x22) for (int k = i + 3; k + 20 <= i + 3 + n; k += 20) AddTiming(d, k, 1000, "DisplayID VII");
                else if (tag == 0x07) for (int k = 0; k < Math.Min(n * 8, Dmt.Length); k++)
                    {
                        if ((d[i + 3 + k / 8] >> (k % 8) & 1) != 0) AddText(Dmt[k], "DisplayID DMT");
                    }
                else if (tag == 0x24) for (int k = i + 3; k + 6 <= i + 3 + n; k += 6)
                        Modes.Add(new Mode { Width = 1 + (d[k + 1] | d[k + 2] << 8), Height = 1 + (d[k + 3] | d[k + 4] << 8), Hz = 1 + d[k + 5], Source = "DisplayID IX" });
            }
        }

        // Type I counts the clock in 10 kHz, type VII in 1 kHz
        void AddTiming(byte[] d, int k, double unit, string source)
        {
            double clock = (1 + (d[k] | d[k + 1] << 8 | d[k + 2] << 16)) / unit;
            Func<int, int> word = o => 1 + (d[k + o] | d[k + o + 1] << 8);
            int w = word(4), h = word(12);
            bool interlaced = (d[k + 3] & 0x10) != 0;
            Add(w, interlaced ? h / 2 : h, clock, w + word(6), interlaced ? h / 2 + word(14) + 0.5 : h + word(14), interlaced, source);
        }

        void AddVic(int vic)
        {
            Mode m;
            if (Vics.TryGetValue(vic, out m))
                Modes.Add(new Mode { Width = m.Width, Height = m.Height, Hz = m.Hz, PixelClock = m.PixelClock, Interlaced = m.Interlaced, Source = "CTA " + vic });
        }

        void RemoveDuplicates()
        {
            var best = Modes.GroupBy(m => string.Join("x", m.Width, m.Height, Math.Round(m.Hz), m.Interlaced))
                .Select(g => g.OrderByDescending(m => m.PixelClock > 0).First())
                .OrderByDescending(m => (long)m.Width * m.Height).ThenByDescending(m => m.Hz).ToList();
            Modes.Clear();
            Modes.AddRange(best);
        }

        static readonly Dictionary<int, Mode> Vics = MakeVics();

        static Dictionary<int, Mode> MakeVics()
        {
            // first number, size, then rate=clock for each following number
            string[] table = {
                "1 640x480 60=25.175", "2 720x480 60=27 60=27", "4 1280x720 60=74.25", "5 1920x1080i 60=74.25", "16 1920x1080 60=148.5",
                "17 720x576 50=27 50=27", "6 1440x480i 60=27 60=27", "8 1440x240 60=27 60=27", "10 2880x480i 60=54 60=54", "12 2880x240 60=54 60=54",
                "14 1440x480 60=54 60=54", "21 1440x576i 50=27 50=27", "23 1440x288 50=27 50=27", "25 2880x576i 50=54 50=54", "27 2880x288 50=54 50=54",
                "29 1440x576 50=54 50=54", "35 2880x480 60=108 60=108", "37 2880x576 50=108 50=108", "39 1920x1080i 50=72", "44 1440x576i 100=54 100=54",
                "50 1440x480i 120=54 120=54", "52 720x576 200=108 200=108", "54 1440x576i 200=108 200=108", "56 720x480 240=108 240=108", "58 1440x480i 240=108 240=108",
                "19 1280x720 50=74.25", "20 1920x1080i 50=74.25", "31 1920x1080 50=148.5 24=74.25 25=74.25 30=74.25",
                "40 1920x1080i 100=148.5", "41 1280x720 100=148.5", "42 720x576 100=54 100=54", "46 1920x1080i 120=148.5", "47 1280x720 120=148.5",
                "48 720x480 120=54 120=54", "60 1280x720 24=59.4 25=74.25 30=74.25", "63 1920x1080 120=297 100=297",
                "65 1280x720 24=59.4 25=74.25 30=74.25 50=74.25 60=74.25 100=148.5 120=148.5",
                "72 1920x1080 24=74.25 25=74.25 30=74.25 50=148.5 60=148.5 100=297 120=297",
                "79 1680x720 24=59.4 25=59.4 30=59.4 50=82.5 60=99 100=165 120=198",
                "86 2560x1080 24=99 25=90 30=118.8 50=185.625 60=198 100=371.25 120=495",
                "93 3840x2160 24=297 25=297 30=297 50=594 60=594", "98 4096x2160 24=297 25=297 30=297 50=594 60=594",
                "103 3840x2160 24=297 25=297 30=297 50=594 60=594", "108 1280x720 48=90 48=90", "110 1680x720 48=99", "111 1920x1080 48=148.5 48=148.5",
                "113 2560x1080 48=198", "114 3840x2160 48=594", "115 4096x2160 48=594", "116 3840x2160 48=594",
                "117 3840x2160 100=1188 120=1188 100=1188 120=1188", "121 5120x2160 24=396 25=396 30=396 48=742.5 50=742.5 60=742.5 100=1485", "193 5120x2160 120=1485",
                "194 7680x4320 24=1188 25=1188 30=1188 48=2376 50=2376 60=2376 100=4752 120=4752", "202 7680x4320 24=1188 25=1188 30=1188 48=2376 50=2376 60=2376 100=4752 120=4752",
                "210 10240x4320 24=1485 25=1485 30=1485 48=2970 50=2970 60=2970 100=5940 120=5940", "218 4096x2160 100=1188 120=1188" };
            var all = new Dictionary<int, Mode>();
            foreach (var line in table)
            {
                var p = line.Split(' ');
                int vic = int.Parse(p[0]);
                var size = p[1].Split('x');
                for (int i = 2; i < p.Length; i++)
                {
                    var rate = p[i].Split('=');
                    all.Add(vic++, new Mode { Width = int.Parse(size[0]), Height = int.Parse(size[1].TrimEnd('i')), Interlaced = size[1].EndsWith("i"),
                        Hz = int.Parse(rate[0]), PixelClock = double.Parse(rate[1], System.Globalization.CultureInfo.InvariantCulture) });
                }
            }
            return all;
        }
    }
}
