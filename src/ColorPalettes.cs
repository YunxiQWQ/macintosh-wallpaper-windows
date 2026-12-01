using System;
using Microsoft.Win32;

namespace MacintoshWallpaper
{
    public enum ColorTheme
    {
        Spectrum = 0,         // macOS Sequoia 默认动态光谱循环 (浅色高饱和)
        SpectrumDark = 1,     // macOS Sequoia 深色动态光谱循环
        DynamicAuto = 2,      // 跟随系统/昼夜自动切换浅色/深色光谱
        Accent = 3,           // 同步 Windows 系统强调色
        RainbowDynamic = 4,   // Basic Apple Guy 六色彩虹 (昼夜动态自动切换)
        RainbowLight = 5,     // Basic Apple Guy 六色彩虹 (浅色白底)
        RainbowDark = 6,      // Basic Apple Guy 六色彩虹 (深邃暗黑)
        Blue = 7,             // 经典蓝 (Blue)
        Green = 8,            // 薄荷绿 (Green)
        Lime = 9,             // 青柠绿 (Basic Apple Guy 封面色)
        ClassicBeige = 10,    // 1984 复古暖黄 (Classic Macintosh)
        Orange = 11,          // 活力橙 (Orange)
        Red = 12,             // 珊瑚红 (Red)
        Pink = 13,            // 樱花粉 (Pink)
        Purple = 14,          // 丁香紫 (Purple)
        Gray = 15,            // 经典浅灰 (Gray)
        DarkGray = 16,        // macOS 深空灰 (Dark Gray)
        Random = 17           // 每场景随机切换官方色板
    }

    public struct ThemeColors
    {
        public float TopR, TopG, TopB;
        public float BotR, BotG, BotB;
        public float FgR, FgG, FgB;
        public float ShadowStrength;
        public bool IsRainbow;
    }

    public static class ColorPalettes
    {
        // Calibrated directly from Apple macOS Sequoia Macintosh Dynamic Wallpaper screen-grabs
        private static readonly float[][] SpectrumLightStops = new float[][]
        {
            // topR, topG, topB,  botR, botG, botB,  fgR, fgG, fgB
            new float[] { 246, 115, 149,  244,  70, 114,  203,  52,  92 }, // Pink
            new float[] { 218, 118, 224,  196,  72, 206,  160,  52, 168 }, // Magenta
            new float[] { 152, 147, 246,  120, 112, 243,   96,  89, 202 }, // Purple
            new float[] {  76, 165, 248,   20, 136, 245,    4, 110, 204 }, // Blue
            new float[] {  66, 196, 228,   22, 174, 212,   10, 140, 174 }, // Cyan
            new float[] {  95, 208, 169,   43, 193, 142,   27, 158, 115 }, // Green / Mint
            new float[] { 197, 218, 104,  180, 206,  56,  147, 170,  38 }, // Lime (BAG Hero)
            new float[] { 229, 218,  93,  222, 206,  42,  182, 169,  24 }, // Warm Yellow (1984)
            new float[] { 250, 168,  82,  245, 132,  28,  204, 104,  14 }, // Orange
            new float[] { 255, 112, 102,  255,  68,  54,  213,  49,  37 }, // Red
        };

        private static readonly float[][] SpectrumDarkStops = new float[][]
        {
            new float[] {  56,  20,  34,   34,  10,  20,  196,  68, 112 }, // Dark Pink
            new float[] {  44,  24,  68,   26,  12,  44,  156, 112, 232 }, // Dark Purple
            new float[] {  18,  38,  68,   10,  22,  44,   64, 152, 242 }, // Dark Blue
            new float[] {  16,  48,  42,    9,  28,  24,   64, 192, 154 }, // Dark Mint
            new float[] {  46,  52,  18,   28,  32,  10,  176, 198,  72 }, // Dark Lime
            new float[] {  58,  46,  16,   36,  28,   8,  218, 186,  58 }, // Dark Amber
            new float[] {  62,  32,  16,   38,  18,   8,  232, 128,  52 }, // Dark Orange
            new float[] {  62,  22,  20,   38,  12,  10,  226,  82,  72 }, // Dark Red
        };

