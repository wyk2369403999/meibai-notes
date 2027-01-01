using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace MeiBaiNotes
{
    public class ManagerWindow : Window
    {
        private readonly AppController _controller;
        private readonly PaperPalette _palette;

        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private StackPanel _cardsPanel;
        private TextBlock _countSummaryText;

        public ManagerWindow(AppController controller)
        {
            _controller = controller;
            _palette = ThemeManager.Get("cream");

            Resources.MergedDictionaries.Add(UiHelpers.GetSharedStyles());

            Title = "米白便签 · 全部便签";
            Icon = UiHelpers.LoadWindowIcon();
            Width = 560;
            Height = 520;
            MinWidth = 460;
            MinHeight = 380;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            Background = _palette.BodyBrush;
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            BuildLayout();
            RefreshList();
        }

        private void BuildLayout()
        {
            Border outer = new Border();
            outer.Background = _palette.BodyBrush;
            outer.BorderBrush = _palette.BorderBrush;
            outer.BorderThickness = new Thickness(1);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 1. Title Bar
            Border header = new Border();
            header.Background = _palette.HeaderBrush;
            header.BorderBrush = _palette.BorderBrush;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(16, 0, 10, 0);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleRow = new StackPanel();
            titleRow.Orientation = Orientation.Horizontal;
            titleRow.VerticalAlignment = VerticalAlignment.Center;

            TextBlock mainTitle = new TextBlock();
            mainTitle.Text = "米白便签";
            mainTitle.FontSize = 15.5;
            mainTitle.FontWeight = FontWeights.Bold;
            mainTitle.Foreground = _palette.PrimaryInkBrush;
            mainTitle.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(mainTitle);

            TextBlock subTitle = new TextBlock();
            subTitle.Text = "  ·  纯本地免登录  ·  自动保存";
            subTitle.FontSize = 12;
            subTitle.Foreground = _palette.MutedInkBrush;
            subTitle.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(subTitle);

            Grid.SetColumn(titleRow, 0);
            headerGrid.Children.Add(titleRow);

            StackPanel winBtns = new StackPanel();
            winBtns.Orientation = Orientation.Horizontal;
            winBtns.VerticalAlignment = VerticalAlignment.Center;

            Border minBtn = UiHelpers.CreateFlatIconButton("—", "最小化", _palette, false, 12, new Thickness(9, 5, 9, 5), delegate
            {
                WindowState = WindowState.Minimized;
            });
            Border closeBtn = UiHelpers.CreateFlatIconButton("✕", "关闭列表窗口（桌面上的便签会继续保留）", _palette, false, 13, new Thickness(9, 5, 9, 5), delegate
            {
                Hide();
                _controller.OnManagerHidden();
            });
            winBtns.Children.Add(minBtn);
            winBtns.Children.Add(closeBtn);

            Grid.SetColumn(winBtns, 1);
            headerGrid.Children.Add(winBtns);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // 2. Toolbar & Search
            StackPanel actionSection = new StackPanel();
            actionSection.Margin = new Thickness(16, 12, 16, 8);

            Grid btnBar = new Grid();
            btnBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border newNoteBtn = UiHelpers.CreateActionButton("＋ 新建记事贴", _palette, true, delegate
            {
                _controller.CreateNewNote(false, null);
            });
            newNoteBtn.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(newNoteBtn, 0);
            btnBar.Children.Add(newNoteBtn);

            Border newTodoBtn = UiHelpers.CreateActionButton("☑ 新建待办", _palette, false, delegate
            {
                _controller.CreateNewNote(true, null);
            });
            newTodoBtn.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(newTodoBtn, 1);
            btnBar.Children.Add(newTodoBtn);

            Border showAllBtn = UiHelpers.CreateActionButton("全部显示", _palette, false, delegate
            {
                _controller.ShowAllNotesOnDesktop();
            });
            showAllBtn.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(showAllBtn, 2);
            btnBar.Children.Add(showAllBtn);

            Border settingsBtn = UiHelpers.CreateActionButton("⚙ 设置", _palette, false, delegate
            {
                _controller.ShowSettingsWindow();
            });
            Grid.SetColumn(settingsBtn, 3);
            btnBar.Children.Add(settingsBtn);

            _countSummaryText = new TextBlock();
            _countSummaryText.FontSize = 12;
            _countSummaryText.Foreground = _palette.MutedInkBrush;
            _countSummaryText.HorizontalAlignment = HorizontalAlignment.Right;
            _countSummaryText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_countSummaryText, 4);
            btnBar.Children.Add(_countSummaryText);

            actionSection.Children.Add(btnBar);

            // Search Box
            Border searchBorder = new Border();
            searchBorder.Margin = new Thickness(0, 10, 0, 2);
            searchBorder.Background = new SolidColorBrush(Color.FromRgb(253, 251, 246));
            searchBorder.BorderBrush = _palette.BorderBrush;
            searchBorder.BorderThickness = new Thickness(1);
            searchBorder.CornerRadius = new CornerRadius(6);
            searchBorder.Padding = new Thickness(10, 5, 10, 5);

            Grid searchGrid = new Grid();
            _searchPlaceholder = new TextBlock();
            _searchPlaceholder.Text = "搜索便签标题或内容...";
            _searchPlaceholder.FontSize = 13;
            _searchPlaceholder.Foreground = _palette.MutedInkBrush;
            _searchPlaceholder.IsHitTestVisible = false;
            _searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;

            _searchBox = new TextBox();
            _searchBox.FontSize = 13;
            _searchBox.Foreground = _palette.PrimaryInkBrush;
            _searchBox.CaretBrush = _palette.PrimaryInkBrush;
            _searchBox.Background = Brushes.Transparent;
            _searchBox.BorderThickness = new Thickness(0);
            _searchBox.VerticalAlignment = VerticalAlignment.Center;
            _searchBox.TextChanged += delegate
            {
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                RefreshList();
            };

            searchGrid.Children.Add(_searchPlaceholder);
            searchGrid.Children.Add(_searchBox);
            searchBorder.Child = searchGrid;
            actionSection.Children.Add(searchBorder);

            Grid.SetRow(actionSection, 1);
            root.Children.Add(actionSection);

            // 3. Scrollable Cards List
            ScrollViewer listScroll = new ScrollViewer();
            listScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            listScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            listScroll.Padding = new Thickness(16, 4, 14, 10);

            _cardsPanel = new StackPanel();
            listScroll.Content = _cardsPanel;
            Grid.SetRow(listScroll, 2);
            root.Children.Add(listScroll);

            // 4. Settings & Footer Bar
            Border footer = new Border();
            footer.Background = _palette.HeaderBrush;
            footer.BorderBrush = _palette.BorderBrush;
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            footer.Padding = new Thickness(16, 10, 16, 10);

            StackPanel footerStack = new StackPanel();

            // Row A: Toggles
            WrapPanel togglesRow = new WrapPanel();
            togglesRow.Margin = new Thickness(0, 0, 0, 8);

            togglesRow.Children.Add(BuildSettingToggle(
                "开机自动恢复桌面便签",
                StorageService.IsAutoStartEnabled(),
                delegate(bool enabled) { StorageService.SetAutoStart(enabled); }));

            UIElement taskbarToggle = BuildSettingToggle(
                "隐藏桌面便签的任务栏图标（仅驻留托盘）",
                _controller.Database.Settings.HideFromTaskbar,
                delegate(bool hide)
                {
                    _controller.SetHideFromTaskbar(hide);
                });
            togglesRow.Children.Add(taskbarToggle);
            footerStack.Children.Add(togglesRow);

            // Row B: Utility Links & Exit
            Grid utilRow = new Grid();
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            utilRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border exportBtn = UiHelpers.CreateFlatIconButton(
                "导出TXT备份",
                "将所有便签导出为一个纯文本 TXT 文件备份",
                _palette,
                false,
                12,
                new Thickness(8, 4, 8, 4),
                ExportBackupToTxt);
            Grid.SetColumn(exportBtn, 0);
            utilRow.Children.Add(exportBtn);

            Border openDirBtn = UiHelpers.CreateFlatIconButton(
                "打开本地数据目录",
                "查看便签在本机的存储文件位置",
                _palette,
                false,
                12,
                new Thickness(8, 4, 8, 4),
                delegate
                {
                    try { Process.Start("explorer.exe", StorageService.GetDataDirectory()); } catch { }
                });
            openDirBtn.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(openDirBtn, 1);
            utilRow.Children.Add(openDirBtn);

            Border quitBtn = UiHelpers.CreateFlatIconButton(
                "完全退出软件",
                "保存所有内容并关闭所有桌面便签与后台图标",
                _palette,
                false,
                12,
                new Thickness(10, 4, 10, 4),
                delegate { _controller.ExitApplication(); });
            Grid.SetColumn(quitBtn, 3);
            utilRow.Children.Add(quitBtn);

            footerStack.Children.Add(utilRow);
            footer.Child = footerStack;
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            outer.Child = root;
            Content = outer;

            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (!_controller.IsShuttingDown)
                {
                    e.Cancel = true;
                    Hide();
                    _controller.OnManagerHidden();
                }
            };
        }

        private UIElement BuildSettingToggle(string labelText, bool initialChecked, Action<bool> onChanged)
        {
            StackPanel panel = new StackPanel();
            panel.Orientation = Orientation.Horizontal;
            panel.Margin = new Thickness(0, 0, 22, 2);

            Border cb = UiHelpers.CreateCreamCheckbox(initialChecked, _palette, true, onChanged);
            cb.Margin = new Thickness(0, 1, 7, 0);
            panel.Children.Add(cb);

            TextBlock lbl = new TextBlock();
            lbl.Text = labelText;
            lbl.FontSize = 12.5;
            lbl.Foreground = _palette.PrimaryInkBrush;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(lbl);

            return panel;
        }

        public void RefreshList()
        {
            if (_cardsPanel == null)
                return;

            _cardsPanel.Children.Clear();
            List<NoteItem> all = _controller.Database.Notes;
            string keyword = (_searchBox != null ? _searchBox.Text : "").Trim();

            int openTotal = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsOpenOnDesktop)
                    openTotal++;
            }
            if (_countSummaryText != null)
            {
                _countSummaryText.Text = string.Format("共 {0} 张便签（桌面显示 {1} 张）", all.Count, openTotal);
            }

            int shown = 0;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                NoteItem note = all[i];
                if (keyword.Length > 0)
                {
                    string hay = ((note.Title ?? "") + "\n" + (note.TextContent ?? "") + "\n" + note.GetPreviewText());
                    if (hay.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                _cardsPanel.Children.Add(BuildNoteCard(note));
                shown++;
            }

            if (shown == 0)
            {
                Border emptyBox = new Border();
                emptyBox.Padding = new Thickness(20, 42, 20, 42);
                TextBlock emptyTb = new TextBlock();
                emptyTb.Text = keyword.Length > 0
                    ? "没有找到包含该关键词的便签"
                    : "还没有便签，点击上方「＋ 新建记事贴」开始记录吧";
                emptyTb.FontSize = 13.5;
                emptyTb.Foreground = _palette.MutedInkBrush;
                emptyTb.HorizontalAlignment = HorizontalAlignment.Center;
                emptyBox.Child = emptyTb;
                _cardsPanel.Children.Add(emptyBox);
            }
        }

        private UIElement BuildNoteCard(NoteItem note)
        {
            PaperPalette notePalette = ThemeManager.ResolveForNote(note);

            Border card = new Border();
            card.Background = notePalette.BodyBrush;
            card.BorderBrush = notePalette.BorderBrush;
            card.BorderThickness = new Thickness(1, 4, 1, 1);
            card.CornerRadius = new CornerRadius(7);
            card.Padding = new Thickness(13, 10, 12, 10);
            card.Margin = new Thickness(0, 0, 0, 8);
            card.Cursor = Cursors.Hand;

            card.MouseEnter += delegate
            {
                card.BorderBrush = new SolidColorBrush(Color.FromRgb(180, 166, 142));
            };
            card.MouseLeave += delegate
            {
                card.BorderBrush = notePalette.BorderBrush;
            };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    e.Handled = true;
                    _controller.OpenOrFocusNote(note);
                }
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel infoStack = new StackPanel();

            // Header line of card
            WrapPanel metaRow = new WrapPanel();
            metaRow.VerticalAlignment = VerticalAlignment.Center;

            TextBlock titleTb = new TextBlock();
            titleTb.Text = string.IsNullOrWhiteSpace(note.Title) ? "便签" : note.Title;
            titleTb.FontSize = 14;
            titleTb.FontWeight = FontWeights.SemiBold;
            titleTb.Foreground = notePalette.PrimaryInkBrush;
            titleTb.Margin = new Thickness(0, 0, 8, 0);
            metaRow.Children.Add(titleTb);

            metaRow.Children.Add(BuildBadge(
                note.IsOpenOnDesktop ? "桌面显示中" : "已收起",
                note.IsOpenOnDesktop));

            if (note.IsTodoMode)
                metaRow.Children.Add(BuildBadge("待办清单", false));
            if (note.IsTopmost)
                metaRow.Children.Add(BuildBadge("置顶", false));

            TextBlock timeTb = new TextBlock();
            timeTb.Text = note.UpdatedAt ?? "";
            timeTb.FontSize = 11.5;
            timeTb.Foreground = notePalette.MutedInkBrush;
            timeTb.VerticalAlignment = VerticalAlignment.Center;
            timeTb.Margin = new Thickness(4, 0, 0, 0);
            metaRow.Children.Add(timeTb);

            infoStack.Children.Add(metaRow);

            // Preview snippet
            TextBlock previewTb = new TextBlock();
            previewTb.Text = note.GetPreviewText();
            previewTb.FontSize = 13;
            previewTb.Foreground = string.IsNullOrWhiteSpace(note.TextContent) && (note.Todos == null || note.Todos.Count == 0)
                ? notePalette.MutedInkBrush
                : notePalette.PrimaryInkBrush;
            previewTb.TextTrimming = TextTrimming.CharacterEllipsis;
            previewTb.MaxHeight = 38;
            previewTb.TextWrapping = TextWrapping.Wrap;
            previewTb.Margin = new Thickness(0, 6, 10, 0);
            infoStack.Children.Add(previewTb);

            Grid.SetColumn(infoStack, 0);
            grid.Children.Add(infoStack);

            // Action Buttons on Right
            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;

            Border showBtn = UiHelpers.CreateFlatIconButton(
                note.IsOpenOnDesktop ? "定位" : "贴到桌面",
                note.IsOpenOnDesktop ? "将该桌面便签置于最前" : "在桌面上重新打开这张便签",
                notePalette,
                !note.IsOpenOnDesktop,
                12,
                new Thickness(8, 4, 8, 4),
                delegate
                {
                    _controller.OpenOrFocusNote(note);
                    RefreshList();
                });
            actions.Children.Add(showBtn);

            if (note.IsOpenOnDesktop)
            {
                Border hideBtn = UiHelpers.CreateFlatIconButton(
                    "收起",
                    "从桌面暂时收起（数据保留在列表中）",
                    notePalette,
                    false,
                    12,
                    new Thickness(7, 4, 7, 4),
                    delegate
                    {
                        _controller.HideNoteFromDesktop(note);
                        RefreshList();
                    });
                actions.Children.Add(hideBtn);
            }

            Border delBtn = UiHelpers.CreateFlatIconButton(
                "删除",
                "永久删除这张便签",
                notePalette,
                false,
                12,
                new Thickness(7, 4, 7, 4),
                delegate
                {
                    bool ok = note.IsCompletelyEmpty() || CreamDialog.Confirm(
                        this,
                        "删除便签",
                        "确定要删除「" + (string.IsNullOrWhiteSpace(note.Title) ? "便签" : note.Title) + "」吗？",
                        "确定删除",
                        "取消");
                    if (ok)
                    {
                        _controller.DeleteNote(note);
                        RefreshList();
                    }
                });
            actions.Children.Add(delBtn);

            Grid.SetColumn(actions, 1);
            grid.Children.Add(actions);

            card.Child = grid;
            return card;
        }

        private UIElement BuildBadge(string text, bool highlight)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(4);
            b.Padding = new Thickness(6, 1, 6, 1);
            b.Margin = new Thickness(0, 0, 5, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            if (highlight)
            {
                b.Background = new SolidColorBrush(Color.FromArgb(36, _palette.AccentTone.R, _palette.AccentTone.G, _palette.AccentTone.B));
                b.BorderBrush = new SolidColorBrush(Color.FromArgb(90, _palette.AccentTone.R, _palette.AccentTone.G, _palette.AccentTone.B));
                b.BorderThickness = new Thickness(1);
            }
            else
            {
                b.Background = _palette.HeaderBrush;
                b.BorderBrush = _palette.BorderBrush;
                b.BorderThickness = new Thickness(1);
            }

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 11;
            tb.Foreground = highlight ? _palette.PrimaryInkBrush : _palette.MutedInkBrush;
            b.Child = tb;
            return b;
        }

        private void ExportBackupToTxt()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "导出便签备份";
            dlg.Filter = "文本文件 (*.txt)|*.txt";
            dlg.FileName = "米白便签备份_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".txt";
            dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    StorageService.ExportAllToTxt(_controller.Database, dlg.FileName);
                    CreamDialog.Info(this, "导出成功", "便签已全部导出到：\r\n" + dlg.FileName);
                }
                catch (Exception ex)
                {
                    CreamDialog.Info(this, "导出失败", "无法写入文件：" + ex.Message);
                }
            }
        }
    }
}
