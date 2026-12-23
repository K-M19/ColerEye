using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ColerEye
{
    /// <summary>Data folder shared by the Windows and Linux builds: Documents/ColerEye.</summary>
    static class Paths
    {
        public static readonly string Data = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify), "ColerEye");
        public static readonly string Profiles = Path.Combine(Data, "profile");

        /// <summary>Moves files of an older version; a file already at the new place is never overwritten.</summary>
        public static void Migrate(string oldFolder, params string[] files)
        {
            foreach (var name in files)
            {
                try
                {
                    string from = Path.Combine(oldFolder, name), to = Path.Combine(Data, name);
                    if (!File.Exists(from) || File.Exists(to)) continue;
                    Directory.CreateDirectory(Data);
                    File.Move(from, to);
                }
                catch (IOException) { }                     // the old file stays where it is
                catch (UnauthorizedAccessException) { }
            }
            try { if (Directory.Exists(oldFolder) && !Directory.EnumerateFileSystemEntries(oldFolder).Any()) Directory.Delete(oldFolder); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>A named look (mode, saturation level, filter). The same file works on Windows and Linux.</summary>
    class Profile
    {
        public const string Extension = ".colereye";
        const string Header = "ColerEyeProfile=1";

        public bool UseFilter;
        public int Level = 100;
        public ColorFilter Filter = new ColorFilter();

        public static string SafeName(string name)
        {
            var chars = (name ?? "").Trim().Select(c => c < 32 || "<>:\"/\\|?*".IndexOf(c) >= 0 ? '_' : c).ToArray();
            string safe = new string(chars).Trim(' ', '.');
            if (safe.Length > 80) safe = safe.Substring(0, 80).Trim(' ', '.');
            // Reserved device names on Windows.
            string stem = safe.Split('.')[0].ToUpperInvariant();
            bool reserved = stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL"
                || (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3]));
            return reserved ? "_" + safe : safe;
        }

        public static string PathOf(string name) { return Path.Combine(Paths.Profiles, SafeName(name) + Extension); }

        public static List<string> Names()
        {
            if (!Directory.Exists(Paths.Profiles)) return new List<string>();
            return Directory.GetFiles(Paths.Profiles, "*" + Extension).Select(Path.GetFileNameWithoutExtension)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public void Save(string path)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(folder);
            File.WriteAllLines(path, new[]
            {
                Header,
                "mode=" + (UseFilter ? "filter" : "saturation"),
                "level=" + Level.ToString(CultureInfo.InvariantCulture),
                "filter=" + Filter.Serialize(),
            });
        }

        /// <exception cref="InvalidDataException">Not a profile file.</exception>
        public static Profile Load(string path)
        {
            if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Not a ColerEye profile.");
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || lines[0].Trim() != Header) throw new InvalidDataException("Not a ColerEye profile.");
            var p = new Profile();
            foreach (var line in lines)
            {
                int level;
                if (line.StartsWith("mode=")) p.UseFilter = line.Substring(5).Trim() == "filter";
                else if (line.StartsWith("level=") && int.TryParse(line.Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out level))
                    p.Level = Math.Max(0, Math.Min(200, level));
                else if (line.StartsWith("filter=")) p.Filter = ColorFilter.Parse(line.Substring(7));
            }
            return p;
        }
    }
}
