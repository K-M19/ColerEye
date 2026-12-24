using System;
using System.Globalization;
using System.Linq;

namespace ColerEye
{
    public enum ColorEffect { None, BlackWhite, Sepia, Protanopia, Deuteranopia, Tritanopia }

    /// <summary>
    /// NVIDIA Freestyle style color filter. Tone settings become a per-channel curve (gamma ramp),
    /// saturation and effects become a 3x3 matrix, so nothing is injected into the game.
    /// Formulas follow the ReShade shaders Levels, Tonemap, Tint, Monochrome and Daltonize.
    /// </summary>
    public class ColorFilter
    {
        public int Exposure, Contrast, Highlights, Shadows, Gamma, Temperature, TintHue, TintStrength, BlackPoint;
        public int WhitePoint = 255, Saturation = 100;
        public ColorEffect Effect;

        public sealed class Slider
        {
            public string Name; public int Min, Max;
            public Func<ColorFilter, int> Get; public Action<ColorFilter, int> Set;
        }

        static Slider S(string name, int min, int max, Func<ColorFilter, int> get, Action<ColorFilter, int> set)
        {
            return new Slider { Name = name, Min = min, Max = max, Get = get, Set = set };
        }

        // The order is also the order in the Linux config file: only append.
        public static readonly Slider[] Sliders =
        {
            S("Exposure", -100, 100, f => f.Exposure, (f, v) => f.Exposure = v),
            S("Contrast", -100, 100, f => f.Contrast, (f, v) => f.Contrast = v),
            S("Highlights", -100, 100, f => f.Highlights, (f, v) => f.Highlights = v),
            S("Shadows", -100, 100, f => f.Shadows, (f, v) => f.Shadows = v),
            S("Gamma", -100, 100, f => f.Gamma, (f, v) => f.Gamma = v),
            S("Black point", 0, 100, f => f.BlackPoint, (f, v) => f.BlackPoint = v),
            S("White point", 155, 255, f => f.WhitePoint, (f, v) => f.WhitePoint = v),
            S("Temperature", -100, 100, f => f.Temperature, (f, v) => f.Temperature = v),
            S("Tint color", 0, 360, f => f.TintHue, (f, v) => f.TintHue = v),
            S("Tint intensity", 0, 100, f => f.TintStrength, (f, v) => f.TintStrength = v),
            S("Saturation %", 0, 200, f => f.Saturation, (f, v) => f.Saturation = v),
        };

        public static readonly string[] EffectNames =
            { "None", "Black & white", "Sepia", "Protanopia assist", "Deuteranopia assist", "Tritanopia assist" };

        public static readonly string[] PresetNames =
            { "Default", "Vivid", "Warm", "Cool", "Cinematic", "Dark scenes", "Black & white", "Sepia" };

        public static ColorFilter Preset(int index)
        {
            switch (index)
            {
                case 1: return new ColorFilter { Saturation = 140, Contrast = 20 };
                case 2: return new ColorFilter { Temperature = 40 };
                case 3: return new ColorFilter { Temperature = -40 };
                case 4: return new ColorFilter { Contrast = 30, Saturation = 80, Temperature = 12, BlackPoint = 8 };
                case 5: return new ColorFilter { Shadows = 70, Gamma = 25, Saturation = 120 };
                case 6: return new ColorFilter { Effect = ColorEffect.BlackWhite };
                case 7: return new ColorFilter { Effect = ColorEffect.Sepia };
                default: return new ColorFilter();
            }
        }

        /// <summary>The preset with exactly these values (0 = Default), or -1 for a custom look.</summary>
        public int PresetIndex()
        {
            for (int i = 0; i < PresetNames.Length; i++)
            {
                var p = Preset(i);
                if (p.Effect == Effect && Sliders.All(s => s.Get(p) == s.Get(this))) return i;
            }
            return -1;
        }

        public ColorFilter Clone() { return (ColorFilter)MemberwiseClone(); }

        /// <summary>Keeps values from a hand-edited config inside the slider ranges.</summary>
        public ColorFilter Clamp()
        {
            foreach (var s in Sliders) s.Set(this, Math.Max(s.Min, Math.Min(s.Max, s.Get(this))));
            if (!Enum.IsDefined(typeof(ColorEffect), Effect)) Effect = ColorEffect.None;
            return this;
        }

        /// <summary>Compact form of all values, used to compare looks.</summary>
        public string Serialize()
        {
            return string.Join(",", Sliders.Select(s => s.Get(this).ToString(CultureInfo.InvariantCulture))) + "," + (int)Effect;
        }

