using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ColerEye;

record Output(nint Id, nint Crtc, string Name, int X, int Y, int W, int H, bool Ctm);

/// <summary>AMD / Intel: RandR "CTM" property. NVIDIA driver: nvidia-settings.</summary>
static class X11
{
    const string Lib = "libX11.so.6", Rr = "libXrandr.so.2";

    [DllImport(Lib)] static extern nint XOpenDisplay(nint name);
    [DllImport(Lib)] static extern nint XDefaultRootWindow(nint d);
    [DllImport(Lib)] static extern nint XInternAtom(nint d, string name, bool onlyIfExists);
    [DllImport(Lib)] static extern int XFree(nint p);
    [DllImport(Lib)] static extern int XSync(nint d, bool discard);
    [DllImport(Lib)] static extern int XFlush(nint d);
    [DllImport(Lib)] static extern int XGetWindowProperty(nint d, nint w, nint property, nint offset, nint length, bool delete, nint reqType,
        out nint type, out int format, out nint count, out nint after, out nint data);
    [DllImport(Lib)] static extern int XGetWindowAttributes(nint d, nint w, byte[] attributes);
    [DllImport(Lib)] static extern bool XTranslateCoordinates(nint d, nint src, nint dst, int x, int y, out int rx, out int ry, out nint child);
    [DllImport(Lib)] static extern int XGetClassHint(nint d, nint w, nint[] hint);
    [DllImport(Lib)] static extern nint XSetErrorHandler(ErrorHandler handler);

    [DllImport(Rr)] static extern nint XRRGetScreenResourcesCurrent(nint d, nint root);
    [DllImport(Rr)] static extern void XRRFreeScreenResources(nint res);
    [DllImport(Rr)] static extern nint XRRGetOutputInfo(nint d, nint res, nint output);
    [DllImport(Rr)] static extern void XRRFreeOutputInfo(nint info);
    [DllImport(Rr)] static extern nint XRRGetCrtcInfo(nint d, nint res, nint crtc);
    [DllImport(Rr)] static extern void XRRFreeCrtcInfo(nint info);
    [DllImport(Rr)] static extern nint XRRListOutputProperties(nint d, nint output, out int count);
    [DllImport(Rr)] static extern void XRRChangeOutputProperty(nint d, nint output, nint property, nint type, int format, int mode, nint[] data, int count);

    [DllImport(Rr)] static extern int XRRGetCrtcGammaSize(nint d, nint crtc);
    [DllImport(Rr)] static extern nint XRRGetCrtcGamma(nint d, nint crtc);
    [DllImport(Rr)] static extern nint XRRAllocGamma(int size);
    [DllImport(Rr)] static extern void XRRSetCrtcGamma(nint d, nint crtc, nint gamma);
    [DllImport(Rr)] static extern void XRRFreeGamma(nint gamma);

    delegate int ErrorHandler(nint display, nint error);
    static readonly ErrorHandler IgnoreErrors = (_, _) => 0;   // windows may vanish while being read
    static readonly Dictionary<nint, (string Matrix, int Width, int Height)> Applied = new();
    static readonly Dictionary<nint, (string Curve, int Width, int Height)> Curved = new();
    static readonly Dictionary<nint, short[][]> OriginalGamma = new();
    static nint _display, _root;

    public static readonly bool Wayland = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
    public static bool HasNvidia => File.Exists("/proc/driver/nvidia/version");
    public static bool Ready => _display != 0;

    /// <summary>Call after GTK has installed its own error handler.</summary>
    public static bool Open()
    {
        if (Wayland) return false;
        _display = XOpenDisplay(0);
        if (_display == 0) return false;
        _root = XDefaultRootWindow(_display);
        XSetErrorHandler(IgnoreErrors);
        return true;
    }

