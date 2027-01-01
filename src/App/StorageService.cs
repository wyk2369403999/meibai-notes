using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace MeiBaiNotes
{
    public static class StorageService
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "MeiBaiNotes";

        public static string GetDataDirectory()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string portableFlag = Path.Combine(exeDir, "portable.flag");
            if (File.Exists(portableFlag))
            {
                string localDir = Path.Combine(exeDir, "便签数据");
                Directory.CreateDirectory(localDir);
                return localDir;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(appData, "MeiBaiNotes");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string GetDataFilePath()
        {
            return Path.Combine(GetDataDirectory(), "notes_data.json");
        }

        public static AppDatabase Load()
        {
            string path = GetDataFilePath();
            string bakPath = path + ".bak";

            AppDatabase db = TryReadFile(path);
            if (db == null && File.Exists(bakPath))
            {
                db = TryReadFile(bakPath);
            }

            if (db == null)
            {
                db = CreateWelcomeDatabase();
                Save(db);
            }

            if (db.Settings == null)
                db.Settings = new AppSettings();
            if (db.Notes == null)
                db.Notes = new List<NoteItem>();

            NormalizeDatabase(db);
            return db;
        }

        private static void NormalizeDatabase(AppDatabase db)
        {
            AppSettings s = db.Settings;
            if (!s.HotkeysInitialized)
            {
                s.HotkeyToggleVisible = "Alt+S";
                s.HotkeyToggleTopmost = "Alt+T";
                s.HotkeyNewNote = "Alt+N";
                s.HotkeyToggleLock = "Alt+L";
                s.HotkeysInitialized = true;
            }

            if (s.HotkeyToggleVisible == null) s.HotkeyToggleVisible = "";
            if (s.HotkeyToggleTopmost == null) s.HotkeyToggleTopmost = "";
            if (s.HotkeyNewNote == null) s.HotkeyNewNote = "";
            if (s.HotkeyToggleLock == null) s.HotkeyToggleLock = "";

            if (string.IsNullOrEmpty(s.DefaultThemeKey))
                s.DefaultThemeKey = "cream";
            if (s.DefaultCustomInnerHex == null)
                s.DefaultCustomInnerHex = "";
            if (s.DefaultCustomOuterHex == null)
                s.DefaultCustomOuterHex = "";
            if (s.DefaultFontSize < 11 || s.DefaultFontSize > 28)
                s.DefaultFontSize = 15.0;

            for (int i = 0; i < db.Notes.Count; i++)
            {
                NoteItem n = db.Notes[i];
                if (string.IsNullOrEmpty(n.Id))
                    n.Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrEmpty(n.ThemeKey))
                    n.ThemeKey = "cream";
                if (n.CustomInnerHex == null)
                    n.CustomInnerHex = "";
                if (n.CustomOuterHex == null)
                    n.CustomOuterHex = "";
                if (n.Todos == null)
                    n.Todos = new List<TodoEntry>();
                if (n.FontSize < 11 || n.FontSize > 28)
                    n.FontSize = 15.0;
            }
        }

        private static AppDatabase TryReadFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                    return null;

                byte[] bytes = File.ReadAllBytes(filePath);
                if (bytes.Length == 0)
                    return null;

                // Strip UTF-8 BOM if present
                int offset = 0;
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                    offset = 3;

                using (MemoryStream ms = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppDatabase));
                    return ser.ReadObject(ms) as AppDatabase;
                }
            }
            catch
            {
                return null;
            }
        }

        private static readonly object SaveLock = new object();

        public static void Save(AppDatabase db)
        {
            if (db == null)
                return;

            lock (SaveLock)
            {
                try
                {
                    string path = GetDataFilePath();
                    string tmpPath = path + ".tmp";
                    string bakPath = path + ".bak";

                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppDatabase));
                    using (MemoryStream ms = new MemoryStream())
                    {
                        ser.WriteObject(ms, db);
                        byte[] data = ms.ToArray();
                        File.WriteAllBytes(tmpPath, data);
                    }

                    if (File.Exists(path))
                    {
                        try
                        {
                            File.Copy(path, bakPath, true);
                        }
                        catch { }
                        File.Delete(path);
                    }

                    File.Move(tmpPath, path);
                }
                catch
                {
                    // Silent fail-safe; next debounce or exit retry will persist
                }
            }
        }

        private static AppDatabase CreateWelcomeDatabase()
        {
            AppDatabase db = new AppDatabase();
            NoteItem welcome = new NoteItem();
            welcome.Title = "随手记事";
            welcome.ThemeKey = "cream";
            welcome.Width = 365;
            welcome.Height = 335;
            welcome.TextContent =
                "欢迎使用米白便签 v1.1！\r\n\r\n" +
                "• 直接打字记事，按住顶部空白栏可随意拖动\r\n" +
                "• 点击左上角标题小框可修改便签名称\r\n" +
                "• 快捷键 Alt+S：全局一键打开 / 隐藏便签\r\n" +
                "• 快捷键 Alt+T：全局一键置顶 / 解除置顶\r\n" +
                "• 点击「设置」或「⋯」可自定义快捷键与 RGB 内外框配色\r\n\r\n" +
                "（可直接清空这段文字开始使用）";
            db.Notes.Add(welcome);
            return db;
        }

        public static void SyncTextToTodos(NoteItem note)
        {
            if (note.Todos == null)
                note.Todos = new List<TodoEntry>();
            else
                note.Todos.Clear();

            string raw = (note.TextContent ?? "").Replace("\r\n", "\n");
            string[] lines = raw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                    continue;

                bool done = false;
                if (line.StartsWith("[x] ", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("[✓] ") ||
                    line.StartsWith("[√] "))
                {
                    done = true;
                    line = line.Substring(4).TrimStart();
                }
                else if (line.StartsWith("[ ] "))
                {
                    done = false;
                    line = line.Substring(4).TrimStart();
                }
                else if (line.StartsWith("• ") || line.StartsWith("- "))
                {
                    line = line.Substring(2).TrimStart();
                }

                note.Todos.Add(new TodoEntry(done, line));
            }

            if (note.Todos.Count == 0)
            {
                note.Todos.Add(new TodoEntry(false, ""));
            }
        }

        public static void SyncTodosToText(NoteItem note)
        {
            if (note.Todos == null || note.Todos.Count == 0)
            {
                note.TextContent = "";
                return;
            }

            bool anyChecked = false;
            for (int i = 0; i < note.Todos.Count; i++)
            {
                if (note.Todos[i].Done)
                {
                    anyChecked = true;
                    break;
                }
            }

            List<string> lines = new List<string>();
            for (int i = 0; i < note.Todos.Count; i++)
            {
                string t = (note.Todos[i].Text ?? "").Trim();
                if (t.Length == 0)
                    continue;

                if (anyChecked)
                    lines.Add((note.Todos[i].Done ? "[✓] " : "[ ] ") + t);
                else
                    lines.Add(t);
            }

            note.TextContent = string.Join("\r\n", lines.ToArray());
        }

        public static string ExportAllToTxt(AppDatabase db, string targetPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("========================================");
            sb.AppendLine("          米白便签 · 本地导出备份");
            sb.AppendLine("  导出时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("========================================");
            sb.AppendLine();

            for (int i = 0; i < db.Notes.Count; i++)
            {
                NoteItem n = db.Notes[i];
                sb.AppendLine(string.Format("【{0}. {1}】 ({2} | 更新于 {3})",
                    i + 1,
                    string.IsNullOrWhiteSpace(n.Title) ? "便签" : n.Title,
                    n.IsTodoMode ? "待办清单" : "记事贴",
                    n.UpdatedAt));
                sb.AppendLine("----------------------------------------");

                if (n.IsTodoMode && n.Todos != null && n.Todos.Count > 0)
                {
                    for (int j = 0; j < n.Todos.Count; j++)
                    {
                        string t = (n.Todos[j].Text ?? "").Trim();
                        if (t.Length > 0)
                            sb.AppendLine((n.Todos[j].Done ? "[✓] " : "[ ] ") + t);
                    }
                }
                else
                {
                    sb.AppendLine(string.IsNullOrWhiteSpace(n.TextContent) ? "（空）" : n.TextContent.TrimEnd());
                }

                sb.AppendLine();
                sb.AppendLine();
            }

            File.WriteAllText(targetPath, sb.ToString(), new UTF8Encoding(true));
            return targetPath;
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null)
                        return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunRegistryPath))
                {
                    if (key == null)
                        return;

                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(RunValueName, "\"" + exePath + "\" --autostart");
                    }
                    else
                    {
                        if (key.GetValue(RunValueName) != null)
                            key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch
            {
            }
        }
    }
}
