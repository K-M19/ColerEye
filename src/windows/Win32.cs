using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace ColerEye
{
    static class Win32
    {
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [DllImport("user32")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);

        /// <summary>Executable path; works for 32-bit, 64-bit and elevated processes.</summary>
        public static string ProcessPath(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra;
            public uint Fields;
            public int PositionX, PositionY;
            public uint Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public ushort LogPixels;
            public uint BitsPerPel, Width, Height, Flags, Frequency, IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }

        [DllImport("user32", CharSet = CharSet.Ansi)] static extern bool EnumDisplaySettings(string device, int index, ref DevMode mode);
        [DllImport("user32", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr hwnd, uint flags, IntPtr param);
        [DllImport("user32", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettingsEx(string device, IntPtr mode, IntPtr hwnd, uint flags, IntPtr param);

        static DevMode NewMode() { return new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) }; }

        static DisplayMode Wrap(DevMode m)
        {
            return new DisplayMode { DmPelsWidth = m.Width, DmPelsHeight = m.Height, DmBitsPerPel = m.BitsPerPel, DmDisplayFrequency = m.Frequency, DmDisplayFixedOutput = m.FixedOutput };
        }

        public static List<DisplayMode> Modes(string device)
        {
            var result = new List<DisplayMode>();
            var seen = new HashSet<DisplayMode>();
            var m = NewMode();
            for (int i = 0; EnumDisplaySettings(device, i, ref m); i++)
            {
                var w = Wrap(m);
                if (seen.Add(w)) result.Add(w);
            }
            return result;
        }

        /// <summary>Temporary (CDS_FULLSCREEN) switch: the registry mode is never overwritten.</summary>
        public static bool SetMode(string device, DisplayMode target)
        {
            var m = NewMode();
            if (!EnumDisplaySettings(device, -1, ref m) || Wrap(m).Equals(target)) return false;
            m.Width = target.DmPelsWidth; m.Height = target.DmPelsHeight; m.BitsPerPel = target.DmBitsPerPel;
            m.Frequency = target.DmDisplayFrequency; m.FixedOutput = target.DmDisplayFixedOutput;
            m.Fields = 0x40000 | 0x80000 | 0x100000 | 0x400000 | 0x20000000;
            return ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, 4, IntPtr.Zero) == 0;
        }

        public static void RestoreMode(string device) { ChangeDisplaySettingsEx(device, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); }
    }
}
