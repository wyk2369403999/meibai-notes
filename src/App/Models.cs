using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Windows.Media;

namespace MeiBaiNotes
{
    [DataContract]
    public class TodoEntry
    {
        [DataMember(Order = 1)]
        public bool Done { get; set; }

        [DataMember(Order = 2)]
        public string Text { get; set; }

        public TodoEntry()
        {
            Done = false;
            Text = "";
        }

        public TodoEntry(bool done, string text)
        {
            Done = done;
            Text = text ?? "";
        }
    }

    [DataContract]
    public class NoteItem
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        [DataMember(Order = 2)]
        public string Title { get; set; }

        [DataMember(Order = 3)]
        public string TextContent { get; set; }

        [DataMember(Order = 4)]
        public List<TodoEntry> Todos { get; set; }

        [DataMember(Order = 5)]
        public bool IsTodoMode { get; set; }

        [DataMember(Order = 6)]
        public double Left { get; set; }

        [DataMember(Order = 7)]
        public double Top { get; set; }

        [DataMember(Order = 8)]
        public double Width { get; set; }

        [DataMember(Order = 9)]
        public double Height { get; set; }

        [DataMember(Order = 10)]
        public bool IsOpenOnDesktop { get; set; }

        [DataMember(Order = 11)]
        public bool IsTopmost { get; set; }

        [DataMember(Order = 12)]
        public bool IsLocked { get; set; }

        [DataMember(Order = 13)]
        public double OpacityLevel { get; set; }

        [DataMember(Order = 14)]
        public double FontSize { get; set; }

        [DataMember(Order = 15)]
        public string ThemeKey { get; set; }

        [DataMember(Order = 16)]
        public string CreatedAt { get; set; }

        [DataMember(Order = 17)]
        public string UpdatedAt { get; set; }

        // v1.1: Custom RGB colors for Inner Content Box & Outer Frame
        [DataMember(Order = 18)]
        public string CustomInnerHex { get; set; }

        [DataMember(Order = 19)]
        public string CustomOuterHex { get; set; }

