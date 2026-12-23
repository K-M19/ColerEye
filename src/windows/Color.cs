using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ColerEye
{
    /// <summary>Hardware saturation control. Levels are percent: 100 = neutral.</summary>
    interface IColorBackend : IDisposable
    {
        string Name { get; }
        bool Owns(string device);              // device = "\\.\DISPLAY1"
        void Set(string device, int percent);
    }

    sealed class NvidiaBackend : IColorBackend
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct DvcInfo { public uint Version; public int Current, Min, Max; }

        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr Query(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NoArgs();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] delegate int FindDisplay(string name, out IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetDvc(IntPtr display, uint outputId, ref DvcInfo info);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetDvc(IntPtr display, uint outputId, int level);

        NoArgs _unload; FindDisplay _find; GetDvc _get; SetDvc _set;

        public string Name { get { return "NVIDIA"; } }

        static T Bind<T>(uint id) where T : class
        {
            IntPtr p = Query(id);
            if (p == IntPtr.Zero) throw new NotSupportedException("NVAPI function missing");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        public static NvidiaBackend TryCreate()
        {
            try
            {
                var b = new NvidiaBackend();
                if (Bind<NoArgs>(0x0150E828)() != 0) return null;          // Initialize
                b._unload = Bind<NoArgs>(0xD22BDD7E);
                b._find = Bind<FindDisplay>(0x35C29134);
                b._get = Bind<GetDvc>(0x4085DE45);
                b._set = Bind<SetDvc>(0x172409B4);
                return b;
            }
            catch (Exception ex) { Log.Write("NVAPI: " + ex.Message); return null; }
        }

        bool Read(string device, out IntPtr h, out DvcInfo info)
        {
            info = new DvcInfo { Version = (uint)Marshal.SizeOf(typeof(DvcInfo)) | 0x10000 };
            return _find(device, out h) == 0 && _get(h, 0, ref info) == 0;
        }

        public bool Owns(string device) { IntPtr h; DvcInfo i; return Read(device, out h, out i); }

        public void Set(string device, int percent)
        {
            IntPtr h; DvcInfo i;
            if (!Read(device, out h, out i)) return;
            int level = Levels.ToNvidia(percent, i.Min, i.Max);
            if (level != i.Current) _set(h, 0, level);
        }

        public void Dispose() { _unload(); }
    }

    sealed class AmdBackend : IColorBackend
    {
        const int Saturation = 4;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct AdapterInfo
        {
            public int Size, AdapterIndex;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Udid;
            public int Bus, Device, Function, Vendor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AdapterName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DisplayName;
            public int Present, Exist;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPath;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPathExt;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Pnp;
            public int OsDisplayIndex;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct DisplayInfo
        {
            public int LogicalIndex, PhysicalIndex, LogicalAdapter, PhysicalAdapter, Controller;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Manufacturer;
            public int Type, OutputType, Connector, Mask, Value;
        }

        delegate IntPtr Alloc(int size);
        delegate int Create(Alloc alloc, int connectedOnly);
        delegate int Destroy();
        delegate int Count(ref int n);
        delegate int Adapters(IntPtr buffer, int size);
        delegate int Displays(int adapter, ref int n, out IntPtr list, int forceDetect);
        delegate int ColorGet(int adapter, int display, int type, ref int cur, ref int def, ref int min, ref int max, ref int step);
        delegate int ColorSet(int adapter, int display, int type, int value);

        sealed class Output { public string Device; public int Adapter, Display, Min, Max, Current; }

        static readonly Alloc Allocator = Marshal.AllocCoTaskMem;
        readonly List<Output> _outputs = new List<Output>();
        IntPtr _dll; Destroy _destroy; ColorSet _set;

        public string Name { get { return "AMD"; } }

        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr LoadLibrary(string name);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);

        T Bind<T>(string name) where T : class
        {
            IntPtr p = GetProcAddress(_dll, name);
            if (p == IntPtr.Zero) throw new NotSupportedException(name);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        public static AmdBackend TryCreate()
        {
            var b = new AmdBackend();
            b._dll = LoadLibrary("atiadlxx.dll");
            if (b._dll == IntPtr.Zero) b._dll = LoadLibrary("atiadlxy.dll");
            if (b._dll == IntPtr.Zero) return null;
            try { return b.Init() ? b : null; }
            catch (Exception ex) { Log.Write("ADL: " + ex.Message); return null; }
        }

        bool Init()
        {
            if (Bind<Create>("ADL_Main_Control_Create")(Allocator, 1) != 0) return false;
            _destroy = Bind<Destroy>("ADL_Main_Control_Destroy");
            _set = Bind<ColorSet>("ADL_Display_Color_Set");
            var get = Bind<ColorGet>("ADL_Display_Color_Get");
            var displays = Bind<Displays>("ADL_Display_DisplayInfo_Get");

            int count = 0;
            if (Bind<Count>("ADL_Adapter_NumberOfAdapters_Get")(ref count) != 0 || count <= 0) return false;

            int stride = Marshal.SizeOf(typeof(AdapterInfo)), size = stride * count;
            IntPtr adapters = Marshal.AllocCoTaskMem(size);
            try
            {
                if (Bind<Adapters>("ADL_Adapter_AdapterInfo_Get")(adapters, size) != 0) return false;
                var seen = new HashSet<string>();
                for (int a = 0; a < count; a++)
                {
                    var info = (AdapterInfo)Marshal.PtrToStructure(adapters + a * stride, typeof(AdapterInfo));
                    int n = 0; IntPtr list;
                    if (displays(info.AdapterIndex, ref n, out list, 0) != 0) continue;
                    int step = Marshal.SizeOf(typeof(DisplayInfo));
                    for (int d = 0; d < n; d++)
                    {
                        var di = (DisplayInfo)Marshal.PtrToStructure(list + d * step, typeof(DisplayInfo));
                        if (di.LogicalAdapter != info.AdapterIndex) continue;
                        int cur = 0, def = 0, min = 0, max = 0, inc = 0;
                        if (get(info.AdapterIndex, di.LogicalIndex, Saturation, ref cur, ref def, ref min, ref max, ref inc) != 0) continue;
                        if (!seen.Add(info.DisplayName + "|" + di.LogicalIndex)) continue;
                        _outputs.Add(new Output { Device = info.DisplayName, Adapter = info.AdapterIndex, Display = di.LogicalIndex, Min = min, Max = max, Current = cur });
                    }
                    Marshal.FreeCoTaskMem(list);
                }
            }
            finally { Marshal.FreeCoTaskMem(adapters); }
            return _outputs.Count > 0;
        }

        public bool Owns(string device) { return _outputs.Exists(o => o.Device == device); }

        public void Set(string device, int percent)
        {
            foreach (var o in _outputs)
            {
                if (o.Device != device) continue;
                int v = Math.Max(o.Min, Math.Min(o.Max, percent));
                if (v != o.Current && _set(o.Adapter, o.Display, Saturation, v) == 0) o.Current = v;
            }
        }

        public void Dispose() { _destroy(); }
    }

    /// <summary>Works on any GPU (Intel included) through the Windows compositor. Affects the whole desktop.</summary>
    sealed class CompositorBackend : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Effect { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)] public float[] M; }

        [DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DllImport("Magnification.dll")] static extern bool MagUninitialize();
        [DllImport("Magnification.dll")] static extern bool MagSetFullscreenColorEffect(ref Effect effect);

        bool _ready;
        int _current = 100;

        public void Set(int percent)
        {
            if (percent == _current) return;
            try
            {
                if (!_ready) _ready = MagInitialize();
                var e = new Effect { M = Levels.Matrix(percent) };
                if (_ready && MagSetFullscreenColorEffect(ref e)) _current = percent;
                else Log.Write("Magnification API refused the color effect");
            }
            catch (Exception ex) { Log.Write("Magnification: " + ex.Message); }
        }

        public void Dispose() { Set(100); if (_ready) MagUninitialize(); _ready = false; }
    }

    /// <summary>Picks a backend per monitor, so hybrid and multi-GPU machines work.</summary>
    sealed class ColorManager : IDisposable
    {
        readonly List<IColorBackend> _backends = new List<IColorBackend>();
        readonly CompositorBackend _compositor = new CompositorBackend();
        readonly Dictionary<string, IColorBackend> _owners = new Dictionary<string, IColorBackend>();

        public ColorManager()
        {
            IColorBackend nv = NvidiaBackend.TryCreate(), amd = AmdBackend.TryCreate();
            if (nv != null) _backends.Add(nv);
            if (amd != null) _backends.Add(amd);
        }

        IColorBackend Owner(string device)
        {
            IColorBackend b;
            if (!_owners.TryGetValue(device, out b))
                _owners[device] = b = _backends.Find(x => x.Owns(device));
            return b;
        }

        public void Refresh() { _owners.Clear(); }

        public bool Has(string name) { return _backends.Exists(b => b.Name == name); }

        /// <summary>True if any monitor can go below 100 %.</summary>
        public bool CanDesaturate
        {
            get { return Array.Exists(Screen.AllScreens, s => Owner(s.DeviceName) == null || Owner(s.DeviceName).Name != "NVIDIA"); }
        }

        public string Describe()
        {
            var names = new List<string>();
            foreach (var s in Screen.AllScreens)
            {
                var o = Owner(s.DeviceName);
                string n = o == null ? "Intel/Other" : o.Name;
                if (!names.Contains(n)) names.Add(n);
            }
            return string.Join(" + ", names.ToArray());
        }

        /// <summary>Gives <paramref name="target"/> the level; every other monitor goes back to neutral.</summary>
        public void Apply(Screen target, int percent)
        {
            bool viaCompositor = Owner(target.DeviceName) == null;
            _compositor.Set(viaCompositor ? percent : 100);
            foreach (var s in Screen.AllScreens)
            {
                var o = Owner(s.DeviceName);
                if (o != null) o.Set(s.DeviceName, !viaCompositor && s.DeviceName == target.DeviceName ? percent : 100);
            }
        }

        public void Dispose()
        {
            Apply(Screen.PrimaryScreen, 100);
            _compositor.Dispose();
            foreach (var b in _backends) b.Dispose();
            _backends.Clear();
            _owners.Clear();
        }
    }
}