        private static DateTime _lastRegCheck = DateTime.MinValue;
        private static bool _cachedSystemDark = false;
        private static float _accentR = 0.08f, _accentG = 0.53f, _accentB = 0.96f;

        private static void RefreshWindowsThemeCache()
        {
            if ((DateTime.UtcNow - _lastRegCheck).TotalSeconds < 5.0) return;
            _lastRegCheck = DateTime.UtcNow;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int) _cachedSystemDark = ((int)val == 0);
                    }
                }
                using (RegistryKey dwm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (dwm != null)
                    {
                        object acc = dwm.GetValue("AccentColor");
                        if (acc is int)
                        {
                            uint u = unchecked((uint)(int)acc);
                            // Windows AccentColor DWORD is ABGR
                            byte r = (byte)(u & 0xFF);
                            byte g = (byte)((u >> 8) & 0xFF);
                            byte b = (byte)((u >> 16) & 0xFF);
                            _accentR = r / 255f;
                            _accentG = g / 255f;
                            _accentB = b / 255f;
                        }
                    }
                }
            }
            catch { }
        }

        public static bool IsNightOrDark()
        {
            RefreshWindowsThemeCache();
            int hour = DateTime.Now.Hour;
            bool nightTime = (hour < 7 || hour >= 19);
            return _cachedSystemDark || nightTime;
        }

        private static ThemeColors FromByte9(float[] s, float shadow = 0.088f)
        {
            return new ThemeColors
            {
                TopR = s[0] / 255f, TopG = s[1] / 255f, TopB = s[2] / 255f,
                BotR = s[3] / 255f, BotG = s[4] / 255f, BotB = s[5] / 255f,
                FgR  = s[6] / 255f, FgG  = s[7] / 255f, FgB  = s[8] / 255f,
                ShadowStrength = shadow,
                IsRainbow = false
            };
        }

        private static ThemeColors SampleStops(float[][] stops, float phase01, float shadow)
        {
            float p = ((phase01 % 1f) + 1f) % 1f;
            float scaled = p * stops.Length;
            int i0 = (int)Math.Floor(scaled) % stops.Length;
            int i1 = (i0 + 1) % stops.Length;
            float f = scaled - (float)Math.Floor(scaled);
            // Smoothstep for creamy macOS transitions
            f = f * f * (3f - 2f * f);

            float[] a = stops[i0];
            float[] b = stops[i1];
            float[] m = new float[9];
            for (int k = 0; k < 9; k++)
                m[k] = a[k] + (b[k] - a[k]) * f;
            return FromByte9(m, shadow);
        }

        public static ThemeColors Evaluate(ColorTheme theme, float spectrumPhase, int randomSeed)
        {
            if (theme == ColorTheme.Random)
            {
                ColorTheme[] pool = new ColorTheme[]
                {
                    ColorTheme.Blue, ColorTheme.Green, ColorTheme.Lime, ColorTheme.ClassicBeige,
                    ColorTheme.Orange, ColorTheme.Red, ColorTheme.Pink, ColorTheme.Purple,
                    ColorTheme.Gray, ColorTheme.DarkGray, ColorTheme.RainbowLight, ColorTheme.RainbowDark
                };
                theme = pool[Math.Abs(randomSeed) % pool.Length];
            }

            switch (theme)
            {
                case ColorTheme.Spectrum:
                    return SampleStops(SpectrumLightStops, spectrumPhase, 0.088f);

                case ColorTheme.SpectrumDark:
                    return SampleStops(SpectrumDarkStops, spectrumPhase, 0.28f);

                case ColorTheme.DynamicAuto:
                    return IsNightOrDark()
                        ? SampleStops(SpectrumDarkStops, spectrumPhase, 0.28f)
                        : SampleStops(SpectrumLightStops, spectrumPhase, 0.088f);

                case ColorTheme.Accent:
                    RefreshWindowsThemeCache();
                    if (_cachedSystemDark)
                    {
                        return new ThemeColors
                        {
                            TopR = _accentR * 0.24f + 0.04f, TopG = _accentG * 0.24f + 0.04f, TopB = _accentB * 0.24f + 0.04f,
                            BotR = _accentR * 0.14f + 0.02f, BotG = _accentG * 0.14f + 0.02f, BotB = _accentB * 0.14f + 0.02f,
                            FgR = Math.Min(1f, _accentR * 0.90f + 0.15f),
                            FgG = Math.Min(1f, _accentG * 0.90f + 0.15f),
                            FgB = Math.Min(1f, _accentB * 0.90f + 0.15f),
                            ShadowStrength = 0.28f,
                            IsRainbow = false
                        };
                    }
                    else
                    {
                        return new ThemeColors
                        {
                            TopR = Math.Min(1f, _accentR * 0.82f + 0.22f),
                            TopG = Math.Min(1f, _accentG * 0.82f + 0.22f),
                            TopB = Math.Min(1f, _accentB * 0.82f + 0.22f),
                            BotR = _accentR * 0.92f + 0.04f,
                            BotG = _accentG * 0.92f + 0.04f,
                            BotB = _accentB * 0.92f + 0.04f,
                            FgR = _accentR * 0.74f,
                            FgG = _accentG * 0.74f,
                            FgB = _accentB * 0.74f,
                            ShadowStrength = 0.088f,
                            IsRainbow = false
                        };
                    }

                case ColorTheme.RainbowDynamic:
                    return Evaluate(IsNightOrDark() ? ColorTheme.RainbowDark : ColorTheme.RainbowLight, spectrumPhase, randomSeed);

                case ColorTheme.RainbowLight:
                    return new ThemeColors
                    {
                        TopR = 238f / 255f, TopG = 238f / 255f, TopB = 240f / 255f,
                        BotR = 216f / 255f, BotG = 216f / 255f, BotB = 220f / 255f,
                        FgR = 1f, FgG = 1f, FgB = 1f,
                        ShadowStrength = 0.11f,
                        IsRainbow = true
                    };

                case ColorTheme.RainbowDark:
                    return new ThemeColors
                    {
                        TopR = 26f / 255f, TopG = 26f / 255f, TopB = 29f / 255f,
                        BotR = 14f / 255f, BotG = 14f / 255f, BotB = 16f / 255f,
                        FgR = 1f, FgG = 1f, FgB = 1f,
                        ShadowStrength = 0.40f,
                        IsRainbow = true
                    };

                case ColorTheme.Blue:         return FromByte9(SpectrumLightStops[3]);
                case ColorTheme.Green:        return FromByte9(SpectrumLightStops[5]);
                case ColorTheme.Lime:         return FromByte9(SpectrumLightStops[6]);
                case ColorTheme.ClassicBeige: return FromByte9(SpectrumLightStops[7]);
                case ColorTheme.Orange:       return FromByte9(SpectrumLightStops[8]);
                case ColorTheme.Red:          return FromByte9(SpectrumLightStops[9]);
                case ColorTheme.Pink:         return FromByte9(SpectrumLightStops[0]);
                case ColorTheme.Purple:       return FromByte9(SpectrumLightStops[2]);

                case ColorTheme.Gray:
                    return FromByte9(new float[] { 193, 193, 193,  181, 181, 180,  143, 143, 142 }, 0.085f);

                case ColorTheme.DarkGray:
                    return FromByte9(new float[] { 44, 44, 47,  26, 26, 29,  104, 104, 110 }, 0.32f);

                default:
                    return SampleStops(SpectrumLightStops, spectrumPhase, 0.088f);
            }
        }
    }
}