        public NoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "便签";
            TextContent = "";
            Todos = new List<TodoEntry>();
            IsTodoMode = false;
            Left = double.NaN;
            Top = double.NaN;
            Width = 340;
            Height = 330;
            IsOpenOnDesktop = true;
            IsTopmost = false;
            IsLocked = false;
            OpacityLevel = 1.0;
            FontSize = 15.0;
            ThemeKey = "cream";
            CustomInnerHex = "";
            CustomOuterHex = "";
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            CreatedAt = now;
            UpdatedAt = now;
        }

        public void Touch()
        {
            UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        }

        public bool IsCompletelyEmpty()
        {
            if (!string.IsNullOrWhiteSpace(TextContent))
                return false;
            if (Todos != null)
            {
                for (int i = 0; i < Todos.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(Todos[i].Text))
                        return false;
                }
            }
            return true;
        }

        public string GetPreviewText()
        {
            if (IsTodoMode && Todos != null && Todos.Count > 0)
            {
                List<string> parts = new List<string>();
                for (int i = 0; i < Todos.Count && parts.Count < 3; i++)
                {
                    string t = (Todos[i].Text ?? "").Trim();
                    if (t.Length > 0)
                    {
                        parts.Add((Todos[i].Done ? "[✓] " : "[ ] ") + t);
                    }
                }
                if (parts.Count > 0)
                    return string.Join("   ", parts.ToArray());
            }

            string raw = (TextContent ?? "").Trim();
            if (raw.Length == 0)
                return "（空白便签）";
            raw = raw.Replace("\r\n", "  ").Replace("\n", "  ");
            if (raw.Length > 80)
                return raw.Substring(0, 80) + "...";
            return raw;
        }
    }

    [DataContract]
    public class AppSettings
    {
        [DataMember(Order = 1)]
        public bool HideFromTaskbar { get; set; }

        [DataMember(Order = 2)]
        public bool HasShownTrayHint { get; set; }

        // v1.1: Global Hotkeys
        [DataMember(Order = 3)]
        public bool HotkeysInitialized { get; set; }

        [DataMember(Order = 4)]
        public string HotkeyToggleVisible { get; set; }

        [DataMember(Order = 5)]
        public string HotkeyToggleTopmost { get; set; }

        [DataMember(Order = 6)]
        public string HotkeyNewNote { get; set; }

        [DataMember(Order = 7)]
        public string HotkeyToggleLock { get; set; }

        // v1.1: Default Theme & Custom RGB colors for new notes
        [DataMember(Order = 8)]
        public string DefaultThemeKey { get; set; }

        [DataMember(Order = 9)]
        public string DefaultCustomInnerHex { get; set; }

        [DataMember(Order = 10)]
        public string DefaultCustomOuterHex { get; set; }

        [DataMember(Order = 11)]
        public double DefaultFontSize { get; set; }

        public AppSettings()
        {
            HideFromTaskbar = false;
            HasShownTrayHint = false;
            HotkeysInitialized = true;
            HotkeyToggleVisible = "Alt+S";
            HotkeyToggleTopmost = "Alt+T";
            HotkeyNewNote = "Alt+N";
            HotkeyToggleLock = "Alt+L";
            DefaultThemeKey = "cream";
            DefaultCustomInnerHex = "";
            DefaultCustomOuterHex = "";
            DefaultFontSize = 15.0;
        }
    }

    [DataContract]
    public class AppDatabase
    {
        [DataMember(Order = 1)]
        public AppSettings Settings { get; set; }

        [DataMember(Order = 2)]
        public List<NoteItem> Notes { get; set; }

        public AppDatabase()
        {
            Settings = new AppSettings();
            Notes = new List<NoteItem>();
        }
    }

    public class PaperPalette
    {
        public string Key;
        public string DisplayName;
        public Color BodyBg;        // 内框颜色 (Inner content background)
        public Color HeaderBg;      // 外框颜色 (Outer frame & header/footer background)
        public Color BorderTone;    // Outer frame border edge
        public Color InnerBorderTone; // Subtle divider around inner box
        public Color HoverBg;       // Header button hover
        public Color HeaderInk;     // Readable text/icon color on Outer Frame
        public Color HeaderMutedInk;// Muted text/icon color on Outer Frame
        public Color PrimaryInk;    // Readable text color inside Inner Box
        public Color MutedInk;      // Muted text color inside Inner Box
        public Color AccentTone;

        public Brush BodyBrush { get { return new SolidColorBrush(BodyBg); } }
        public Brush HeaderBrush { get { return new SolidColorBrush(HeaderBg); } }
        public Brush BorderBrush { get { return new SolidColorBrush(BorderTone); } }
        public Brush InnerBorderBrush { get { return new SolidColorBrush(InnerBorderTone); } }
        public Brush HoverBrush { get { return new SolidColorBrush(HoverBg); } }
        public Brush HeaderInkBrush { get { return new SolidColorBrush(HeaderInk); } }
        public Brush HeaderMutedBrush { get { return new SolidColorBrush(HeaderMutedInk); } }
        public Brush PrimaryInkBrush { get { return new SolidColorBrush(PrimaryInk); } }
        public Brush MutedInkBrush { get { return new SolidColorBrush(MutedInk); } }
        public Brush AccentBrush { get { return new SolidColorBrush(AccentTone); } }
    }

    public static class ThemeManager
    {
        private static readonly List<PaperPalette> Palettes = new List<PaperPalette>
        {
            BuildPreset("cream", "经典米白（默认）",
                Color.FromRgb(250, 246, 238), // 内框 #FAF6EE
                Color.FromRgb(237, 229, 214), // 外框 #EDE5D6
                Color.FromRgb(102, 132, 96)),
            BuildPreset("apricot", "暖杏米白",
                Color.FromRgb(253, 245, 231), // 内框 #FDF5E7
                Color.FromRgb(241, 225, 200), // 外框 #F1E1C8
                Color.FromRgb(142, 112, 76)),
            BuildPreset("parchment", "羊皮米色",
                Color.FromRgb(246, 240, 227), // 内框 #F6F0E3
                Color.FromRgb(230, 220, 198), // 外框 #E6DCC6
                Color.FromRgb(118, 101, 78)),
            BuildPreset("tea", "淡茶米白",
                Color.FromRgb(244, 247, 239), // 内框 #F4F7EF
                Color.FromRgb(225, 233, 214), // 外框 #E1E9D6
                Color.FromRgb(92, 130, 88)),
            BuildPreset("blush", "浅樱米白",
                Color.FromRgb(252, 243, 241), // 内框 #FCF3F1
                Color.FromRgb(240, 223, 219), // 外框 #F0DFDB
                Color.FromRgb(150, 106, 102))
        };

        public static List<PaperPalette> All
        {
            get { return Palettes; }
        }

        public static PaperPalette Get(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                for (int i = 0; i < Palettes.Count; i++)
                {
                    if (string.Equals(Palettes[i].Key, key, StringComparison.OrdinalIgnoreCase))
                        return Palettes[i];
                }
            }
            return Palettes[0];
        }

        public static PaperPalette ResolveForNote(NoteItem note)
        {
            if (note != null &&
                string.Equals(note.ThemeKey, "custom", StringComparison.OrdinalIgnoreCase))
            {
                Color inner = ParseHexOrDefault(note.CustomInnerHex, Color.FromRgb(250, 246, 238));
                Color outer = ParseHexOrDefault(note.CustomOuterHex, Color.FromRgb(237, 229, 214));
                return BuildCustomPalette(inner, outer);
            }

            PaperPalette basePreset = Get(note != null ? note.ThemeKey : "cream");

            // Also support overriding inner or outer individually if custom hex was set
            if (note != null && (!string.IsNullOrEmpty(note.CustomInnerHex) || !string.IsNullOrEmpty(note.CustomOuterHex)))
            {
                Color inner = ParseHexOrDefault(note.CustomInnerHex, basePreset.BodyBg);
                Color outer = ParseHexOrDefault(note.CustomOuterHex, basePreset.HeaderBg);
                return BuildCustomPalette(inner, outer);
            }

            return basePreset;
        }

        public static PaperPalette BuildPreset(string key, string name, Color innerColor, Color outerColor, Color accent)
        {
            PaperPalette p = BuildCustomPalette(innerColor, outerColor);
            p.Key = key;
            p.DisplayName = name;
            p.AccentTone = accent;
            return p;
        }

        public static PaperPalette BuildCustomPalette(Color innerColor, Color outerColor)
        {
            bool innerDark = GetLuminance(innerColor) < 135;
            bool outerDark = GetLuminance(outerColor) < 135;

            Color outerBorder = outerDark
                ? ShiftBrightness(outerColor, 26)
                : ShiftBrightness(outerColor, -24);

            Color innerBorder = Blend(outerColor, innerColor, 0.45);
            innerBorder = outerDark ? ShiftBrightness(innerBorder, 18) : ShiftBrightness(innerBorder, -14);

            Color hover = outerDark
                ? ShiftBrightness(outerColor, 24)
                : ShiftBrightness(outerColor, -14);

            Color primaryInk = innerDark
                ? Color.FromRgb(245, 242, 235)
                : Color.FromRgb(45, 41, 36);

            Color mutedInk = innerDark
                ? Color.FromRgb(175, 168, 158)
                : Color.FromRgb(140, 130, 116);

            Color headerInk = outerDark
                ? Color.FromRgb(245, 242, 235)
                : Color.FromRgb(52, 46, 39);

            Color headerMuted = outerDark
                ? Color.FromRgb(185, 178, 168)
                : Color.FromRgb(120, 110, 96);

            Color accent = innerDark
                ? Color.FromRgb(124, 168, 118)
                : Color.FromRgb(102, 132, 96);

            return new PaperPalette
            {
                Key = "custom",
                DisplayName = "自定义 RGB 配色",
                BodyBg = innerColor,
                HeaderBg = outerColor,
                BorderTone = outerBorder,
                InnerBorderTone = innerBorder,
                HoverBg = hover,
                HeaderInk = headerInk,
                HeaderMutedInk = headerMuted,
                PrimaryInk = primaryInk,
                MutedInk = mutedInk,
                AccentTone = accent
            };
        }

        public static double GetLuminance(Color c)
        {
            return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        }

        public static Color ShiftBrightness(Color c, int delta)
        {
            int r = Math.Max(0, Math.Min(255, c.R + delta));
            int g = Math.Max(0, Math.Min(255, c.G + delta));
            int b = Math.Max(0, Math.Min(255, c.B + delta));
            return Color.FromRgb((byte)r, (byte)g, (byte)b);
        }

        public static Color Blend(Color a, Color b, double ratioB)
        {
            double ratioA = 1.0 - ratioB;
            byte r = (byte)Math.Max(0, Math.Min(255, (int)(a.R * ratioA + b.R * ratioB)));
            byte g = (byte)Math.Max(0, Math.Min(255, (int)(a.G * ratioA + b.G * ratioB)));
            byte bl = (byte)Math.Max(0, Math.Min(255, (int)(a.B * ratioA + b.B * ratioB)));
            return Color.FromRgb(r, g, bl);
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static bool TryParseHex(string hex, out Color color)
        {
            color = Color.FromRgb(250, 246, 238);
            if (string.IsNullOrWhiteSpace(hex))
                return false;

            string s = hex.Trim();
            if (s.StartsWith("#"))
                s = s.Substring(1);

            if (s.Length == 6)
            {
                byte r, g, b;
                if (byte.TryParse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
                    byte.TryParse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
                    byte.TryParse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
                {
                    color = Color.FromRgb(r, g, b);
                    return true;
                }
            }
            return false;
        }

        public static Color ParseHexOrDefault(string hex, Color fallback)
        {
            Color parsed;
            if (TryParseHex(hex, out parsed))
                return parsed;
            return fallback;
        }
    }
}
