using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace ColerEye
{
    public static class Levels
    {
        public const int Max = 200;

        public static int ToNvidia(int percent, int min, int max)
        {
            int p = Math.Max(0, Math.Min(100, percent - 100));
            return min + (p * (max - min) + 50) / 100;
        }

        /// <summary>5x5 color matrix for the compositor (row vector convention).</summary>
        public static float[] Compositor(double[,] color)
        {
            var m = new float[25];
            for (int i = 0; i < 3; i++)
                for (int o = 0; o < 3; o++)
                    m[i * 5 + o] = (float)color[o, i];
            m[18] = m[24] = 1;
            return m;
        }
    }

    public class DisplayMode
    {
        public uint DmPelsWidth { get; set; }
        public uint DmPelsHeight { get; set; }
        public uint DmBitsPerPel { get; set; }
        public uint DmDisplayFrequency { get; set; }
        public uint DmDisplayFixedOutput { get; set; }

        public override string ToString()
        {
            string scaling = DmDisplayFixedOutput == 1 ? "Stretch" : DmDisplayFixedOutput == 2 ? "Center" : "Default";
            return string.Format("{0} x {1} @ {2} hz ({3} bit, {4})", DmPelsWidth, DmPelsHeight, DmDisplayFrequency, DmBitsPerPel, scaling);
        }

        public override bool Equals(object obj)
        {
            var o = obj as DisplayMode;
            return o != null && o.DmPelsWidth == DmPelsWidth && o.DmPelsHeight == DmPelsHeight && o.DmBitsPerPel == DmBitsPerPel
                && o.DmDisplayFrequency == DmDisplayFrequency && o.DmDisplayFixedOutput == DmDisplayFixedOutput;
        }

        public override int GetHashCode() { return ToString().GetHashCode(); }
    }

    public class ApplicationSetting
    {
        public string Name { get; set; }
        public string FileName { get; set; }
        public int IngameLevel { get; set; }
        public bool UseFilter { get; set; }          // false: saturation only (IngameLevel)
        public ColorFilter Filter { get; set; }

        /// <summary>What to show while this app has focus.</summary>
        public ColorFilter Look()
        {
            return UseFilter && Filter != null ? Filter.Clamp() : new ColorFilter { Saturation = IngameLevel };
        }
        public bool IsResolutionChangeNeeded { get; set; }
        public DisplayMode ResolutionSettings { get; set; }
    }

    static class Store
    {
        public static readonly string Folder = Paths.Data;

        /// <summary>Versions up to 1.4 kept everything in %APPDATA%\ColerEye.</summary>
        public static void Migrate()
        {
            Paths.Migrate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ColerEye"),
                "apps.xml", "applicationData.xml", "ColerEye.log");
            Profile.MigrateAll();
        }
        static readonly string Current = Path.Combine(Folder, "apps.json");
        static readonly string Xml = Path.Combine(Folder, "apps.xml");                 // ColerEye 2.x
        static readonly string Legacy = Path.Combine(Folder, "applicationData.xml");   // ColerEye 1.x

        /// <param name="legacyNvidia">1.x stored raw NVIDIA levels (0-63); convert them to percent.</param>
        public static List<ApplicationSetting> Load(bool legacyNvidia)
        {
            if (File.Exists(Current))
            {
                try { return Json.Read<List<ApplicationSetting>>(Current) ?? new List<ApplicationSetting>(); }
                catch (Exception ex)
                {
                    // Keep the unreadable file: the next Save would overwrite it.
                    Log.Write("Load: " + ex);
                    try { File.Copy(Current, Current + ".bad", true); } catch (IOException) { }
                    return new List<ApplicationSetting>();
                }
            }

            // First start after the update: convert the old XML file, which stays as a backup.
            bool legacy = !File.Exists(Xml);
            string file = legacy ? Legacy : Xml;
            if (!File.Exists(file)) return new List<ApplicationSetting>();
            try
            {
                List<ApplicationSetting> list;
                using (var r = File.OpenRead(file))
                    list = (List<ApplicationSetting>)new XmlSerializer(typeof(List<ApplicationSetting>)).Deserialize(r);
                if (legacy && legacyNvidia)
                    foreach (var a in list) a.IngameLevel = 100 + (Math.Max(0, Math.Min(63, a.IngameLevel)) * 100 + 31) / 63;
                Save(list);
                return list;
            }
            catch (Exception ex) { Log.Write("Load: " + ex); return new List<ApplicationSetting>(); }
        }

        public static void Save(List<ApplicationSetting> list)
        {
            try { Json.Write(Current, list); }
            catch (Exception ex) { Log.Write("Save: " + ex); }
        }
    }

    static class Log
    {
        public static void Write(string message)
        {
            try
            {
                Directory.CreateDirectory(Store.Folder);
                File.AppendAllText(Path.Combine(Store.Folder, "ColerEye.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
