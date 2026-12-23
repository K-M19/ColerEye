namespace ColerEye;

/// <summary>~/.config/coloreye/config, one "app &lt;level&gt; &lt;name&gt;" line per game.</summary>
static class Config
{
    static readonly string Home = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x
        ? x : Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? ".", ".config");
    public static readonly string Folder = Path.Combine(Home, "coloreye");
    static readonly string AutostartFile = Path.Combine(Home, "autostart", "coloreye.desktop");

    public static readonly SortedDictionary<string, int> Apps = new(StringComparer.OrdinalIgnoreCase);

    public static void Load()
    {
        string file = Path.Combine(Folder, "config");
        if (!File.Exists(file)) return;
        foreach (var line in File.ReadLines(file))
        {
            var part = line.Split(' ', 3);
            if (part.Length == 3 && part[0] == "app" && int.TryParse(part[1], out int level))
                Apps[part[2]] = Math.Clamp(level, 0, 200);
        }
    }

    public static void Save()
    {
        Directory.CreateDirectory(Folder);
        string file = Path.Combine(Folder, "config");
        File.WriteAllLines(file + ".tmp", Apps.Select(a => $"app {a.Value} {a.Key}"));
        File.Move(file + ".tmp", file, true);
    }

    public static bool Autostart
    {
        get => File.Exists(AutostartFile);
        set
        {
            if (!value) { File.Delete(AutostartFile); return; }
            // Inside an AppImage the process path is a temporary mount: register the .AppImage itself.
            string exe = Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } image ? image : Environment.ProcessPath;
            Directory.CreateDirectory(Path.GetDirectoryName(AutostartFile));
            File.WriteAllText(AutostartFile, $"[Desktop Entry]\nType=Application\nName=ColerEye\nExec=\"{exe}\" -minimized\nTerminal=false\n");
        }
    }
}
