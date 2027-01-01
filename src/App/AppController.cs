using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace MeiBaiNotes
{
    public class AppController
    {
        private readonly AppDatabase _db;
        private readonly Dictionary<string, StickyNoteWindow> _openWindows;
        private readonly DispatcherTimer _saveTimer;
        private ManagerWindow _managerWindow;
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

            if (_db.Notes.Count == 0)
            {
                NoteItem first = new NoteItem();
                first.Title = "便签";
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
            _trayIcon.Text = "米白便签（纯本地桌面记事贴）";
            _trayIcon.Visible = true;

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();

            WinForms.ToolStripMenuItem miNewText = new WinForms.ToolStripMenuItem("＋ 新建记事便签");
            miNewText.Click += delegate { CreateNewNote(false, null); };
            menu.Items.Add(miNewText);

            WinForms.ToolStripMenuItem miNewTodo = new WinForms.ToolStripMenuItem("☑ 新建待办清单");
            miNewTodo.Click += delegate { CreateNewNote(true, null); };
            menu.Items.Add(miNewTodo);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            WinForms.ToolStripMenuItem miShowAll = new WinForms.ToolStripMenuItem("显示桌面便签");
            miShowAll.Click += delegate { BringOpenNotesToFrontOrOpenManager(); };
            menu.Items.Add(miShowAll);

            WinForms.ToolStripMenuItem miManager = new WinForms.ToolStripMenuItem("打开全部便签列表");
            miManager.Click += delegate { ShowManagerWindow(); };
            menu.Items.Add(miManager);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            _trayAutoStartItem = new WinForms.ToolStripMenuItem("开机自动启动");
            _trayAutoStartItem.Checked = StorageService.IsAutoStartEnabled();
            _trayAutoStartItem.Click += delegate
            {
                bool next = !StorageService.IsAutoStartEnabled();
                StorageService.SetAutoStart(next);
                _trayAutoStartItem.Checked = next;
                RefreshManagerIfOpen();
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

        public int GetOpenWindowCount()
        {
            return _openWindows.Count;
        }

        public StickyNoteWindow CreateNewNote(bool todoMode, StickyNoteWindow sourceWindow)
        {
            NoteItem note = new NoteItem();
            note.Title = todoMode ? "待办清单" : "便签";
            note.IsTodoMode = todoMode;
            if (todoMode)
            {
                note.Todos.Add(new TodoEntry(false, ""));
            }

            if (sourceWindow != null)
            {
                note.ThemeKey = sourceWindow.Note.ThemeKey;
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
            OpenStickyWindow(note, true);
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
            if (_openWindows.Count == 0 && !managerVisible)
            {
                if (!_db.Settings.HasShownTrayHint && _trayIcon != null)
                {
                    _db.Settings.HasShownTrayHint = true;
                    RequestSave();
                    try
                    {
                        _trayIcon.ShowBalloonTip(
                            3000,
                            "米白便签已收起到后台",
                            "所有内容均已自动保存。点击右下角托盘图标或桌面快捷方式可随时再次打开。",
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
                if (w.WindowState == WindowState.Minimized)
                    w.WindowState = WindowState.Normal;
                w.Show();
                w.Activate();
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

            List<StickyNoteWindow> toClose = new List<StickyNoteWindow>(_openWindows.Values);
            _openWindows.Clear();
            for (int i = 0; i < toClose.Count; i++)
            {
                try { toClose[i].CloseWithoutHidingState(); } catch { }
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
