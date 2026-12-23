using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using StuckAt60;

/// <summary>
/// Compares Edid.cs with edid-decode for real monitors.
/// Referee.exe FOLDER: a copy of https://github.com/linuxhw/EDID, or a part of it.
/// </summary>
static class Referee
{
    static readonly Regex Hex = new Regex(@"^([0-9a-f]{2} ){15}[0-9a-f]{2}\s*$");
    static readonly Regex Timing = new Regex(@"^\s+(?:(?:IBM|Apple|DMT 0x..|VIC +\d+|HDMI VIC \d+|DTD +\d+|DTD|VTDB \d+|CVT|GTF|EDID)\s*:)\s+(\d+)x(\d+)(i?)\s+([0-9.]+) Hz");

    static int Main(string[] args)
    {
        int files = 0, same = 0, modes = 0, skipped = 0;
        var kinds = new Dictionary<string, List<string>>();
        Action<string, string> report = (kind, text) =>
        {
            if (!kinds.ContainsKey(kind)) kinds[kind] = new List<string>();
            kinds[kind].Add(text);
        };
        foreach (var file in Directory.EnumerateFiles(args[0], "*", SearchOption.AllDirectories))
        {
            if (!Regex.IsMatch(Path.GetFileName(file), "^[0-9A-F]{12}$")) continue;
            var lines = File.ReadAllLines(file);
            var bytes = lines.TakeWhile(l => !l.StartsWith("Block ")).Where(l => Hex.IsMatch(l))
                .SelectMany(l => l.Trim().Split(' ')).Select(h => Convert.ToByte(h, 16)).ToArray();
            string place = file.Substring(args[0].Length).TrimStart('\\', '/');
            Edid edid;
            try { edid = Edid.Parse(bytes); }
            catch (FormatException) { skipped++; continue; }
            catch (Exception ex) { report("crash " + ex.GetType().Name, place); files++; continue; }
            files++;
            var want = new HashSet<string>();
            foreach (var line in lines)
            {
                var m = Timing.Match(line);
                if (m.Success) want.Add(Key(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Value == "i", double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture)));
            }
            var got = new HashSet<string>(edid.Modes.Select(m => Key(m.Width, m.Height, m.Interlaced, m.Hz)));
            modes += want.Count;
            bool ok = true;
            // 1 Hz of tolerance: 59.94 and 60 are the same for this program
            foreach (var w in want.Where(w => !Near(got, w))) { ok = false; report("missing " + w, place); }
            foreach (var g in got.Where(g => !Near(want, g))) { ok = false; report("too many " + g, place); }
            var tmds = lines.Select(l => Regex.Match(l, @"Maximum TMDS (?:clock|Character Rate): (\d+) MHz")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
            if (tmds > 0 && tmds != edid.MaxTmds) { ok = false; report("TMDS", place + " want " + tmds + " got " + edid.MaxTmds); }
            // "3 and 6 Gbps per lane on 3 lanes, 6 Gbps on 4 lanes": the last pair is the fastest
            var frl = lines.Where(l => l.TrimStart().StartsWith("Max Fixed Rate Link:")).SelectMany(l => Regex.Matches(l, @"(\d+) Gbps(?: per lane)? on (?:3 and )?(\d) lanes").Cast<Match>())
                .Select(m => int.Parse(m.Groups[1].Value) * int.Parse(m.Groups[2].Value)).DefaultIfEmpty(0).Max();
            if (frl > 0 && frl != edid.MaxFrl) { ok = false; report("FRL", place + " want " + frl + " got " + edid.MaxFrl); }
            var name = lines.Select(l => Regex.Match(l, "Display Product Name: '(.*)'")).Where(m => m.Success).Select(m => m.Groups[1].Value.Trim()).LastOrDefault();
            if (name != null && name.All(c => c < 127) && name != edid.Name) { ok = false; report("name", place + " want " + name + " got " + edid.Name); }
            if (ok) same++;
        }
        Console.WriteLine("{0} monitors, {1} modes, {2} files are no EDID, {3} monitors completely the same ({4:0.00} %)", files, modes, skipped, same, 100.0 * same / Math.Max(1, files));
        foreach (var k in kinds.OrderByDescending(k => k.Value.Count).Take(40)) Console.WriteLine("{0,6}  {1}  e.g. {2}", k.Value.Count, k.Key, string.Join(" ; ", k.Value.Take(2).ToArray()));
        return files > 0 && same >= files * 0.998 ? 0 : 1;
    }

    static string Key(int w, int h, bool interlaced, double hz)
    {
        if (w == 1360 && h == 765) h = 768; // edid-decode calculates, monitors mean 768
        return w + "x" + h + (interlaced ? "i" : "") + "@" + Math.Round(hz);
    }

    static bool Near(HashSet<string> set, string key)
    {
        int at = key.IndexOf('@'), hz = int.Parse(key.Substring(at + 1));
        return Enumerable.Range(hz - 1, 3).Any(x => set.Contains(key.Substring(0, at + 1) + x));
    }
}
