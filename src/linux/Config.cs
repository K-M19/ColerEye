namespace ColerEye;

/// <summary>~/Documents/ColerEye/config, one "app &lt;level&gt; &lt;name&gt;" line per game.</summary>
static class Config
{
    static readonly string Home = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x
        ? x : Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? ".", ".config");
    public static readonly string Folder = Paths.Data;
    static readonly string AutostartFile = Path.Combine(Home, "autostart", "coloreye.desktop");

    public static readonly SortedDictionary<string, int> Apps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Filter settings per app; kept even while the app uses saturation only.</summary>
    public static readonly Dictionary<string, (bool On, ColorFilter Filter)> Filters = new(StringComparer.OrdinalIgnoreCase);

    public static ColorFilter Look(string name) => Filters.TryGetValue(name, out var f) && f.On
        ? f.Filter : new ColorFilter { Saturation = Apps[name] };

    public static void Load()
    {
        Paths.Migrate(Path.Combine(Home, "coloreye"), "config");   // up to 1.4
        string file = Path.Combine(Folder, "config");
        if (!File.Exists(file)) return;
        foreach (var line in File.ReadLines(file))
        {
            var part = line.Split(' ', 3);
            if (part.Length == 3 && part[0] == "app" && int.TryParse(part[1], out int level))
                Apps[part[2]] = Math.Clamp(level, 0, 200);
            else if (part.Length == 3 && part[0] == "filter" && part[1].Length > 2)
                Filters[part[2]] = (part[1][0] == '1', ColorFilter.Parse(part[1][2..]));
        }
    }

    public static void Save()
    {
        Directory.CreateDirectory(Folder);
        string file = Path.Combine(Folder, "config");
        File.WriteAllLines(file + ".tmp", Apps.Select(a => $"app {a.Value} {a.Key}")
            .Concat(Filters.Where(f => Apps.ContainsKey(f.Key)).Select(f => $"filter {(f.Value.On ? 1 : 0)},{f.Value.Filter.Serialize()} {f.Key}")));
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
