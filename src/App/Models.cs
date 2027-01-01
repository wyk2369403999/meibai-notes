using System;
using System.Collections.Generic;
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

        public NoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "便签";
            TextContent = "";
            Todos = new List<TodoEntry>();
            IsTodoMode = false;
            Left = double.NaN;
            Top = double.NaN;
            Width = 310;
            Height = 320;
            IsOpenOnDesktop = true;
            IsTopmost = false;
            IsLocked = false;
            OpacityLevel = 1.0;
            FontSize = 15.0;
            ThemeKey = "cream";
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

        public AppSettings()
        {
            HideFromTaskbar = false;
            HasShownTrayHint = false;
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
        public Color BodyBg;
        public Color HeaderBg;
        public Color BorderTone;
        public Color HoverBg;
        public Color PrimaryInk;
        public Color MutedInk;
        public Color AccentTone;

        public Brush BodyBrush { get { return new SolidColorBrush(BodyBg); } }
        public Brush HeaderBrush { get { return new SolidColorBrush(HeaderBg); } }
        public Brush BorderBrush { get { return new SolidColorBrush(BorderTone); } }
        public Brush HoverBrush { get { return new SolidColorBrush(HoverBg); } }
        public Brush PrimaryInkBrush { get { return new SolidColorBrush(PrimaryInk); } }
        public Brush MutedInkBrush { get { return new SolidColorBrush(MutedInk); } }
        public Brush AccentBrush { get { return new SolidColorBrush(AccentTone); } }
    }

    public static class ThemeManager
    {
        private static readonly List<PaperPalette> Palettes = new List<PaperPalette>
        {
            new PaperPalette
            {
                Key = "cream",
                DisplayName = "经典米白（默认）",
                BodyBg = Color.FromRgb(250, 246, 238),      // #FAF6EE 柔和米白
                HeaderBg = Color.FromRgb(241, 235, 223),    // #F1EBDF
                BorderTone = Color.FromRgb(219, 210, 193),  // #DBD2C1
                HoverBg = Color.FromRgb(230, 222, 206),     // #E6DECE
                PrimaryInk = Color.FromRgb(45, 41, 36),     // #2D2924
                MutedInk = Color.FromRgb(140, 130, 116),    // #8C8274
                AccentTone = Color.FromRgb(102, 132, 96)    // #668460
            },
            new PaperPalette
            {
                Key = "apricot",
                DisplayName = "暖杏米白",
                BodyBg = Color.FromRgb(252, 243, 228),      // #FCF3E4
                HeaderBg = Color.FromRgb(244, 231, 210),    // #F4E7D2
                BorderTone = Color.FromRgb(224, 207, 181),
                HoverBg = Color.FromRgb(234, 219, 195),
                PrimaryInk = Color.FromRgb(48, 40, 32),
                MutedInk = Color.FromRgb(145, 128, 108),
                AccentTone = Color.FromRgb(142, 112, 76)
            },
            new PaperPalette
            {
                Key = "parchment",
                DisplayName = "羊皮米色",
                BodyBg = Color.FromRgb(245, 239, 225),      // #F5EFE1
                HeaderBg = Color.FromRgb(235, 227, 209),
                BorderTone = Color.FromRgb(212, 201, 179),
                HoverBg = Color.FromRgb(224, 214, 194),
                PrimaryInk = Color.FromRgb(44, 39, 33),
                MutedInk = Color.FromRgb(133, 123, 107),
                AccentTone = Color.FromRgb(118, 101, 78)
            },
            new PaperPalette
            {
                Key = "tea",
                DisplayName = "淡茶米白",
                BodyBg = Color.FromRgb(243, 246, 237),      // #F3F6ED
                HeaderBg = Color.FromRgb(231, 236, 222),
                BorderTone = Color.FromRgb(206, 214, 195),
                HoverBg = Color.FromRgb(219, 226, 208),
                PrimaryInk = Color.FromRgb(40, 46, 38),
                MutedInk = Color.FromRgb(122, 132, 117),
                AccentTone = Color.FromRgb(92, 130, 88)
            },
            new PaperPalette
            {
                Key = "blush",
                DisplayName = "浅樱米白",
                BodyBg = Color.FromRgb(251, 242, 240),      // #FBF2F0
                HeaderBg = Color.FromRgb(243, 230, 227),
                BorderTone = Color.FromRgb(223, 205, 201),
                HoverBg = Color.FromRgb(234, 218, 214),
                PrimaryInk = Color.FromRgb(48, 39, 39),
                MutedInk = Color.FromRgb(143, 125, 123),
                AccentTone = Color.FromRgb(150, 106, 102)
            }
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
    }
}
