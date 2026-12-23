using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace StuckAt60
{
    /// <summary>One monitor, with the way back to Windows.</summary>
    public class Display : Situation
    {
        /// <summary>\\.\DISPLAY1</summary>
        public string Device;
    }

    public static class Displays
    {
        public static List<Display> Read()
        {
            uint paths, modes;
            PathInfo[] path;
            ModeInfo[] mode;
            int error;
            do
            {
                error = GetDisplayConfigBufferSizes(2, out paths, out modes);
                if (error != 0) throw new System.ComponentModel.Win32Exception(error);
                path = new PathInfo[paths];
                mode = new ModeInfo[modes];
                error = QueryDisplayConfig(2, ref paths, path, ref modes, mode, IntPtr.Zero);
            } while (error == 122); // a monitor was connected in between
            if (error != 0) throw new System.ComponentModel.Win32Exception(error);

            var all = new List<Display>();
            for (int i = 0; i < paths; i++)
            {
                var p = path[i];
                var source = new SourceName { Type = 1, Size = Marshal.SizeOf(typeof(SourceName)), Adapter = p.SourceAdapter, Id = p.SourceId };
                var target = new TargetName { Type = 2, Size = Marshal.SizeOf(typeof(TargetName)), Adapter = p.TargetAdapter, Id = p.TargetId };
                error = DisplayConfigGetDeviceInfo(ref source);
                if (error != 0) throw new System.ComponentModel.Win32Exception(error);
                bool named = DisplayConfigGetDeviceInfo(ref target) == 0;
                var d = new Display { Device = source.Device, Plug = PlugOf(p.Technology), Name = named ? target.Name : "" };
                var now = NewDevMode();
                if (!EnumDisplaySettingsEx(d.Device, -1, ref now, 0)) continue;
                d.Width = now.Width;
                d.Height = now.Height;
                d.Hz = p.RateBelow != 0 ? (double)p.RateAbove / p.RateBelow : now.Frequency;
                d.Duplicated = Enumerable.Range(0, (int)paths).Any(k => k != i && path[k].SourceId == p.SourceId && path[k].SourceAdapter == p.SourceAdapter);
                var m = NewDevMode();
                for (int k = 0; EnumDisplaySettingsEx(d.Device, k, ref m, 0); k++)
                    if (m.Frequency > 1 && m.BitsPerPel == 32)
                        d.Offered.Add(new Mode { Width = m.Width, Height = m.Height, Hz = m.Frequency, Interlaced = (m.DisplayFlags & 2) != 0, Source = "Windows" });
                d.Offered = d.Offered.GroupBy(o => o.ToString()).Select(g => g.First()).ToList();
                if (named) d.Edid = ReadEdid(target.Path);
                if (d.Name == "" && d.Edid != null) d.Name = d.Edid.Name;
                if (d.Name == "") d.Name = d.Plug == Plug.BuiltIn ? "Built-in screen" : "Monitor " + (i + 1);
                all.Add(d);
            }
            return all;
        }

        static Plug PlugOf(uint technology)
        {
            switch (technology)
            {
                case 0: return Plug.Vga;
                case 4: return Plug.Dvi;
                case 5: return Plug.Hdmi;
                case 10: case 18: return Plug.DisplayPort;
                case 6: case 11: case 13: case 0x80000000: return Plug.BuiltIn;
                case 15: case 16: case 17: return Plug.Virtual;
                default: return Plug.Unknown;
            }
        }

        // \\?\DISPLAY#SNY2700#5&2a7b1f&0&UID256#{e6f07b5f-...}
        static Edid ReadEdid(string path)
        {
            var parts = (path ?? "").Split('#');
            if (parts.Length < 3) return null;
            byte[] data;
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + parts[1] + "\\" + parts[2] + @"\Device Parameters"))
                data = key == null ? null : key.GetValue("EDID") as byte[];
            if (data == null) return null;
            try
            {
                var edid = Edid.Parse(data);
                if (edid.MissingBlocks == 0) return edid;
                // The registry does not always hold all blocks. The driver may have the others.
                var more = Edid.Parse(AskDriver(parts[1] + "\\" + parts[2], data));
                return more.MissingBlocks < edid.MissingBlocks ? more : edid;
            }
            catch (FormatException) { return null; }
        }

        static byte[] AskDriver(string instance, byte[] known)
        {
            var all = known.Take(known.Length / 128 * 128).ToList();
            try
            {
                string name = ("DISPLAY\\" + instance + "_0").Replace("\\", "\\\\").Replace("'", "\\'");
                using (var search = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorDescriptorMethods WHERE InstanceName='" + name + "'"))
                    foreach (ManagementObject monitor in search.Get())
                        for (int block = all.Count / 128; block <= known[126]; block++)
                        {
                            var ask = monitor.GetMethodParameters("WmiGetMonitorRawEEdidV1Block");
                            ask["BlockId"] = (byte)block;
                            var content = monitor.InvokeMethod("WmiGetMonitorRawEEdidV1Block", ask, null)["BlockContent"] as byte[];
                            if (content == null || content.Length != 128) break;
                            all.AddRange(content);
                        }
            }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            return all.ToArray();
        }

        /// <summary>Switches to another refresh rate. Without save it is gone after a restart.</summary>
        public static void Set(string device, int width, int height, int hz, bool save)
        {
            var m = NewDevMode();
            m.Width = width;
            m.Height = height;
            m.Frequency = hz;
            m.Fields = 0x80000 | 0x100000 | 0x400000;
            int result = ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, 2, IntPtr.Zero); // only a test
            if (result == 0) result = ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, save ? 1 : 0, IntPtr.Zero);
            if (result != 0) throw new InvalidOperationException("Windows refused this rate (code " + result + ").");
        }

        /// <summary>The sizes that Windows expects: 72, 64, 84, 420, 220.</summary>
        public static string Sizes()
        {
            return string.Join(", ", new[] { typeof(PathInfo), typeof(ModeInfo), typeof(SourceName), typeof(TargetName), typeof(DevMode) }.Select(t => Marshal.SizeOf(t)));
        }

        static DevMode NewDevMode() { return new DevMode { Size = (short)Marshal.SizeOf(typeof(DevMode)) }; }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PathInfo
        {
            public long SourceAdapter; public uint SourceId, SourceMode, SourceStatus;
            public long TargetAdapter; public uint TargetId, TargetMode, Technology, Rotation, Scaling, RateAbove, RateBelow, ScanLine;
            public int Available; public uint TargetStatus, Flags;
        }

        [StructLayout(LayoutKind.Sequential, Size = 64)]
        struct ModeInfo { public uint Type; }

        // Pack = 4: otherwise the size is rounded up because of the long, and Windows does not accept it
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct SourceName
        {
            public int Type, Size; public long Adapter; public uint Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct TargetName
        {
            public int Type, Size; public long Adapter; public uint Id, Flags, Technology; public ushort Maker, Product; public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public short SpecVersion, DriverVersion, Size, DriverExtra;
            public int Fields, X, Y, Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public short LogPixels; public int BitsPerPel, Width, Height, DisplayFlags, Frequency;
            public int A, B, C, D, E, F, G, H;
        }

        [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32")] static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] path, ref uint modes, [Out] ModeInfo[] mode, IntPtr topology);
        [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(ref SourceName name);
        [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(ref TargetName name);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsEx(string device, int index, ref DevMode mode, int flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr window, int flags, IntPtr param);
    }
}