        /// <summary>Reads the comma separated form used by the old text files.</summary>
        public static ColorFilter Parse(string text)
        {
            var f = new ColorFilter();
            var part = text.Split(',');
            int v;
            for (int i = 0; i < Sliders.Length && i < part.Length; i++)
                if (int.TryParse(part[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) Sliders[i].Set(f, v);
            if (part.Length > Sliders.Length && int.TryParse(part[Sliders.Length], out v)) f.Effect = (ColorEffect)v;
            return f.Clamp();
        }

        [System.Text.Json.Serialization.JsonIgnore]
        public bool HasCurve
        {
            get
            {
                return Exposure != 0 || Contrast != 0 || Highlights != 0 || Shadows != 0 || Gamma != 0
                    || Temperature != 0 || TintStrength != 0 || BlackPoint != 0 || WhitePoint != 255;
            }
        }

        static double Unit(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }

        /// <summary>Output (0..1) of channel 0=R, 1=G, 2=B for input x (0..1).</summary>
        public double Curve(int channel, double x)
        {
            x = Unit((x * 255 - BlackPoint) / (WhitePoint - BlackPoint));                  // Levels
            x = Unit(x * Math.Pow(2, Exposure / 100.0));                                    // Tonemap exposure
            x = Math.Pow(x, Math.Pow(2, -Gamma / 100.0));                                   // Tonemap gamma
            x += Shadows / 100.0 * 0.8 * x * (1 - x) * (1 - x);                             // ends stay fixed
            x += Highlights / 100.0 * 0.8 * x * x * (1 - x);
            double c = Contrast / 100.0;
            x = c >= 0 ? x + c * (x * x * (3 - 2 * x) - x) : 0.5 + (x - 0.5) * (1 + c / 2); // S-curve / flatten

            double t = Temperature / 100.0;
            double gain = channel == 0 ? 1 + Math.Min(0, t) * 0.25 : channel == 2 ? 1 - Math.Max(0, t) * 0.25 : 1 - Math.Abs(t) * 0.06;
            // Tint: hue -> RGB, then attenuate the other channels.
            double k = ((channel == 0 ? 5 : channel == 1 ? 3 : 1) + TintHue / 60.0) % 6;
            double hue = 1 - Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)));
            gain *= 1 - TintStrength / 100.0 * (1 - hue) * 0.5;
            return Unit(x * gain);
        }

        static double[] Daltonize(int type, double r, double g, double b)
        {
            double l = 17.8824 * r + 43.5161 * g + 4.11935 * b;
            double m = 3.45565 * r + 27.1554 * g + 3.86714 * b;
            double s = 0.0299566 * r + 0.184309 * g + 1.46709 * b;
            if (type == 0) l = 2.02344 * m - 2.52581 * s;
            else if (type == 1) m = 0.494207 * l + 1.24827 * s;
            else s = -0.395913 * l + 0.801109 * m;
            double er = r - (0.0809444479 * l - 0.130504409 * m + 0.116721066 * s);
            double eg = g - (-0.0102485335 * l + 0.0540193266 * m - 0.113614708 * s);
            double eb = b - (-0.000365296938 * l - 0.00412161469 * m + 0.693511405 * s);
            return new[] { r, g + 0.7 * er + eg, b + 0.7 * er + eb };
        }

        double[,] EffectMatrix()
        {
            switch (Effect)
            {
                case ColorEffect.BlackWhite:
                    return new[,] { { 0.21, 0.72, 0.07 }, { 0.21, 0.72, 0.07 }, { 0.21, 0.72, 0.07 } };
                case ColorEffect.Sepia:
                    return new[,] { { 0.393, 0.769, 0.189 }, { 0.349, 0.686, 0.168 }, { 0.272, 0.534, 0.131 } };
                case ColorEffect.None:
                    return new double[,] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
                default:
                    var m = new double[3, 3];
                    int type = Effect - ColorEffect.Protanopia;
                    for (int i = 0; i < 3; i++)
                    {
                        var column = Daltonize(type, i == 0 ? 1 : 0, i == 1 ? 1 : 0, i == 2 ? 1 : 0);
                        for (int o = 0; o < 3; o++) m[o, i] = column[o];
                    }
                    return m;
            }
        }

        /// <summary>[output, input]: saturation (Rec.709 luma) first, then the effect.</summary>
        public double[,] Matrix()
        {
            double[] luma = { 0.2126, 0.7152, 0.0722 };
            double s = Saturation / 100.0;
            var effect = EffectMatrix();
            var result = new double[3, 3];
            for (int o = 0; o < 3; o++)
                for (int i = 0; i < 3; i++)
                    for (int k = 0; k < 3; k++)
                        result[o, i] += effect[o, k] * ((1 - s) * luma[i] + (k == i ? s : 0));
            return result;
        }
    }
}
