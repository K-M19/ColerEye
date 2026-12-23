using System.Runtime.InteropServices;

namespace ColerEye;

static class Program
{
    public static volatile bool Stop;

    static int Main(string[] args)
    {
        Config.Load();
        Gtk.g_set_prgname("ColerEye");   // window class, also when started as "dotnet ColerEye.dll"
        bool gui = Gtk.gtk_init_check(0, 0);
        X11.Open();
        if (args.Contains("doctor")) return Doctor(gui);
        if (!gui) { Console.Error.WriteLine("ColerEye: no graphical session found."); return 1; }

        string lockFile = Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Path.GetTempPath(), $"coloreye-{Environment.UserName}.lock");
        FileStream single;
        try { single = new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { Console.Error.WriteLine("ColerEye is already running."); return 1; }

        using (single)
        {
            void Quit(PosixSignalContext c) { c.Cancel = true; Stop = true; }
            using var term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Quit);
            using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Quit);
            _ = new MainWindow(args.Contains("-minimized"));
            Gtk.gtk_main();
            X11.Reset();
        }
        return 0;
    }

    static int Doctor(bool gui)
    {
        Console.WriteLine($"session: {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") ?? "?"}");
        Console.WriteLine($"wayland: {(X11.Wayland ? "yes (not supported)" : "no")}\ngui: {(gui ? "ok" : "no display")}\nNVIDIA driver: {(X11.HasNvidia ? "yes" : "no")}");
        if (X11.Ready)
        {
            foreach (var o in X11.Outputs()) Console.WriteLine($"  {o.Name}: CTM {(o.Ctm ? "yes" : "no")}");
            Console.WriteLine($"focused window can be detected: {(X11.ActiveWindow != 0 ? "yes" : "no")}");
        }
        return 0;
    }
}