    public static List<Output> Outputs()
    {
        var list = new List<Output>();
        nint res = XRRGetScreenResourcesCurrent(_display, _root);
        if (res == 0) return list;
        nint ctm = XInternAtom(_display, "CTM", false);
        // XRRScreenResources: two Time, ncrtc, crtcs*, noutput, outputs*
        int count = Marshal.ReadInt32(res, 32);
        nint ids = Marshal.ReadIntPtr(res, 40);
        for (int i = 0; i < count; i++)
        {
            nint id = Marshal.ReadIntPtr(ids, i * nint.Size);
            nint info = XRRGetOutputInfo(_display, res, id);
            if (info == 0) continue;
            // XRROutputInfo: Time, crtc, name*, ...
            nint crtc = Marshal.ReadIntPtr(info, 8);
            string name = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(info, 16));
            nint c = crtc == 0 ? 0 : XRRGetCrtcInfo(_display, res, crtc);
            if (c != 0)
            {
                // XRRCrtcInfo: Time, int x, int y, uint width, uint height
                list.Add(new Output(id, crtc, name, Marshal.ReadInt32(c, 8), Marshal.ReadInt32(c, 12),
                    Marshal.ReadInt32(c, 16), Marshal.ReadInt32(c, 20), HasProperty(id, ctm)));
                XRRFreeCrtcInfo(c);
            }
            XRRFreeOutputInfo(info);
        }
        XRRFreeScreenResources(res);
        return list;
    }

    static bool HasProperty(nint output, nint atom)
    {
        nint list = XRRListOutputProperties(_display, output, out int n);
        bool found = false;
        for (int i = 0; i < n; i++) found |= Marshal.ReadIntPtr(list, i * nint.Size) == atom;
        if (list != 0) XFree(list);
        return found;
    }

    /// <summary>Gives <paramref name="target"/> the look and every other monitor a neutral one. Writes only on change.</summary>
    public static void Apply(List<Output> outputs, Output target, ColorFilter look)
    {
        var neutral = new ColorFilter();
        foreach (var o in outputs)
        {
            var f = o == target ? look : neutral;
            SetGamma(o, f);
            // Without CTM only the saturation can be set (NVIDIA driver).
            var wanted = (o.Ctm ? $"{f.Saturation},{(int)f.Effect}" : $"{f.Saturation}", o.W, o.H);
            string plain = o.Ctm ? "100,0" : "100";
            // A monitor that was never touched is already neutral.
            bool known = Applied.TryGetValue(o.Id, out var last);
            if (known ? last == wanted : wanted.Item1 == plain) continue;
            if (o.Ctm) SetCtm(o.Id, f.Matrix());
            else if (!HasNvidia || !SetNvidia(o.Name, f.Saturation)) continue;
            Applied[o.Id] = wanted;
        }
        XFlush(_display);
    }

    public static void Reset()
    {
        if (!Ready) return;
        Apply(Outputs(), null, new ColorFilter());
        XSync(_display, false);
    }

    /// <summary>Tone settings through the CRTC gamma table; the original table is composed in and restored.</summary>
    static void SetGamma(Output o, ColorFilter f)
    {
        bool neutral = !f.HasCurve;
        if (neutral && !OriginalGamma.ContainsKey(o.Crtc)) return;
        var wanted = (neutral ? "" : f.Serialize(), o.W, o.H);
        if (Curved.TryGetValue(o.Crtc, out var last) && last == wanted) return;
        int size = XRRGetCrtcGammaSize(_display, o.Crtc);
        if (size < 2) return;

        // XRRCrtcGamma: int size; ushort *red, *green, *blue
        if (!OriginalGamma.TryGetValue(o.Crtc, out var original))
        {
            nint current = XRRGetCrtcGamma(_display, o.Crtc);
            if (current == 0) return;
            original = new short[3][];
            for (int c = 0; c < 3; c++)
            {
                original[c] = new short[size];
                Marshal.Copy(Marshal.ReadIntPtr(current, 8 + c * 8), original[c], 0, size);
            }
            XRRFreeGamma(current);
            // Some drivers report an empty table: composing with it would black out the screen.
            for (int c = 0; c < 3; c++)
                if ((ushort)original[c][size - 1] < 16384)
                    for (int i = 0; i < size; i++) original[c][i] = unchecked((short)(ushort)(i * 65535 / (size - 1)));
            OriginalGamma[o.Crtc] = original;
        }

        nint gamma = XRRAllocGamma(size);
        for (int c = 0; c < 3; c++)
        {
            var table = original[c];
            if (!neutral)
            {
                table = new short[size];
                for (int i = 0; i < size; i++)
                {
                    double p = f.Curve(c, i / (size - 1.0)) * (size - 1);
                    int low = (int)p, high = Math.Min(size - 1, low + 1);
                    double a = (ushort)original[c][low], b = (ushort)original[c][high];
                    table[i] = unchecked((short)(ushort)Math.Round(a + (b - a) * (p - low)));
                }
            }
            Marshal.Copy(table, 0, Marshal.ReadIntPtr(gamma, 8 + c * 8), size);
        }
        XRRSetCrtcGamma(_display, o.Crtc, gamma);
        XRRFreeGamma(gamma);
        if (neutral) { OriginalGamma.Remove(o.Crtc); Curved.Remove(o.Crtc); }
        else Curved[o.Crtc] = wanted;
    }

    /// <summary>3x3 color matrix as S31.32 sign-magnitude, low word first.</summary>
    static void SetCtm(nint output, double[,] matrix)
    {
        var data = new nint[18];   // Xlib passes format-32 data as long
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                double v = matrix[row, col];
                ulong bits = (ulong)Math.Round(Math.Abs(v) * 4294967296.0);
                if (v < 0) bits |= 1UL << 63;
                data[(row * 3 + col) * 2] = (nint)(bits & 0xffffffff);
                data[(row * 3 + col) * 2 + 1] = (nint)(bits >> 32);
            }
        XRRChangeOutputProperty(_display, output, XInternAtom(_display, "CTM", false), 19 /* XA_INTEGER */, 32, 0, data, 18);
    }

    static bool SetNvidia(string output, int percent)
    {
        // driver range: -1024 (grey) .. 0 (neutral) .. 1023
        int value = (percent - 100) * (percent >= 100 ? 1023 : 1024) / 100;
        try
        {
            var start = new ProcessStartInfo("nvidia-settings") { RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("-a");
            start.ArgumentList.Add($"[dpy:{output}]/DigitalVibrance={value}");
            using var p = Process.Start(start);
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    static nint[] Longs(nint window, string property, int max)
    {
        if (XGetWindowProperty(_display, window, XInternAtom(_display, property, false), 0, max, false, 0,
                out _, out int format, out nint count, out _, out nint data) != 0 || data == 0) return [];
        var result = format == 32 ? new nint[(int)count] : [];
        for (int i = 0; i < result.Length; i++) result[i] = Marshal.ReadIntPtr(data, i * nint.Size);
        XFree(data);
        return result;
    }

    public static nint ActiveWindow => Longs(_root, "_NET_ACTIVE_WINDOW", 1).FirstOrDefault();

    /// <summary>Names a window can be matched by: window class and executable (also Wine / Proton).</summary>
    public static List<string> Names(nint window)
    {
        var names = new List<string>();
        if (window == 0) return names;
        nint pid = Longs(window, "_NET_WM_PID", 1).FirstOrDefault();
        if (pid != 0)
        {
            try
            {
                string exe = File.ReadAllText($"/proc/{pid}/cmdline").Split('\0')[0];
                names.Add(BaseName(exe));
                names.Add(File.ReadAllText($"/proc/{pid}/comm").Trim());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        var hint = new nint[2];
        if (XGetClassHint(_display, window, hint) != 0)
            foreach (var p in hint.Where(p => p != 0))
            {
                names.Add(Marshal.PtrToStringUTF8(p));
                XFree(p);
            }
        names.RemoveAll(string.IsNullOrWhiteSpace);
        return names;
    }

    public static string BaseName(string path)
    {
        string name = path[(path.LastIndexOfAny(['/', '\\']) + 1)..];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    public static Output MonitorOf(nint window, List<Output> outputs)
    {
        var a = new byte[256];
        if (XGetWindowAttributes(_display, window, a) == 0) return null;
        XTranslateCoordinates(_display, window, _root, BitConverter.ToInt32(a, 8) / 2, BitConverter.ToInt32(a, 12) / 2, out int x, out int y, out _);
        return outputs.FirstOrDefault(o => x >= o.X && x < o.X + o.W && y >= o.Y && y < o.Y + o.H) ?? outputs.FirstOrDefault();
    }

    public static IEnumerable<string> RunningApps() =>
        Longs(_root, "_NET_CLIENT_LIST", 1024).Select(w => Names(w).FirstOrDefault()).Where(n => n != null && n != "ColerEye").Distinct().Order();
}
