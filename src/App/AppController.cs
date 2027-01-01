using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace MeiBaiNotes
{
    public class AppController
    {
        private readonly AppDatabase _db;
        private readonly Dictionary<string, StickyNoteWindow> _openWindows;
        private readonly List<string> _hotkeyHiddenNoteIds;
        private readonly DispatcherTimer _saveTimer;
        private GlobalHotkeyManager _hotkeyManager;
        private ManagerWindow _managerWindow;
        private SettingsWindow _settingsWindow;
        private WinForms.NotifyIcon _trayIcon;
        private WinForms.ToolStripMenuItem _trayAutoStartItem;

        public bool IsShuttingDown { get; private set; }

        public AppDatabase Database
        {
            get { return _db; }
        }

        public AppController()
        {
            _openWindows = new Dictionary<string, StickyNoteWindow>();
            _hotkeyHiddenNoteIds = new List<string>();
            _db = StorageService.Load();

            _saveTimer = new DispatcherTimer();
            _saveTimer.Interval = TimeSpan.FromMilliseconds(450);
            _saveTimer.Tick += delegate
            {
                _saveTimer.Stop();
                StorageService.Save(_db);
            };

            SystemEvents.SessionEnding += OnSessionEnding;
        }

        public void Initialize(bool isAutoStartLaunch)
        {
            SetupTrayIcon();

            _hotkeyManager = new GlobalHotkeyManager(OnGlobalHotkeyTriggered);
            _hotkeyManager.ApplyFromSettings(_db.Settings);

            if (_db.Notes.Count == 0)
            {
                NoteItem first = CreateConfiguredNoteItem(false);
                _db.Notes.Add(first);
                StorageService.Save(_db);
            }

            int openedCount = 0;
            for (int i = 0; i < _db.Notes.Count; i++)
            {
                NoteItem note = _db.Notes[i];
                if (note.IsOpenOnDesktop)
                {
                    OpenStickyWindow(note, false);
                    openedCount++;
                }
            }

            if (openedCount == 0 && !isAutoStartLaunch)
            {
                ShowManagerWindow();
            }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new WinForms.NotifyIcon();
            _trayIcon.Icon = UiHelpers.LoadTrayIcon();
            _trayIcon.Text = "米白便签 v1.1（纯本地桌面记事贴）";
            _trayIcon.Visible = true;

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();

            WinForms.ToolStripMenuItem miNewText = new WinForms.ToolStripMenuItem("＋ 新建记事便签");
            miNewText.Click += delegate { CreateNewNote(false, null); };
            menu.Items.Add(miNewText);

            WinForms.ToolStripMenuItem miNewTodo = new WinForms.ToolStripMenuItem("☑ 新建待办清单");
            miNewTodo.Click += delegate { CreateNewNote(true, null); };
            menu.Items.Add(miNewTodo);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            WinForms.ToolStripMenuItem miToggleVis = new WinForms.ToolStripMenuItem("显示 / 隐藏桌面便签");
            miToggleVis.Click += delegate { HandleHotkeyToggleVisible(); };
            menu.Items.Add(miToggleVis);

            WinForms.ToolStripMenuItem miManager = new WinForms.ToolStripMenuItem("打开全部便签列表");
            miManager.Click += delegate { ShowManagerWindow(); };
            menu.Items.Add(miManager);

            WinForms.ToolStripMenuItem miSettings = new WinForms.ToolStripMenuItem("⚙ 设置（自定义快捷键 / RGB配色）...");
            miSettings.Click += delegate { ShowSettingsWindow(); };
            menu.Items.Add(miSettings);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            _trayAutoStartItem = new WinForms.ToolStripMenuItem("开机自动启动");
            _trayAutoStartItem.Checked = StorageService.IsAutoStartEnabled();
            _trayAutoStartItem.Click += delegate
            {
                bool next = !StorageService.IsAutoStartEnabled();
                StorageService.SetAutoStart(next);
                _trayAutoStartItem.Checked = next;
                NotifySettingsChanged();
            };
            menu.Items.Add(_trayAutoStartItem);

            menu.Opening += delegate
            {
                _trayAutoStartItem.Checked = StorageService.IsAutoStartEnabled();
            };

            menu.Items.Add(new WinForms.ToolStripSeparator());

            WinForms.ToolStripMenuItem miExit = new WinForms.ToolStripMenuItem("退出米白便签");
            miExit.Click += delegate { ExitApplication(); };
            menu.Items.Add(miExit);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, WinForms.MouseEventArgs e)
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    BringOpenNotesToFrontOrOpenManager();
                }
            };
            _trayIcon.BalloonTipClicked += delegate
            {
                ShowManagerWindow();
            };
        }

        // ==========================================
        // Global Hotkey Management & Actions
        // ==========================================
        public void PauseGlobalHotkeys()
        {
            if (_hotkeyManager != null)
                _hotkeyManager.UnregisterAll();
        }

        public void ReapplyGlobalHotkeys()
        {
            if (_hotkeyManager != null)
                _hotkeyManager.ApplyFromSettings(_db.Settings);
        }

        public HotkeyBindStatus GetHotkeyStatus(HotkeyActionId action)
        {
            if (_hotkeyManager == null)
                return HotkeyBindStatus.Disabled;
            return _hotkeyManager.GetStatus(action);
        }

        private void OnGlobalHotkeyTriggered(HotkeyActionId action)
        {
            if (IsShuttingDown)
                return;

            switch (action)
            {
                case HotkeyActionId.ToggleVisible:
                    HandleHotkeyToggleVisible();
                    break;
                case HotkeyActionId.ToggleTopmost:
                    HandleHotkeyToggleTopmost();
                    break;
                case HotkeyActionId.NewNote:
                    StickyNoteWindow created = CreateNewNote(false, null);
                    BringWindowToFrontReliable(created, created.Note.IsTopmost);
                    created.FocusPrimaryInput();
                    break;
                case HotkeyActionId.ToggleLock:
                    HandleHotkeyToggleLock();
                    break;
            }
        }

        private void HandleHotkeyToggleVisible()
        {
            if (_openWindows.Count > 0)
            {
                // If all open windows were minimized, restore and show them instead of hiding
                bool allMinimized = true;
                foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
                {
                    if (kv.Value.WindowState != WindowState.Minimized)
                    {
                        allMinimized = false;
                        break;
                    }
                }

                if (allMinimized)
                {
                    foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
                    {
                        kv.Value.WindowState = WindowState.Normal;
                        BringWindowToFrontReliable(kv.Value, kv.Value.Note.IsTopmost);
                    }
                    return;
                }

                // Hide currently open sticky notes and remember their IDs for instant toggle-back
                _hotkeyHiddenNoteIds.Clear();
                List<StickyNoteWindow> toHide = new List<StickyNoteWindow>(_openWindows.Values);
                _openWindows.Clear();
                for (int i = 0; i < toHide.Count; i++)
                {
                    NoteItem n = toHide[i].Note;
                    _hotkeyHiddenNoteIds.Add(n.Id);
                    n.IsOpenOnDesktop = false;
                    toHide[i].CloseWithoutHidingState();
                }
                RequestSave();
                RefreshManagerIfOpen();
            }
            else
            {
                RestoreOrOpenNotesForHotkey();
            }
        }

        private List<StickyNoteWindow> RestoreOrOpenNotesForHotkey()
        {
            List<StickyNoteWindow> opened = new List<StickyNoteWindow>();

            if (_hotkeyHiddenNoteIds.Count > 0)
            {
                for (int i = 0; i < _db.Notes.Count; i++)
                {
                    NoteItem n = _db.Notes[i];
                    if (_hotkeyHiddenNoteIds.Contains(n.Id))
                    {
                        n.IsOpenOnDesktop = true;
                        StickyNoteWindow w = OpenStickyWindow(n, false);
                        BringWindowToFrontReliable(w, n.IsTopmost);
                        opened.Add(w);
                    }
                }
                _hotkeyHiddenNoteIds.Clear();
            }

            if (opened.Count == 0)
            {
                if (_db.Notes.Count == 0)
                {
                    StickyNoteWindow fresh = CreateNewNote(false, null);
                    BringWindowToFrontReliable(fresh, fresh.Note.IsTopmost);
                    opened.Add(fresh);
                }
                else
                {
                    // Open the most recently updated note
                    NoteItem latest = _db.Notes[_db.Notes.Count - 1];
                    for (int i = 0; i < _db.Notes.Count; i++)
                    {
                        if (string.CompareOrdinal(_db.Notes[i].UpdatedAt ?? "", latest.UpdatedAt ?? "") > 0)
                            latest = _db.Notes[i];
                    }
                    latest.IsOpenOnDesktop = true;
                    StickyNoteWindow w = OpenStickyWindow(latest, false);
                    BringWindowToFrontReliable(w, latest.IsTopmost);
                    opened.Add(w);
                }
            }

            if (opened.Count > 0)
            {
                opened[opened.Count - 1].FocusPrimaryInput();
            }

            RequestSave();
            RefreshManagerIfOpen();
            return opened;
        }

        private void HandleHotkeyToggleTopmost()
        {
            if (_openWindows.Count == 0)
            {
                List<StickyNoteWindow> restored = RestoreOrOpenNotesForHotkey();
                for (int i = 0; i < restored.Count; i++)
                {
                    restored[i].SetTopmostState(true, "📌 快捷键已置顶");
                }
                RefreshManagerIfOpen();
                return;
            }

            // If a specific sticky note window currently has keyboard focus, toggle that note
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                if (kv.Value.IsActive)
                {
                    kv.Value.ToggleTopmost();
                    return;
                }
            }

            // Otherwise (triggered while user is in another app), toggle Topmost across all open desktop sticky notes
            bool anyNotTopmost = false;
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                if (!kv.Value.Note.IsTopmost)
                {
                    anyNotTopmost = true;
                    break;
                }
            }

            bool targetTopmost = anyNotTopmost;
            string msg = targetTopmost ? "📌 快捷键已全局置顶" : "已解除全局置顶";
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                StickyNoteWindow w = kv.Value;
                if (w.WindowState == WindowState.Minimized)
                    w.WindowState = WindowState.Normal;
                w.SetTopmostState(targetTopmost, msg);
                if (targetTopmost)
                    BringWindowToFrontReliable(w, true);
            }
            RefreshManagerIfOpen();
        }

        private void HandleHotkeyToggleLock()
        {
            if (_openWindows.Count == 0)
                return;

            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                if (kv.Value.IsActive)
                {
                    kv.Value.ToggleLock();
                    return;
                }
            }

            bool anyUnlocked = false;
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                if (!kv.Value.Note.IsLocked)
                {
                    anyUnlocked = true;
                    break;
                }
            }

            bool targetLock = anyUnlocked;
            string msg = targetLock ? "🔒 快捷键已锁定便签" : "已解锁便签";
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                kv.Value.SetLockedState(targetLock, msg);
            }
        }

        private static void BringWindowToFrontReliable(Window w, bool keepTopmost)
        {
            if (w == null) return;
            if (w.WindowState == WindowState.Minimized)
                w.WindowState = WindowState.Normal;

            if (!keepTopmost)
            {
                w.Topmost = true;
                w.Show();
                w.Activate();
                w.Topmost = false;
            }
            else
            {
                w.Topmost = true;
                w.Show();
                w.Activate();
            }
        }

        // ==========================================
        // RGB Custom Color Picker & Settings Windows
        // ==========================================
        public void ShowSettingsWindow()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(this);
            }
            _settingsWindow.RefreshAllDisplays();
            if (_settingsWindow.WindowState == WindowState.Minimized)
                _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        public void OpenRgbColorPicker(NoteItem targetNote, Window ownerWindow)
        {
            PaperPalette startPal;
            if (targetNote != null)
            {
                startPal = ThemeManager.ResolveForNote(targetNote);
            }
            else
            {
                NoteItem dummy = new NoteItem
                {
                    ThemeKey = _db.Settings.DefaultThemeKey,
                    CustomInnerHex = _db.Settings.DefaultCustomInnerHex,
                    CustomOuterHex = _db.Settings.DefaultCustomOuterHex
                };
                startPal = ThemeManager.ResolveForNote(dummy);
            }

            RgbColorDialog dlg = new RgbColorDialog(ownerWindow, startPal.BodyBg, startPal.HeaderBg, targetNote != null);
            dlg.ShowDialog();

            if (dlg.ResultScope == ColorApplyScope.Cancelled)
                return;

            string innerHex = ThemeManager.ToHex(dlg.SelectedInnerColor);
            string outerHex = ThemeManager.ToHex(dlg.SelectedOuterColor);
            bool isPreset = !string.Equals(dlg.SelectedPresetKey, "custom", StringComparison.OrdinalIgnoreCase);

            if (dlg.ResultScope == ColorApplyScope.SingleNoteOnly && targetNote != null)
            {
                ApplyColorChoiceToNote(targetNote, isPreset, dlg.SelectedPresetKey, innerHex, outerHex);
                StickyNoteWindow win;
                if (_openWindows.TryGetValue(targetNote.Id, out win))
                {
                    win.ApplyThemeAndState();
                }
            }
            else if (dlg.ResultScope == ColorApplyScope.AllNotesAndDefault)
            {
                SaveDefaultColorSetting(isPreset, dlg.SelectedPresetKey, innerHex, outerHex);
                for (int i = 0; i < _db.Notes.Count; i++)
                {
                    ApplyColorChoiceToNote(_db.Notes[i], isPreset, dlg.SelectedPresetKey, innerHex, outerHex);
                }
                foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
                {
                    kv.Value.ApplyThemeAndState();
                }
            }
            else if (dlg.ResultScope == ColorApplyScope.DefaultOnly)
            {
                SaveDefaultColorSetting(isPreset, dlg.SelectedPresetKey, innerHex, outerHex);
            }

            SaveImmediately();
            RefreshManagerIfOpen();
            if (_settingsWindow != null && _settingsWindow.IsVisible)
                _settingsWindow.RefreshAllDisplays();
        }

        private static void ApplyColorChoiceToNote(NoteItem note, bool isPreset, string presetKey, string innerHex, string outerHex)
        {
            if (isPreset)
            {
                note.ThemeKey = presetKey;
                note.CustomInnerHex = "";
                note.CustomOuterHex = "";
            }
            else
            {
                note.ThemeKey = "custom";
                note.CustomInnerHex = innerHex;
                note.CustomOuterHex = outerHex;
            }
            note.Touch();
        }

        private void SaveDefaultColorSetting(bool isPreset, string presetKey, string innerHex, string outerHex)
        {
            if (isPreset)
            {
                _db.Settings.DefaultThemeKey = presetKey;
                _db.Settings.DefaultCustomInnerHex = "";
                _db.Settings.DefaultCustomOuterHex = "";
            }
            else
            {
                _db.Settings.DefaultThemeKey = "custom";
                _db.Settings.DefaultCustomInnerHex = innerHex;
                _db.Settings.DefaultCustomOuterHex = outerHex;
            }
        }

        // ==========================================
        // Note & Window Lifecycle
        // ==========================================
        private NoteItem CreateConfiguredNoteItem(bool todoMode)
        {
            NoteItem note = new NoteItem();
            note.Title = todoMode ? "待办清单" : "便签";
            note.IsTodoMode = todoMode;
            note.ThemeKey = _db.Settings.DefaultThemeKey ?? "cream";
            note.CustomInnerHex = _db.Settings.DefaultCustomInnerHex ?? "";
            note.CustomOuterHex = _db.Settings.DefaultCustomOuterHex ?? "";
            note.FontSize = (_db.Settings.DefaultFontSize >= 12 && _db.Settings.DefaultFontSize <= 26)
                ? _db.Settings.DefaultFontSize
                : 15.0;

            if (todoMode)
            {
                note.Todos.Add(new TodoEntry(false, ""));
            }
            return note;
        }

        public int GetOpenWindowCount()
        {
            return _openWindows.Count;
        }

        public StickyNoteWindow CreateNewNote(bool todoMode, StickyNoteWindow sourceWindow)
        {
            NoteItem note = CreateConfiguredNoteItem(todoMode);

            if (sourceWindow != null)
            {
                note.ThemeKey = sourceWindow.Note.ThemeKey;
                note.CustomInnerHex = sourceWindow.Note.CustomInnerHex;
                note.CustomOuterHex = sourceWindow.Note.CustomOuterHex;
                note.FontSize = sourceWindow.Note.FontSize;

                Rect wa = SystemParameters.WorkArea;
                double nextX = sourceWindow.Left + 28;
                double nextY = sourceWindow.Top + 28;
                if (nextX + note.Width > wa.Right - 10)
                    nextX = Math.Max(wa.Left + 20, sourceWindow.Left - 36);
                if (nextY + note.Height > wa.Bottom - 10)
                    nextY = wa.Top + 40;
                note.Left = nextX;
                note.Top = nextY;
            }

            _db.Notes.Add(note);
            RequestSave();
            StickyNoteWindow win = OpenStickyWindow(note, true);
            RefreshManagerIfOpen();
            return win;
        }

        private StickyNoteWindow OpenStickyWindow(NoteItem note, bool activateAndFocus)
        {
            StickyNoteWindow existing;
            if (_openWindows.TryGetValue(note.Id, out existing))
            {
                if (existing.WindowState == WindowState.Minimized)
                    existing.WindowState = WindowState.Normal;
                existing.Show();
                if (activateAndFocus)
                {
                    existing.Activate();
                    existing.FocusPrimaryInput();
                }
                return existing;
            }

            note.IsOpenOnDesktop = true;
            StickyNoteWindow win = new StickyNoteWindow(this, note);
            _openWindows[note.Id] = win;
            win.Closed += delegate
            {
                _openWindows.Remove(note.Id);
            };
            win.Show();
            if (activateAndFocus)
            {
                win.Activate();
                win.FocusPrimaryInput();
            }
            return win;
        }

        public void OpenOrFocusNote(NoteItem note)
        {
            if (note == null) return;
            note.IsOpenOnDesktop = true;
            RequestSave();
            StickyNoteWindow w = OpenStickyWindow(note, true);
            BringWindowToFrontReliable(w, note.IsTopmost);
        }

        public void HideNoteFromDesktop(NoteItem note)
        {
            if (note == null) return;
            note.IsOpenOnDesktop = false;
            StickyNoteWindow win;
            if (_openWindows.TryGetValue(note.Id, out win))
            {
                win.CloseWithoutHidingState();
                _openWindows.Remove(note.Id);
            }
            RequestSave();
            CheckIfAllWindowsHidden();
        }

        public void ShowAllNotesOnDesktop()
        {
            for (int i = 0; i < _db.Notes.Count; i++)
            {
                _db.Notes[i].IsOpenOnDesktop = true;
                OpenStickyWindow(_db.Notes[i], i == _db.Notes.Count - 1);
            }
            RequestSave();
            RefreshManagerIfOpen();
        }

        public void DeleteNote(NoteItem note)
        {
            if (note == null) return;

            _hotkeyHiddenNoteIds.Remove(note.Id);
            StickyNoteWindow win;
            if (_openWindows.TryGetValue(note.Id, out win))
            {
                win.CloseWithoutHidingState();
                _openWindows.Remove(note.Id);
            }

            _db.Notes.Remove(note);
            SaveImmediately();
            RefreshManagerIfOpen();
            CheckIfAllWindowsHidden();
        }

        public void OnStickyWindowHidden(NoteItem note)
        {
            if (note != null)
            {
                _openWindows.Remove(note.Id);
                if (!_hotkeyHiddenNoteIds.Contains(note.Id))
                {
                    _hotkeyHiddenNoteIds.Clear();
                    _hotkeyHiddenNoteIds.Add(note.Id);
                }
            }
            SaveImmediately();
            RefreshManagerIfOpen();
            CheckIfAllWindowsHidden();
        }

        public void OnManagerHidden()
        {
            CheckIfAllWindowsHidden();
        }

        private void CheckIfAllWindowsHidden()
        {
            if (IsShuttingDown) return;

            bool managerVisible = _managerWindow != null && _managerWindow.IsVisible;
            bool settingsVisible = _settingsWindow != null && _settingsWindow.IsVisible;
            if (_openWindows.Count == 0 && !managerVisible && !settingsVisible)
            {
                if (!_db.Settings.HasShownTrayHint && _trayIcon != null)
                {
                    _db.Settings.HasShownTrayHint = true;
                    RequestSave();
                    string toggleHk = string.IsNullOrWhiteSpace(_db.Settings.HotkeyToggleVisible)
                        ? "托盘图标"
                        : ("快捷键 " + _db.Settings.HotkeyToggleVisible + " 或托盘图标");
                    try
                    {
                        _trayIcon.ShowBalloonTip(
                            3000,
                            "米白便签已收起到后台",
                            "内容均已自动保存。按 " + toggleHk + " 可随时再次呼出便签。",
                            WinForms.ToolTipIcon.None);
                    }
                    catch { }
                }
            }
        }

        public void ShowManagerWindow()
        {
            if (_managerWindow == null)
            {
                _managerWindow = new ManagerWindow(this);
            }

            _managerWindow.RefreshList();
            if (_managerWindow.WindowState == WindowState.Minimized)
                _managerWindow.WindowState = WindowState.Normal;
            _managerWindow.Show();
            _managerWindow.Activate();
        }

        public void BringOpenNotesToFrontOrOpenManager()
        {
            if (_openWindows.Count == 0)
            {
                ShowManagerWindow();
                return;
            }

            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                StickyNoteWindow w = kv.Value;
                BringWindowToFrontReliable(w, w.Note.IsTopmost);
            }
        }

        public void ActivateFromExternalLaunch()
        {
            if (_openWindows.Count > 0)
            {
                BringOpenNotesToFrontOrOpenManager();
                ShowManagerWindow();
            }
            else
            {
                ShowManagerWindow();
            }
        }

        public void SetHideFromTaskbar(bool hide)
        {
            _db.Settings.HideFromTaskbar = hide;
            foreach (KeyValuePair<string, StickyNoteWindow> kv in _openWindows)
            {
                kv.Value.UpdateTaskbarVisibility();
            }
            RequestSave();
            NotifySettingsChanged();
        }

        public void NotifySettingsChanged()
        {
            RefreshManagerIfOpen();
            if (_settingsWindow != null && _settingsWindow.IsVisible)
                _settingsWindow.RefreshAllDisplays();
        }

        public void NotifyNoteUpdated(NoteItem note)
        {
            RequestSave();
            RefreshManagerIfOpen();
        }

        private void RefreshManagerIfOpen()
        {
            if (_managerWindow != null && _managerWindow.IsVisible)
            {
                _managerWindow.RefreshList();
            }
        }

        public void RequestSave()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        public void SaveImmediately()
        {
            _saveTimer.Stop();
            StorageService.Save(_db);
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            SaveImmediately();
        }

        public void ExitApplication()
        {
            if (IsShuttingDown) return;
            IsShuttingDown = true;

            SystemEvents.SessionEnding -= OnSessionEnding;
            SaveImmediately();

            if (_hotkeyManager != null)
            {
                try { _hotkeyManager.Dispose(); } catch { }
                _hotkeyManager = null;
            }

            List<StickyNoteWindow> toClose = new List<StickyNoteWindow>(_openWindows.Values);
            _openWindows.Clear();
            for (int i = 0; i < toClose.Count; i++)
            {
                try { toClose[i].CloseWithoutHidingState(); } catch { }
            }

            if (_settingsWindow != null)
            {
                try { _settingsWindow.Close(); } catch { }
            }

            if (_managerWindow != null)
            {
                try { _managerWindow.Close(); } catch { }
            }

            if (_trayIcon != null)
            {
                try
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                catch { }
                _trayIcon = null;
            }

            Application.Current.Shutdown();
        }
    }
}
