using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace MeiBaiNotes
{
    public class StickyNoteWindow : Window
    {
        private readonly AppController _controller;
        private readonly NoteItem _note;
        private PaperPalette _palette;
        private bool _isInitializing;
        private bool _allowPermanentClose;

        // UI Elements: Outer Frame & Header
        private Border _outerBorder;
        private Border _headerBorder;
        private Border _titlePillBorder;
        private TextBlock _titleDisplayLabel;
        private TextBox _titleEditBox;
        private Border _headerDragZone;

        private Border _btnNew;
        private Border _btnMode;
        private Border _btnPin;
        private Border _btnLock;
        private Border _btnList;
        private Border _btnSettings;
        private Border _btnMore;
        private Border _btnClose;

        // UI Elements: Inner Content Box
        private Border _innerBorder;
        private Grid _bodyContainer;
        private Grid _textModePanel;
        private TextBox _editorBox;
        private TextBlock _watermarkText;

        private Grid _todoModePanel;
        private StackPanel _todoListStack;
        private Border _addTodoBtn;
        private TextBlock _clearDoneLink;

        // UI Elements: Footer (part of Outer Frame)
        private Border _footerBorder;
        private TextBlock _statusText;
        private TextBlock _gripGlyph;

        public NoteItem Note
        {
            get { return _note; }
        }

        public StickyNoteWindow(AppController controller, NoteItem note)
        {
            _controller = controller;
            _note = note;
            _palette = ThemeManager.ResolveForNote(_note);
            _isInitializing = true;

            Resources.MergedDictionaries.Add(UiHelpers.GetSharedStyles());

            Title = string.IsNullOrWhiteSpace(_note.Title) ? "米白便签" : _note.Title;
            Icon = UiHelpers.LoadWindowIcon();
            WindowStyle = WindowStyle.None;
            MinWidth = 250;
            MinHeight = 185;
            Width = (_note.Width >= 250 && _note.Width <= 1800) ? _note.Width : 360;
            Height = (_note.Height >= 185 && _note.Height <= 1500) ? _note.Height : 335;
            Topmost = _note.IsTopmost;
            ShowInTaskbar = !_controller.Database.Settings.HideFromTaskbar;
            Opacity = ClampOpacity(_note.OpacityLevel);
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");

            ApplyWindowPosition();
            BuildChrome();
            BuildVisualTree();
            ApplyThemeAndState();
            RefreshBodyContent();

            Loaded += OnWindowLoaded;
            LocationChanged += OnBoundsChanged;
            SizeChanged += OnBoundsChanged;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewMouseWheel += OnWindowPreviewMouseWheel;
            Deactivated += delegate { CommitTitleEditMode(); };
            Closing += OnWindowClosing;

            _isInitializing = false;
        }

        private double ClampOpacity(double val)
        {
            if (double.IsNaN(val) || val <= 0.4 || val > 1.0)
                return 1.0;
            return val;
        }

        private void ApplyWindowPosition()
        {
            Rect workArea = SystemParameters.WorkArea;
            if (double.IsNaN(_note.Left) || double.IsNaN(_note.Top))
            {
                int openCount = _controller.GetOpenWindowCount();
                double offset = (openCount % 8) * 28.0;
                double startX = workArea.Right - Width - 48 - offset;
                double startY = workArea.Top + 56 + offset;
                if (startX < workArea.Left + 20)
                    startX = workArea.Left + 40;
                if (startY + Height > workArea.Bottom - 20)
                    startY = workArea.Top + 40;

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = startX;
                Top = startY;
                _note.Left = Left;
                _note.Top = Top;
            }
            else
            {
                double vLeft = SystemParameters.VirtualScreenLeft;
                double vTop = SystemParameters.VirtualScreenTop;
                double vRight = vLeft + SystemParameters.VirtualScreenWidth;
                double vBottom = vTop + SystemParameters.VirtualScreenHeight;

                double targetX = _note.Left;
                double targetY = _note.Top;

                if (targetX < vLeft - Width + 80) targetX = workArea.Left + 40;
                if (targetX > vRight - 80) targetX = workArea.Right - Width - 40;
                if (targetY < vTop) targetY = workArea.Top + 40;
                if (targetY > vBottom - 60) targetY = workArea.Bottom - Height - 40;

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = targetX;
                Top = targetY;
            }
        }

        private void BuildChrome()
        {
            ResizeMode = _note.IsLocked ? ResizeMode.NoResize : ResizeMode.CanResize;
            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = _note.IsLocked ? new Thickness(0) : new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(1);
            chrome.CornerRadius = new CornerRadius(0);
            WindowChrome.SetWindowChrome(this, chrome);
        }

        private void BuildVisualTree()
        {
            _outerBorder = new Border();
            _outerBorder.BorderThickness = new Thickness(1);

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });

            // =====================================================
            // 1. Header Bar (Outer Frame Top)
            //    [＋] [短标题框]  <--- 整段宽阔空白拖动区 --->  [工具按钮]
            // =====================================================
            _headerBorder = new Border();
            _headerBorder.Background = Brushes.Transparent;
            _headerBorder.Padding = new Thickness(5, 0, 5, 0);

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 0: +
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 1: Bounded small title pill
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Col 2: Pure Drag Zone
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 3: Right Tools

            _btnNew = UiHelpers.CreateFlatIconButton("＋", "新建一张便签 (Ctrl+N)", _palette, false, 15, new Thickness(6, 3, 6, 3), delegate
            {
                CommitTitleEditMode();
                _controller.CreateNewNote(false, this);
            });
            Grid.SetColumn(_btnNew, 0);
            headerGrid.Children.Add(_btnNew);

            // Compact, visually framed small title box (MaxWidth 80px!)
            _titlePillBorder = new Border();
            _titlePillBorder.CornerRadius = new CornerRadius(4);
            _titlePillBorder.BorderThickness = new Thickness(1);
            _titlePillBorder.MaxWidth = 80;
            _titlePillBorder.MinWidth = 44;
            _titlePillBorder.Height = 23;
            _titlePillBorder.Margin = new Thickness(3, 0, 4, 0);
            _titlePillBorder.Padding = new Thickness(6, 0, 6, 0);
            _titlePillBorder.VerticalAlignment = VerticalAlignment.Center;
            _titlePillBorder.Cursor = Cursors.Hand;
            _titlePillBorder.ToolTip = "轻点修改便签标题（按住拖动也可直接移动便签）";

            Grid titleInnerGrid = new Grid();

            _titleDisplayLabel = new TextBlock();
            _titleDisplayLabel.Text = string.IsNullOrWhiteSpace(_note.Title) ? "便签" : _note.Title;
            _titleDisplayLabel.FontSize = 12;
            _titleDisplayLabel.FontWeight = FontWeights.SemiBold;
            _titleDisplayLabel.VerticalAlignment = VerticalAlignment.Center;
            _titleDisplayLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            titleInnerGrid.Children.Add(_titleDisplayLabel);

            _titleEditBox = new TextBox();
            _titleEditBox.Text = string.IsNullOrWhiteSpace(_note.Title) ? "便签" : _note.Title;
            _titleEditBox.FontSize = 12;
            _titleEditBox.FontWeight = FontWeights.SemiBold;
            _titleEditBox.Width = 74;
            _titleEditBox.MaxLength = 18;
            _titleEditBox.Background = Brushes.Transparent;
            _titleEditBox.BorderThickness = new Thickness(0);
            _titleEditBox.Padding = new Thickness(0);
            _titleEditBox.VerticalAlignment = VerticalAlignment.Center;
            _titleEditBox.Visibility = Visibility.Collapsed;

            _titleEditBox.TextChanged += delegate
            {
                if (_isInitializing) return;
                _note.Title = _titleEditBox.Text;
                _titleDisplayLabel.Text = string.IsNullOrWhiteSpace(_note.Title) ? "便签" : _note.Title;
                Title = _titleDisplayLabel.Text;
                _note.Touch();
                UpdateFooterStatus(null);
                _controller.NotifyNoteUpdated(_note);
            };
            _titleEditBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter || e.Key == Key.Escape)
                {
                    e.Handled = true;
                    CommitTitleEditMode();
                    FocusPrimaryInput();
                }
            };
            _titleEditBox.LostFocus += delegate
            {
                CommitTitleEditMode();
            };
            titleInnerGrid.Children.Add(_titleEditBox);

            _titlePillBorder.Child = titleInnerGrid;
            _titlePillBorder.MouseLeftButtonDown += OnTitlePillMouseLeftButtonDown;

            Grid.SetColumn(_titlePillBorder, 1);
            headerGrid.Children.Add(_titlePillBorder);

            // Dedicated Wide Open Drag Area between Title Pill and Right Buttons
            _headerDragZone = new Border();
            _headerDragZone.Background = Brushes.Transparent;
            _headerDragZone.HorizontalAlignment = HorizontalAlignment.Stretch;
            _headerDragZone.VerticalAlignment = VerticalAlignment.Stretch;
            _headerDragZone.MouseLeftButtonDown += OnDragZoneMouseLeftButtonDown;
            Grid.SetColumn(_headerDragZone, 2);
            headerGrid.Children.Add(_headerDragZone);

            // Right Action Buttons
            StackPanel rightTools = new StackPanel();
            rightTools.Orientation = Orientation.Horizontal;
            rightTools.VerticalAlignment = VerticalAlignment.Center;

            _btnMode = UiHelpers.CreateFlatIconButton(
                _note.IsTodoMode ? "☑待办" : "待办",
                "在「自由记事」与「打钩待办清单」之间切换",
                _palette,
                _note.IsTodoMode,
                12,
                new Thickness(5, 3, 5, 3),
                delegate { CommitTitleEditMode(); ToggleNoteMode(); });

            _btnPin = UiHelpers.CreateFlatIconButton(
                "置顶",
                "置顶显示（始终浮在其他窗口上方）",
                _palette,
                _note.IsTopmost,
                12,
                new Thickness(5, 3, 5, 3),
                delegate { CommitTitleEditMode(); ToggleTopmost(); });

            _btnLock = UiHelpers.CreateFlatIconButton(
                "🔒已锁",
                "点击解锁便签",
                _palette,
                true,
                11.5,
                new Thickness(5, 3, 5, 3),
                delegate { CommitTitleEditMode(); ToggleLock(); });
            _btnLock.Visibility = _note.IsLocked ? Visibility.Visible : Visibility.Collapsed;

            _btnList = UiHelpers.CreateFlatIconButton(
                "列表",
                "打开全部便签管理列表",
                _palette,
                false,
                12,
                new Thickness(5, 3, 5, 3),
                delegate { CommitTitleEditMode(); _controller.ShowManagerWindow(); });

            _btnSettings = UiHelpers.CreateFlatIconButton(
                "⚙",
                "打开设置（自定义全局快捷键、RGB 内外框颜色、常规选项）",
                _palette,
                false,
                13,
                new Thickness(6, 3, 6, 3),
                delegate { CommitTitleEditMode(); _controller.ShowSettingsWindow(); });

            _btnMore = UiHelpers.CreateFlatIconButton(
                "⋯",
                "更多选项（RGB 内外框配色、字号、透明度、删除）",
                _palette,
                false,
                13,
                new Thickness(5, 3, 5, 3),
                delegate { CommitTitleEditMode(); OpenMoreContextMenu(); });

            _btnClose = UiHelpers.CreateFlatIconButton(
                "✕",
                "收起便签（内容已自动保存，按快捷键 Alt+S 或在「列表」中可随时打开）",
                _palette,
                false,
                12,
                new Thickness(6, 3, 6, 3),
                HideOrDiscardWindow);

            rightTools.Children.Add(_btnMode);
            rightTools.Children.Add(_btnPin);
            rightTools.Children.Add(_btnLock);
            rightTools.Children.Add(_btnList);
            rightTools.Children.Add(_btnSettings);
            rightTools.Children.Add(_btnMore);
            rightTools.Children.Add(_btnClose);

            Grid.SetColumn(rightTools, 3);
            headerGrid.Children.Add(rightTools);
            _headerBorder.Child = headerGrid;
            Grid.SetRow(_headerBorder, 0);
            rootGrid.Children.Add(_headerBorder);

            // =====================================================
            // 2. Inner Content Box (内框：写字与待办内容区)
            // =====================================================
            _innerBorder = new Border();
            _innerBorder.Margin = new Thickness(5, 0, 5, 0);
            _innerBorder.CornerRadius = new CornerRadius(5);
            _innerBorder.BorderThickness = new Thickness(1);

            _bodyContainer = new Grid();
            _bodyContainer.MouseDown += delegate { CommitTitleEditMode(); };

            // 2A. Text Mode Panel
            _textModePanel = new Grid();
            _editorBox = new TextBox();
            _editorBox.AcceptsReturn = true;
            _editorBox.AcceptsTab = true;
            _editorBox.TextWrapping = TextWrapping.Wrap;
            _editorBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _editorBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _editorBox.BorderThickness = new Thickness(0);
            _editorBox.Background = Brushes.Transparent;
            _editorBox.Padding = new Thickness(12, 10, 12, 8);
            _editorBox.Text = _note.TextContent ?? "";
            _editorBox.GotFocus += delegate { CommitTitleEditMode(); };
            _editorBox.TextChanged += delegate
            {
                if (_isInitializing) return;
                _note.TextContent = _editorBox.Text;
                _watermarkText.Visibility = string.IsNullOrEmpty(_editorBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                _note.Touch();
                UpdateFooterStatus(null);
                _controller.NotifyNoteUpdated(_note);
            };

            _watermarkText = new TextBlock();
            _watermarkText.Text = "在这里随手记事、备忘...";
            _watermarkText.IsHitTestVisible = false;
            _watermarkText.Margin = new Thickness(14, 11, 14, 8);
            _watermarkText.Visibility = string.IsNullOrEmpty(_note.TextContent)
                ? Visibility.Visible
                : Visibility.Collapsed;

            _textModePanel.Children.Add(_watermarkText);
            _textModePanel.Children.Add(_editorBox);

            // 2B. Todo Mode Panel
            _todoModePanel = new Grid();
            ScrollViewer todoScroll = new ScrollViewer();
            todoScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            todoScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            todoScroll.Padding = new Thickness(10, 8, 8, 8);

            StackPanel todoOuterStack = new StackPanel();
            _todoListStack = new StackPanel();
            todoOuterStack.Children.Add(_todoListStack);

            Grid todoBottomBar = new Grid();
            todoBottomBar.Margin = new Thickness(2, 6, 4, 4);
            todoBottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            todoBottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            todoBottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _addTodoBtn = new Border();
            _addTodoBtn.CornerRadius = new CornerRadius(5);
            _addTodoBtn.Padding = new Thickness(8, 4, 10, 4);
            _addTodoBtn.Cursor = Cursors.Hand;
            TextBlock addTb = new TextBlock();
            addTb.Text = "＋ 添加待办事项";
            addTb.FontSize = 12.5;
            _addTodoBtn.Child = addTb;
            _addTodoBtn.MouseEnter += delegate { if (!_note.IsLocked) _addTodoBtn.Background = _palette.HoverBrush; };
            _addTodoBtn.MouseLeave += delegate { _addTodoBtn.Background = Brushes.Transparent; };
            _addTodoBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_note.IsLocked) return;
                CommitTitleEditMode();
                AddTodoRowAt(_note.Todos.Count, true);
            };
            Grid.SetColumn(_addTodoBtn, 0);
            todoBottomBar.Children.Add(_addTodoBtn);

            _clearDoneLink = new TextBlock();
            _clearDoneLink.Text = "清理已完成";
            _clearDoneLink.FontSize = 12;
            _clearDoneLink.Cursor = Cursors.Hand;
            _clearDoneLink.VerticalAlignment = VerticalAlignment.Center;
            _clearDoneLink.Visibility = Visibility.Collapsed;
            _clearDoneLink.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_note.IsLocked) return;
                ClearCompletedTodos();
            };
            Grid.SetColumn(_clearDoneLink, 2);
            todoBottomBar.Children.Add(_clearDoneLink);

            todoOuterStack.Children.Add(todoBottomBar);
            todoScroll.Content = todoOuterStack;
            _todoModePanel.Children.Add(todoScroll);

            _bodyContainer.Children.Add(_textModePanel);
            _bodyContainer.Children.Add(_todoModePanel);
            _innerBorder.Child = _bodyContainer;
            Grid.SetRow(_innerBorder, 1);
            rootGrid.Children.Add(_innerBorder);

            // =====================================================
            // 3. Footer Bar (Outer Frame Bottom - Also Draggable!)
            // =====================================================
            _footerBorder = new Border();
            _footerBorder.Background = Brushes.Transparent;
            _footerBorder.Padding = new Thickness(10, 0, 7, 2);
            _footerBorder.MouseLeftButtonDown += OnDragZoneMouseLeftButtonDown;

            Grid footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusText = new TextBlock();
            _statusText.FontSize = 11;
            _statusText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_statusText, 0);
            footerGrid.Children.Add(_statusText);

            _gripGlyph = new TextBlock();
            _gripGlyph.Text = "◢";
            _gripGlyph.FontSize = 10;
            _gripGlyph.Opacity = 0.5;
            _gripGlyph.VerticalAlignment = VerticalAlignment.Bottom;
            _gripGlyph.IsHitTestVisible = false;
            Grid.SetColumn(_gripGlyph, 1);
            footerGrid.Children.Add(_gripGlyph);

            _footerBorder.Child = footerGrid;
            Grid.SetRow(_footerBorder, 2);
            rootGrid.Children.Add(_footerBorder);

            _outerBorder.Child = rootGrid;
            Content = _outerBorder;
        }

        private void OnTitlePillMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_titleEditBox.Visibility == Visibility.Visible)
                return;

            e.Handled = true;
            if (_note.IsLocked)
                return;

            if (e.ClickCount == 2)
            {
                EnterTitleEditMode();
                return;
            }

            // Allow dragging right over the title box too! If mouse did not move, treat as click-to-rename.
            double beforeX = Left;
            double beforeY = Top;
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }

            if (Math.Abs(Left - beforeX) < 2.0 && Math.Abs(Top - beforeY) < 2.0)
            {
                EnterTitleEditMode();
            }
        }

        private void EnterTitleEditMode()
        {
            if (_note.IsLocked) return;
            _titleDisplayLabel.Visibility = Visibility.Collapsed;
            _titleEditBox.Text = _note.Title ?? "";
            _titleEditBox.Visibility = Visibility.Visible;
            _titleEditBox.Focus();
            _titleEditBox.SelectAll();
        }

        private void CommitTitleEditMode()
        {
            if (_titleEditBox == null || _titleEditBox.Visibility != Visibility.Visible)
                return;

            if (string.IsNullOrWhiteSpace(_titleEditBox.Text))
            {
                _note.Title = "便签";
                _titleEditBox.Text = "便签";
            }
            _titleDisplayLabel.Text = _note.Title;
            Title = _note.Title;
            _titleEditBox.Visibility = Visibility.Collapsed;
            _titleDisplayLabel.Visibility = Visibility.Visible;
        }

        private void OnDragZoneMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            CommitTitleEditMode();

            if (e.ClickCount == 2)
            {
                e.Handled = true;
                ToggleTopmost();
                return;
            }

            if (_note.IsLocked)
                return;

            if (e.ButtonState == MouseButtonState.Pressed)
            {
                e.Handled = true;
                try
                {
                    DragMove();
                }
                catch { }
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (!_note.IsLocked)
            {
                FocusPrimaryInput();
            }
        }

        public void FocusPrimaryInput()
        {
            if (_note.IsLocked)
                return;

            CommitTitleEditMode();

            if (!_note.IsTodoMode)
            {
                _editorBox.Focus();
                _editorBox.CaretIndex = _editorBox.Text.Length;
            }
            else if (_todoListStack.Children.Count > 0)
            {
                FocusTodoRow(_todoListStack.Children.Count - 1);
            }
        }

        private void OnBoundsChanged(object sender, EventArgs e)
        {
            if (_isInitializing || !IsLoaded || WindowState != WindowState.Normal)
                return;

            _note.Left = Left;
            _note.Top = Top;
            _note.Width = Width;
            _note.Height = Height;
            _controller.RequestSave();
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Key == Key.N)
                {
                    e.Handled = true;
                    _controller.CreateNewNote(false, this);
                }
                else if (e.Key == Key.S)
                {
                    e.Handled = true;
                    _controller.SaveImmediately();
                    UpdateFooterStatus("已保存在本地 ✓");
                }
                else if (e.Key == Key.OemPlus || e.Key == Key.Add)
                {
                    e.Handled = true;
                    ChangeFontSize(1);
                }
                else if (e.Key == Key.OemMinus || e.Key == Key.Subtract)
                {
                    e.Handled = true;
                    ChangeFontSize(-1);
                }
                else if (e.Key == Key.D0 || e.Key == Key.NumPad0)
                {
                    e.Handled = true;
                    SetFontSize(15);
                }
            }
        }

        private void OnWindowPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                ChangeFontSize(e.Delta > 0 ? 1 : -1);
            }
        }

        public void UpdateTaskbarVisibility()
        {
            ShowInTaskbar = !_controller.Database.Settings.HideFromTaskbar;
        }

        public void ApplyThemeAndState()
        {
            _palette = ThemeManager.ResolveForNote(_note);

            // Outer Frame (外框颜色)
            Background = _palette.HeaderBrush;
            _outerBorder.Background = _palette.HeaderBrush;
            _outerBorder.BorderBrush = _palette.BorderBrush;

            // Small bounded title pill
            bool outerDark = ThemeManager.GetLuminance(_palette.HeaderBg) < 135;
            Color pillBg = outerDark
                ? ThemeManager.ShiftBrightness(_palette.HeaderBg, 18)
                : ThemeManager.ShiftBrightness(_palette.HeaderBg, 10);
            _titlePillBorder.Background = new SolidColorBrush(pillBg);
            _titlePillBorder.BorderBrush = _palette.BorderBrush;

            _titleDisplayLabel.Foreground = _palette.HeaderInkBrush;
            _titleDisplayLabel.Text = string.IsNullOrWhiteSpace(_note.Title) ? "便签" : _note.Title;
            _titleEditBox.Foreground = _palette.HeaderInkBrush;
            _titleEditBox.CaretBrush = _palette.HeaderInkBrush;
            _titleEditBox.IsReadOnly = _note.IsLocked;

            // Inner Box (内框颜色)
            _innerBorder.Background = _palette.BodyBrush;
            _innerBorder.BorderBrush = _palette.InnerBorderBrush;

            double fs = (_note.FontSize >= 11 && _note.FontSize <= 28) ? _note.FontSize : 15;
            _note.FontSize = fs;

            _editorBox.Foreground = _palette.PrimaryInkBrush;
            _editorBox.CaretBrush = _palette.PrimaryInkBrush;
            _editorBox.FontSize = fs;
            _editorBox.IsReadOnly = _note.IsLocked;

            _watermarkText.Foreground = _palette.MutedInkBrush;
            _watermarkText.FontSize = fs;

            TextBlock addTb = _addTodoBtn.Child as TextBlock;
            if (addTb != null)
                addTb.Foreground = _palette.AccentBrush;
            _addTodoBtn.Visibility = _note.IsLocked ? Visibility.Collapsed : Visibility.Visible;
            _clearDoneLink.Foreground = _palette.MutedInkBrush;

            // Footer sits on Outer Frame
            _statusText.Foreground = _palette.HeaderMutedBrush;
            _gripGlyph.Foreground = _palette.HeaderMutedBrush;
            _gripGlyph.Visibility = _note.IsLocked ? Visibility.Hidden : Visibility.Visible;

            Topmost = _note.IsTopmost;
            Opacity = ClampOpacity(_note.OpacityLevel);
            BuildChrome();

            UiHelpers.SetFlatButtonState(_btnNew, _palette, false, "＋");
            UiHelpers.SetFlatButtonState(_btnMode, _palette, _note.IsTodoMode, _note.IsTodoMode ? "☑待办" : "待办");
            UiHelpers.SetFlatButtonState(_btnPin, _palette, _note.IsTopmost, _note.IsTopmost ? "📌置顶" : "置顶");
            UiHelpers.SetFlatButtonState(_btnLock, _palette, true, "🔒解锁");
            _btnLock.Visibility = _note.IsLocked ? Visibility.Visible : Visibility.Collapsed;
            UiHelpers.SetFlatButtonState(_btnList, _palette, false, "列表");
            UiHelpers.SetFlatButtonState(_btnSettings, _palette, false, "⚙");
            UiHelpers.SetFlatButtonState(_btnMore, _palette, false, "⋯");
            UiHelpers.SetFlatButtonState(_btnClose, _palette, false, "✕");

            if (_note.IsTodoMode && !_isInitializing)
                RebuildTodoRows();

            UpdateFooterStatus(null);
        }

        public void RefreshBodyContent()
        {
            if (_note.IsTodoMode)
            {
                _textModePanel.Visibility = Visibility.Collapsed;
                _todoModePanel.Visibility = Visibility.Visible;
                if (_note.Todos == null || _note.Todos.Count == 0)
                {
                    StorageService.SyncTextToTodos(_note);
                }
                RebuildTodoRows();
            }
            else
            {
                _todoModePanel.Visibility = Visibility.Collapsed;
                _textModePanel.Visibility = Visibility.Visible;
                _isInitializing = true;
                _editorBox.Text = _note.TextContent ?? "";
                _watermarkText.Visibility = string.IsNullOrEmpty(_editorBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                _isInitializing = false;
            }
            UpdateFooterStatus(null);
        }

        private void RebuildTodoRows()
        {
            _todoListStack.Children.Clear();
            if (_note.Todos == null)
                _note.Todos = new List<TodoEntry>();

            for (int i = 0; i < _note.Todos.Count; i++)
            {
                int idx = i;
                _todoListStack.Children.Add(BuildSingleTodoRow(_note.Todos[idx]));
            }
            UpdateTodoSummaryState();
        }

        private UIElement BuildSingleTodoRow(TodoEntry entry)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 2, 0, 4);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox itemBox = new TextBox();
            itemBox.Text = entry.Text ?? "";
            itemBox.FontSize = _note.FontSize;
            itemBox.TextWrapping = TextWrapping.Wrap;
            itemBox.AcceptsReturn = false;
            itemBox.BorderThickness = new Thickness(0);
            itemBox.Background = Brushes.Transparent;
            itemBox.Padding = new Thickness(2, 1, 4, 2);
            itemBox.IsReadOnly = _note.IsLocked;
            itemBox.CaretBrush = _palette.PrimaryInkBrush;
            itemBox.GotFocus += delegate { CommitTitleEditMode(); };

            Action applyCheckVisual = delegate
            {
                if (entry.Done)
                {
                    itemBox.Foreground = _palette.MutedInkBrush;
                    itemBox.TextDecorations = TextDecorations.Strikethrough;
                }
                else
                {
                    itemBox.Foreground = _palette.PrimaryInkBrush;
                    itemBox.TextDecorations = null;
                }
            };
            applyCheckVisual();

            Border check = UiHelpers.CreateCreamCheckbox(entry.Done, _palette, !_note.IsLocked, delegate(bool isChecked)
            {
                entry.Done = isChecked;
                applyCheckVisual();
                StorageService.SyncTodosToText(_note);
                _note.Touch();
                UpdateTodoSummaryState();
                UpdateFooterStatus(null);
                _controller.NotifyNoteUpdated(_note);
            });
            Grid.SetColumn(check, 0);
            row.Children.Add(check);

            itemBox.TextChanged += delegate
            {
                entry.Text = itemBox.Text;
                StorageService.SyncTodosToText(_note);
                _note.Touch();
                UpdateFooterStatus(null);
                _controller.NotifyNoteUpdated(_note);
            };

            itemBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (_note.IsLocked) return;
                int currentIndex = _todoListStack.Children.IndexOf(row);
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    AddTodoRowAt(currentIndex + 1, true);
                }
                else if (e.Key == Key.Back && string.IsNullOrEmpty(itemBox.Text) && _note.Todos.Count > 1)
                {
                    e.Handled = true;
                    RemoveTodoRowAt(currentIndex, Math.Max(0, currentIndex - 1));
                }
                else if (e.Key == Key.Up && currentIndex > 0)
                {
                    e.Handled = true;
                    FocusTodoRow(currentIndex - 1);
                }
                else if (e.Key == Key.Down && currentIndex < _todoListStack.Children.Count - 1)
                {
                    e.Handled = true;
                    FocusTodoRow(currentIndex + 1);
                }
            };
            Grid.SetColumn(itemBox, 1);
            row.Children.Add(itemBox);

            Border delBtn = new Border();
            delBtn.Padding = new Thickness(5, 1, 5, 1);
            delBtn.CornerRadius = new CornerRadius(4);
            delBtn.Cursor = Cursors.Hand;
            delBtn.Opacity = 0.0;
            delBtn.ToolTip = "删除此项";
            TextBlock delTb = new TextBlock();
            delTb.Text = "×";
            delTb.FontSize = 13;
            delTb.Foreground = _palette.MutedInkBrush;
            delBtn.Child = delTb;

            row.MouseEnter += delegate { if (!_note.IsLocked) delBtn.Opacity = 0.85; };
            row.MouseLeave += delegate { delBtn.Opacity = 0.0; };
            delBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_note.IsLocked) return;
                int currentIndex = _todoListStack.Children.IndexOf(row);
                if (_note.Todos.Count <= 1)
                {
                    entry.Text = "";
                    entry.Done = false;
                    RebuildTodoRows();
                }
                else
                {
                    RemoveTodoRowAt(currentIndex, -1);
                }
                StorageService.SyncTodosToText(_note);
                _note.Touch();
                _controller.NotifyNoteUpdated(_note);
            };
            Grid.SetColumn(delBtn, 2);
            row.Children.Add(delBtn);

            return row;
        }

        private void AddTodoRowAt(int index, bool focusNew)
        {
            if (index < 0) index = 0;
            if (index > _note.Todos.Count) index = _note.Todos.Count;

            TodoEntry entry = new TodoEntry(false, "");
            _note.Todos.Insert(index, entry);
            UIElement row = BuildSingleTodoRow(entry);
            _todoListStack.Children.Insert(index, row);

            StorageService.SyncTodosToText(_note);
            _note.Touch();
            UpdateTodoSummaryState();
            UpdateFooterStatus(null);
            _controller.NotifyNoteUpdated(_note);

            if (focusNew)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    FocusTodoRow(index);
                }), System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        private void RemoveTodoRowAt(int index, int focusTargetIndex)
        {
            if (index < 0 || index >= _note.Todos.Count)
                return;

            _note.Todos.RemoveAt(index);
            _todoListStack.Children.RemoveAt(index);
            StorageService.SyncTodosToText(_note);
            _note.Touch();
            UpdateTodoSummaryState();
            UpdateFooterStatus(null);
            _controller.NotifyNoteUpdated(_note);

            if (focusTargetIndex >= 0 && focusTargetIndex < _todoListStack.Children.Count)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    FocusTodoRow(focusTargetIndex);
                }), System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        private void FocusTodoRow(int index)
        {
            if (index < 0 || index >= _todoListStack.Children.Count)
                return;

            Grid row = _todoListStack.Children[index] as Grid;
            if (row != null && row.Children.Count > 1)
            {
                TextBox tb = row.Children[1] as TextBox;
                if (tb != null)
                {
                    tb.Focus();
                    tb.CaretIndex = tb.Text.Length;
                }
            }
        }

        private void ClearCompletedTodos()
        {
            if (_note.Todos == null) return;
            _note.Todos.RemoveAll(delegate(TodoEntry t) { return t.Done; });
            if (_note.Todos.Count == 0)
            {
                _note.Todos.Add(new TodoEntry(false, ""));
            }
            StorageService.SyncTodosToText(_note);
            _note.Touch();
            RebuildTodoRows();
            UpdateFooterStatus(null);
            _controller.NotifyNoteUpdated(_note);
        }

        private void UpdateTodoSummaryState()
        {
            int doneCount = 0;
            if (_note.Todos != null)
            {
                for (int i = 0; i < _note.Todos.Count; i++)
                {
                    if (_note.Todos[i].Done)
                        doneCount++;
                }
            }
            _clearDoneLink.Visibility = (doneCount > 0 && !_note.IsLocked)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void ToggleNoteMode()
        {
            if (_note.IsLocked)
            {
                CreamDialog.Info(this, "便签已锁定", "当前便签处于锁定状态，请先点击右上角「已锁」解锁后再切换模式。");
                return;
            }

            if (!_note.IsTodoMode)
            {
                StorageService.SyncTextToTodos(_note);
                _note.IsTodoMode = true;
            }
            else
            {
                StorageService.SyncTodosToText(_note);
                _note.IsTodoMode = false;
            }

            _note.Touch();
            ApplyThemeAndState();
            RefreshBodyContent();
            _controller.NotifyNoteUpdated(_note);
            FocusPrimaryInput();
        }

        public void SetTopmostState(bool topmost, string toastMsg)
        {
            _note.IsTopmost = topmost;
            ApplyThemeAndState();
            if (!string.IsNullOrEmpty(toastMsg))
                UpdateFooterStatus(toastMsg);
            _controller.NotifyNoteUpdated(_note);
        }

        public void ToggleTopmost()
        {
            SetTopmostState(!_note.IsTopmost, !_note.IsTopmost ? "📌 已开启窗口置顶" : "已解除窗口置顶");
        }

        public void SetLockedState(bool locked, string toastMsg)
        {
            CommitTitleEditMode();
            _note.IsLocked = locked;
            ApplyThemeAndState();
            if (!string.IsNullOrEmpty(toastMsg))
                UpdateFooterStatus(toastMsg);
            _controller.NotifyNoteUpdated(_note);
        }

        public void ToggleLock()
        {
            SetLockedState(!_note.IsLocked, !_note.IsLocked ? "🔒 已锁定便签" : "已解锁便签");
        }

        private void ChangeFontSize(double delta)
        {
            SetFontSize(_note.FontSize + delta);
        }

        private void SetFontSize(double newSize)
        {
            if (newSize < 12) newSize = 12;
            if (newSize > 26) newSize = 26;
            _note.FontSize = newSize;
            ApplyThemeAndState();
            _controller.NotifyNoteUpdated(_note);
        }

        public void UpdateFooterStatus(string overrideText)
        {
            if (_statusText == null)
                return;

            if (!string.IsNullOrEmpty(overrideText))
            {
                _statusText.Text = overrideText;
                return;
            }

            string lockPrefix = _note.IsLocked ? "已锁定 · " : "";

            if (_note.IsTodoMode && _note.Todos != null)
            {
                int total = 0;
                int done = 0;
                for (int i = 0; i < _note.Todos.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(_note.Todos[i].Text) || _note.Todos[i].Done)
                    {
                        total++;
                        if (_note.Todos[i].Done) done++;
                    }
                }
                _statusText.Text = string.Format("{0}待办 {1}/{2} · 自动保存", lockPrefix, done, total);
            }
            else
            {
                int charCount = (_note.TextContent ?? "").Replace("\r", "").Replace("\n", "").Length;
                string timePart;
                if (!string.IsNullOrEmpty(_note.UpdatedAt) && _note.UpdatedAt.Length >= 16)
                    timePart = _note.UpdatedAt.Substring(11, 5);
                else
                    timePart = DateTime.Now.ToString("HH:mm");

                _statusText.Text = string.Format("{0}{1} 字 · 自动保存 {2}", lockPrefix, charCount, timePart);
            }
        }

        private void OpenMoreContextMenu()
        {
            ContextMenu menu = new ContextMenu();

            MenuItem miNewText = new MenuItem { Header = "新建记事便签 (Ctrl+N)" };
            miNewText.Click += delegate { _controller.CreateNewNote(false, this); };
            menu.Items.Add(miNewText);

            MenuItem miNewTodo = new MenuItem { Header = "新建待办清单" };
            miNewTodo.Click += delegate { _controller.CreateNewNote(true, this); };
            menu.Items.Add(miNewTodo);

            MenuItem miLockToggle = new MenuItem
            {
                Header = _note.IsLocked ? "解锁便签（允许移动与编辑）" : "锁定便签在桌面（防误触移动或修改）",
                IsCheckable = true,
                IsChecked = _note.IsLocked
            };
            miLockToggle.Click += delegate { ToggleLock(); };
            menu.Items.Add(miLockToggle);

            menu.Items.Add(new Separator());

            MenuItem miCustomRgb = new MenuItem { Header = "自定义 RGB 颜色（内框与外框）..." };
            miCustomRgb.Click += delegate { _controller.OpenRgbColorPicker(_note, this); };
            menu.Items.Add(miCustomRgb);

            // Paper Theme Submenu
            MenuItem miTheme = new MenuItem { Header = "推荐纸张底色预设" };
            bool isCustom = string.Equals(_note.ThemeKey, "custom", StringComparison.OrdinalIgnoreCase) ||
                            !string.IsNullOrEmpty(_note.CustomInnerHex) || !string.IsNullOrEmpty(_note.CustomOuterHex);
            for (int i = 0; i < ThemeManager.All.Count; i++)
            {
                PaperPalette p = ThemeManager.All[i];
                MenuItem sub = new MenuItem
                {
                    Header = p.DisplayName,
                    IsCheckable = true,
                    IsChecked = !isCustom && string.Equals(_note.ThemeKey, p.Key, StringComparison.OrdinalIgnoreCase)
                };
                string keyCopy = p.Key;
                sub.Click += delegate
                {
                    _note.ThemeKey = keyCopy;
                    _note.CustomInnerHex = "";
                    _note.CustomOuterHex = "";
                    ApplyThemeAndState();
                    _controller.NotifyNoteUpdated(_note);
                };
                miTheme.Items.Add(sub);
            }
            miTheme.Items.Add(new Separator());
            MenuItem subRgb = new MenuItem
            {
                Header = "打开 RGB 色块调色板...",
                IsCheckable = true,
                IsChecked = isCustom
            };
            subRgb.Click += delegate { _controller.OpenRgbColorPicker(_note, this); };
            miTheme.Items.Add(subRgb);
            menu.Items.Add(miTheme);

            // Font size Submenu
            MenuItem miFont = new MenuItem { Header = string.Format("文字大小（当前 {0}）", (int)_note.FontSize) };
            MenuItem fUp = new MenuItem { Header = "放大字号 (Ctrl + +)" };
            fUp.Click += delegate { ChangeFontSize(1); };
            MenuItem fDown = new MenuItem { Header = "缩小字号 (Ctrl + -)" };
            fDown.Click += delegate { ChangeFontSize(-1); };
            MenuItem fReset = new MenuItem { Header = "默认字号 (15)" };
            fReset.Click += delegate { SetFontSize(15); };
            miFont.Items.Add(fUp);
            miFont.Items.Add(fDown);
            miFont.Items.Add(fReset);
            menu.Items.Add(miFont);

            // Opacity Submenu
            MenuItem miOpacity = new MenuItem { Header = "窗口透明度" };
            double[] ops = new double[] { 1.0, 0.92, 0.82 };
            string[] opLabels = new string[] { "不透明 (100%)", "微透柔和 (92%)", "半透贴纸 (82%)" };
            for (int i = 0; i < ops.Length; i++)
            {
                double val = ops[i];
                MenuItem opItem = new MenuItem
                {
                    Header = opLabels[i],
                    IsCheckable = true,
                    IsChecked = Math.Abs(_note.OpacityLevel - val) < 0.03
                };
                opItem.Click += delegate
                {
                    _note.OpacityLevel = val;
                    ApplyThemeAndState();
                    _controller.NotifyNoteUpdated(_note);
                };
                miOpacity.Items.Add(opItem);
            }
            menu.Items.Add(miOpacity);

            menu.Items.Add(new Separator());

            MenuItem miSettings = new MenuItem { Header = "设置（自定义全局快捷键 / 常规）..." };
            miSettings.Click += delegate { _controller.ShowSettingsWindow(); };
            menu.Items.Add(miSettings);

            MenuItem miCopy = new MenuItem { Header = "复制全部内容" };
            miCopy.Click += delegate
            {
                if (_note.IsTodoMode)
                    StorageService.SyncTodosToText(_note);
                Clipboard.SetText(_note.TextContent ?? "");
                UpdateFooterStatus("已复制到剪贴板 ✓");
            };
            menu.Items.Add(miCopy);

            MenuItem miDelete = new MenuItem { Header = "删除这张便签..." };
            miDelete.Click += delegate { RequestDeleteThisNote(); };
            menu.Items.Add(miDelete);

            menu.Items.Add(new Separator());

            MenuItem miQuit = new MenuItem { Header = "完全退出米白便签" };
            miQuit.Click += delegate { _controller.ExitApplication(); };
            menu.Items.Add(miQuit);

            menu.PlacementTarget = _btnMore;
            menu.IsOpen = true;
        }

        private void RequestDeleteThisNote()
        {
            if (!_note.IsCompletelyEmpty())
            {
                bool ok = CreamDialog.Confirm(
                    this,
                    "删除便签",
                    "确定要永久删除这张便签吗？\r\n（若只是暂时不看，点击右上角「✕」或按快捷键收起即可）",
                    "确定删除",
                    "取消");
                if (!ok)
                    return;
            }

            _allowPermanentClose = true;
            _controller.DeleteNote(_note);
        }

        private void HideOrDiscardWindow()
        {
            CommitTitleEditMode();
            if (_note.IsCompletelyEmpty() && _controller.Database.Notes.Count > 1)
            {
                _allowPermanentClose = true;
                _controller.DeleteNote(_note);
                return;
            }

            _note.IsOpenOnDesktop = false;
            _allowPermanentClose = true;
            Close();
            _controller.OnStickyWindowHidden(_note);
        }

        public void CloseWithoutHidingState()
        {
            _allowPermanentClose = true;
            Close();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowPermanentClose && !_controller.IsShuttingDown)
            {
                e.Cancel = true;
                HideOrDiscardWindow();
            }
        }
    }
}
