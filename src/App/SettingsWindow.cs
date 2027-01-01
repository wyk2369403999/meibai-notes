using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace MeiBaiNotes
{
    public class SettingsWindow : Window
    {
        private readonly AppController _controller;
        private readonly PaperPalette _palette;

        // Hotkey recorder UI references
        private Border _recVisibleBox;
        private TextBlock _recVisibleText;
        private TextBlock _recVisibleStatus;

        private Border _recTopmostBox;
        private TextBlock _recTopmostText;
        private TextBlock _recTopmostStatus;

        private Border _recNewBox;
        private TextBlock _recNewText;
        private TextBlock _recNewStatus;

        private Border _recLockBox;
        private TextBlock _recLockText;
        private TextBlock _recLockStatus;

        private HotkeyActionId? _recordingTarget;

        // Color preview swatches in settings
        private Border _defaultOuterSwatch;
        private Border _defaultInnerSwatch;
        private TextBlock _defaultColorSummary;
        private TextBlock _defaultFontLabel;

        public SettingsWindow(AppController controller)
        {
            _controller = controller;
            _palette = ThemeManager.Get("cream");

            Resources.MergedDictionaries.Add(UiHelpers.GetSharedStyles());

            Title = "米白便签 · 设置";
            Icon = UiHelpers.LoadWindowIcon();
            Width = 575;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Background = _palette.BodyBrush;
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            BuildLayout();
            RefreshAllDisplays();

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Deactivated += delegate { StopRecordingIfActive(); };
            Closed += delegate { StopRecordingIfActive(); };
        }

        private void BuildLayout()
        {
            Border outer = new Border();
            outer.Background = _palette.BodyBrush;
            outer.BorderBrush = _palette.BorderBrush;
            outer.BorderThickness = new Thickness(1);

            StackPanel root = new StackPanel();

            // 1. Header Bar
            Border header = new Border();
            header.Background = _palette.HeaderBrush;
            header.BorderBrush = _palette.BorderBrush;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(16, 11, 10, 11);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    StopRecordingIfActive();
                    try { DragMove(); } catch { }
                }
            };

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleTb = new TextBlock();
            titleTb.Text = "米白便签 · 设置";
            titleTb.FontSize = 15;
            titleTb.FontWeight = FontWeights.Bold;
            titleTb.Foreground = _palette.PrimaryInkBrush;
            titleTb.VerticalAlignment = VerticalAlignment.Center;
            headerGrid.Children.Add(titleTb);

            Border closeBtn = UiHelpers.CreateFlatIconButton("✕", "关闭设置", _palette, false, 13, new Thickness(8, 3, 8, 3), delegate
            {
                StopRecordingIfActive();
                Hide();
            });
            Grid.SetColumn(closeBtn, 1);
            headerGrid.Children.Add(closeBtn);
            header.Child = headerGrid;
            root.Children.Add(header);

            StackPanel body = new StackPanel();
            body.Margin = new Thickness(20, 16, 20, 18);

            // ==========================================
            // Section 1: Global Custom Hotkeys
            // ==========================================
            Grid hkHeaderRow = new Grid();
            hkHeaderRow.Margin = new Thickness(0, 0, 0, 4);
            hkHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock sec1Title = new TextBlock
            {
                Text = "一、全局自定义快捷键",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            hkHeaderRow.Children.Add(sec1Title);

            Border resetHkBtn = UiHelpers.CreateFlatIconButton("恢复默认快捷键", "恢复 Alt+S / Alt+T / Alt+N / Alt+L", _palette, false, 12, new Thickness(8, 3, 8, 3), delegate
            {
                StopRecordingIfActive();
                AppSettings s = _controller.Database.Settings;
                s.HotkeyToggleVisible = "Alt+S";
                s.HotkeyToggleTopmost = "Alt+T";
                s.HotkeyNewNote = "Alt+N";
                s.HotkeyToggleLock = "Alt+L";
                _controller.ReapplyGlobalHotkeys();
                _controller.SaveImmediately();
                RefreshAllDisplays();
            });
            Grid.SetColumn(resetHkBtn, 1);
            hkHeaderRow.Children.Add(resetHkBtn);
            body.Children.Add(hkHeaderRow);

            TextBlock hkHint = new TextBlock
            {
                Text = "点击右侧按键框后，直接按下键盘组合键（如 Alt+S、Ctrl+Alt+Z 或 F9）即可完成设置，即使正在使用其他软件也能随时响应。",
                FontSize = 12,
                Foreground = _palette.MutedInkBrush,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18,
                Margin = new Thickness(0, 0, 0, 10)
            };
            body.Children.Add(hkHint);

            Border hkCard = BuildSectionCard();
            StackPanel hkRows = new StackPanel();

            hkRows.Children.Add(BuildHotkeyRow(
                "快捷打开 / 关闭（隐藏）便签",
                HotkeyActionId.ToggleVisible,
                out _recVisibleBox, out _recVisibleText, out _recVisibleStatus, true));

            hkRows.Children.Add(BuildHotkeyRow(
                "自动置顶 / 解除置顶便签",
                HotkeyActionId.ToggleTopmost,
                out _recTopmostBox, out _recTopmostText, out _recTopmostStatus, true));

            hkRows.Children.Add(BuildHotkeyRow(
                "全局快速新建一张便签",
                HotkeyActionId.NewNote,
                out _recNewBox, out _recNewText, out _recNewStatus, true));

            hkRows.Children.Add(BuildHotkeyRow(
                "快捷锁定 / 解锁桌面便签",
                HotkeyActionId.ToggleLock,
                out _recLockBox, out _recLockText, out _recLockStatus, false));

            hkCard.Child = hkRows;
            body.Children.Add(hkCard);

            // ==========================================
            // Section 2: Paper Background & RGB Inner/Outer Colors
            // ==========================================
            TextBlock sec2Title = new TextBlock
            {
                Text = "二、纸张底色与 RGB 内框 / 外框配色",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = _palette.PrimaryInkBrush,
                Margin = new Thickness(0, 16, 0, 8)
            };
            body.Children.Add(sec2Title);

            Border colorCard = BuildSectionCard();
            Grid colorGrid = new Grid();
            colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Mini nested outer+inner swatch
            _defaultOuterSwatch = new Border
            {
                Width = 42,
                Height = 34,
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _defaultInnerSwatch = new Border
            {
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1)
            };
            _defaultOuterSwatch.Child = _defaultInnerSwatch;
            Grid.SetColumn(_defaultOuterSwatch, 0);
            colorGrid.Children.Add(_defaultOuterSwatch);

            _defaultColorSummary = new TextBlock
            {
                FontSize = 12.5,
                LineHeight = 18,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_defaultColorSummary, 1);
            colorGrid.Children.Add(_defaultColorSummary);

            Border openRgbBtn = UiHelpers.CreateActionButton("自定义 RGB 内框/外框...", _palette, true, delegate
            {
                StopRecordingIfActive();
                _controller.OpenRgbColorPicker(null, this);
                RefreshAllDisplays();
            });
            Grid.SetColumn(openRgbBtn, 2);
            colorGrid.Children.Add(openRgbBtn);

            colorCard.Child = colorGrid;
            body.Children.Add(colorCard);

            // ==========================================
            // Section 3: General & Startup Options
            // ==========================================
            TextBlock sec3Title = new TextBlock
            {
                Text = "三、常规设置",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = _palette.PrimaryInkBrush,
                Margin = new Thickness(0, 16, 0, 8)
            };
            body.Children.Add(sec3Title);

            Border genCard = BuildSectionCard();
            StackPanel genStack = new StackPanel();

            genStack.Children.Add(BuildCheckboxSetting(
                "开机自动启动并恢复桌面便签",
                StorageService.IsAutoStartEnabled(),
                delegate(bool en)
                {
                    StorageService.SetAutoStart(en);
                    _controller.NotifySettingsChanged();
                }));

            genStack.Children.Add(BuildCheckboxSetting(
                "隐藏桌面便签的任务栏图标（仅驻留右下角托盘）",
                _controller.Database.Settings.HideFromTaskbar,
                delegate(bool hide)
                {
                    _controller.SetHideFromTaskbar(hide);
                }));

            // Default font size row
            Grid fontRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock fontTitle = new TextBlock
            {
                Text = "新建便签默认字号",
                FontSize = 13,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            fontRow.Children.Add(fontTitle);

            StackPanel fontControls = new StackPanel { Orientation = Orientation.Horizontal };
            Border fMinus = UiHelpers.CreateFlatIconButton("－", "减小默认字号", _palette, false, 13, new Thickness(8, 2, 8, 2), delegate
            {
                ChangeDefaultFont(-1);
            });
            _defaultFontLabel = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0)
            };
            Border fPlus = UiHelpers.CreateFlatIconButton("＋", "增大默认字号", _palette, false, 13, new Thickness(8, 2, 8, 2), delegate
            {
                ChangeDefaultFont(1);
            });
            fontControls.Children.Add(fMinus);
            fontControls.Children.Add(_defaultFontLabel);
            fontControls.Children.Add(fPlus);
            Grid.SetColumn(fontControls, 1);
            fontRow.Children.Add(fontControls);

            genStack.Children.Add(fontRow);
            genCard.Child = genStack;
            body.Children.Add(genCard);

            // Done Button
            Border doneBtn = UiHelpers.CreateActionButton("完成", _palette, false, delegate
            {
                StopRecordingIfActive();
                Hide();
            });
            doneBtn.HorizontalAlignment = HorizontalAlignment.Right;
            doneBtn.Margin = new Thickness(0, 14, 0, 0);
            body.Children.Add(doneBtn);

            root.Children.Add(body);
            outer.Child = root;
            Content = outer;

            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (!_controller.IsShuttingDown)
                {
                    e.Cancel = true;
                    StopRecordingIfActive();
                    Hide();
                }
            };
        }

        private Border BuildSectionCard()
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(253, 251, 246)),
                BorderBrush = _palette.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(14, 10, 14, 10)
            };
        }

        private UIElement BuildHotkeyRow(
            string label,
            HotkeyActionId action,
            out Border recBox,
            out TextBlock recText,
            out TextBlock statusText,
            bool showBottomDivider)
        {
            StackPanel wrap = new StackPanel();

            Grid row = new Grid();
            row.Margin = new Thickness(0, 4, 0, 4);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                FontSize = 13,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);
            row.Children.Add(lbl);

            Border box = new Border
            {
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1.2),
                BorderBrush = _palette.BorderBrush,
                Background = Brushes.White,
                Padding = new Thickness(8, 4, 8, 4),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock tb = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            box.Child = tb;

            HotkeyActionId capturedAction = action;
            box.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                StartRecording(capturedAction);
            };
            Grid.SetColumn(box, 1);
            row.Children.Add(box);

            TextBlock st = new TextBlock
            {
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 4, 0)
            };
            Grid.SetColumn(st, 2);
            row.Children.Add(st);

            Border clearBtn = UiHelpers.CreateFlatIconButton("清除", "停用此快捷键", _palette, false, 11.5, new Thickness(6, 3, 6, 3), delegate
            {
                StopRecordingIfActive();
                SetGestureForAction(capturedAction, "");
                _controller.ReapplyGlobalHotkeys();
                _controller.SaveImmediately();
                RefreshAllDisplays();
            });
            Grid.SetColumn(clearBtn, 3);
            row.Children.Add(clearBtn);

            wrap.Children.Add(row);

            if (showBottomDivider)
            {
                Border div = new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(Color.FromRgb(236, 229, 217)),
                    Margin = new Thickness(0, 4, 0, 4)
                };
                wrap.Children.Add(div);
            }

            recBox = box;
            recText = tb;
            statusText = st;
            return wrap;
        }

        private UIElement BuildCheckboxSetting(string text, bool initialValue, Action<bool> onChanged)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 3, 0, 7)
            };
            Border cb = UiHelpers.CreateCreamCheckbox(initialValue, _palette, true, onChanged);
            cb.Margin = new Thickness(0, 1, 8, 0);
            row.Children.Add(cb);

            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 13,
                Foreground = _palette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(tb);
            return row;
        }

        private void ChangeDefaultFont(double delta)
        {
            double cur = _controller.Database.Settings.DefaultFontSize + delta;
            if (cur < 12) cur = 12;
            if (cur > 26) cur = 26;
            _controller.Database.Settings.DefaultFontSize = cur;
            _controller.RequestSave();
            RefreshAllDisplays();
        }

        private void StartRecording(HotkeyActionId action)
        {
            _recordingTarget = action;
            // Temporarily pause registered Win32 hotkeys so pressing existing combos enters this window
            _controller.PauseGlobalHotkeys();
            RefreshAllDisplays();
        }

        private void StopRecordingIfActive()
        {
            if (_recordingTarget.HasValue)
            {
                _recordingTarget = null;
                _controller.ReapplyGlobalHotkeys();
                RefreshAllDisplays();
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_recordingTarget.HasValue)
                return;

            e.Handled = true;
            Key actualKey = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (actualKey == Key.Escape)
            {
                StopRecordingIfActive();
                return;
            }

            if ((actualKey == Key.Back || actualKey == Key.Delete) && Keyboard.Modifiers == ModifierKeys.None)
            {
                HotkeyActionId target = _recordingTarget.Value;
                _recordingTarget = null;
                SetGestureForAction(target, "");
                _controller.ReapplyGlobalHotkeys();
                _controller.SaveImmediately();
                RefreshAllDisplays();
                return;
            }

            if (GlobalHotkeyManager.IsModifierOnlyKey(actualKey))
                return;

            string formatted = GlobalHotkeyManager.FormatGesture(Keyboard.Modifiers, actualKey);
            if (string.IsNullOrEmpty(formatted))
            {
                // Single letter without modifier is ignored to avoid interfering with normal typing
                return;
            }

            HotkeyActionId act = _recordingTarget.Value;
            _recordingTarget = null;
            SetGestureForAction(act, formatted);
            _controller.ReapplyGlobalHotkeys();
            _controller.SaveImmediately();
            RefreshAllDisplays();
        }

        private string GetGestureForAction(HotkeyActionId action)
        {
            AppSettings s = _controller.Database.Settings;
            switch (action)
            {
                case HotkeyActionId.ToggleVisible: return s.HotkeyToggleVisible;
                case HotkeyActionId.ToggleTopmost: return s.HotkeyToggleTopmost;
                case HotkeyActionId.NewNote: return s.HotkeyNewNote;
                case HotkeyActionId.ToggleLock: return s.HotkeyToggleLock;
                default: return "";
            }
        }

        private void SetGestureForAction(HotkeyActionId action, string gesture)
        {
            AppSettings s = _controller.Database.Settings;
            // Clear duplicate binding if another action used the exact same combo
            if (!string.IsNullOrEmpty(gesture))
            {
                if (action != HotkeyActionId.ToggleVisible && string.Equals(s.HotkeyToggleVisible, gesture, StringComparison.OrdinalIgnoreCase))
                    s.HotkeyToggleVisible = "";
                if (action != HotkeyActionId.ToggleTopmost && string.Equals(s.HotkeyToggleTopmost, gesture, StringComparison.OrdinalIgnoreCase))
                    s.HotkeyToggleTopmost = "";
                if (action != HotkeyActionId.NewNote && string.Equals(s.HotkeyNewNote, gesture, StringComparison.OrdinalIgnoreCase))
                    s.HotkeyNewNote = "";
                if (action != HotkeyActionId.ToggleLock && string.Equals(s.HotkeyToggleLock, gesture, StringComparison.OrdinalIgnoreCase))
                    s.HotkeyToggleLock = "";
            }

            switch (action)
            {
                case HotkeyActionId.ToggleVisible: s.HotkeyToggleVisible = gesture; break;
                case HotkeyActionId.ToggleTopmost: s.HotkeyToggleTopmost = gesture; break;
                case HotkeyActionId.NewNote: s.HotkeyNewNote = gesture; break;
                case HotkeyActionId.ToggleLock: s.HotkeyToggleLock = gesture; break;
            }
        }

        public void RefreshAllDisplays()
        {
            RenderOneHotkeySlot(HotkeyActionId.ToggleVisible, _recVisibleBox, _recVisibleText, _recVisibleStatus);
            RenderOneHotkeySlot(HotkeyActionId.ToggleTopmost, _recTopmostBox, _recTopmostText, _recTopmostStatus);
            RenderOneHotkeySlot(HotkeyActionId.NewNote, _recNewBox, _recNewText, _recNewStatus);
            RenderOneHotkeySlot(HotkeyActionId.ToggleLock, _recLockBox, _recLockText, _recLockStatus);

            AppSettings s = _controller.Database.Settings;
            NoteItem dummy = new NoteItem
            {
                ThemeKey = s.DefaultThemeKey,
                CustomInnerHex = s.DefaultCustomInnerHex,
                CustomOuterHex = s.DefaultCustomOuterHex
            };
            PaperPalette defPal = ThemeManager.ResolveForNote(dummy);

            _defaultOuterSwatch.Background = defPal.HeaderBrush;
            _defaultOuterSwatch.BorderBrush = defPal.BorderBrush;
            _defaultInnerSwatch.Background = defPal.BodyBrush;
            _defaultInnerSwatch.BorderBrush = defPal.InnerBorderBrush;

            _defaultColorSummary.Text = string.Format(
                "当前默认配色\r\n内框 {0}   ·   外框 {1}",
                ThemeManager.ToHex(defPal.BodyBg),
                ThemeManager.ToHex(defPal.HeaderBg));

            _defaultFontLabel.Text = ((int)s.DefaultFontSize).ToString();
        }

        private void RenderOneHotkeySlot(HotkeyActionId action, Border box, TextBlock textTb, TextBlock statusTb)
        {
            if (box == null) return;

            bool isRec = _recordingTarget.HasValue && _recordingTarget.Value == action;
            string gesture = GetGestureForAction(action);

            if (isRec)
            {
                box.BorderBrush = _palette.AccentBrush;
                box.Background = new SolidColorBrush(Color.FromRgb(244, 249, 243));
                textTb.Text = "请按下组合键...";
                textTb.Foreground = _palette.AccentBrush;
                statusTb.Text = "按 Esc 取消";
                statusTb.Foreground = _palette.MutedInkBrush;
                return;
            }

            box.BorderBrush = _palette.BorderBrush;
            box.Background = Brushes.White;

            if (string.IsNullOrWhiteSpace(gesture))
            {
                textTb.Text = "未设置（点击录制）";
                textTb.Foreground = _palette.MutedInkBrush;
                statusTb.Text = "已停用";
                statusTb.Foreground = _palette.MutedInkBrush;
            }
            else
            {
                textTb.Text = gesture.Replace("+", " + ");
                textTb.Foreground = _palette.PrimaryInkBrush;

                HotkeyBindStatus st = _controller.GetHotkeyStatus(action);
                if (st == HotkeyBindStatus.Registered)
                {
                    statusTb.Text = "✓ 已生效";
                    statusTb.Foreground = _palette.AccentBrush;
                    statusTb.ToolTip = "全局快捷键已注册成功，在任意界面按下均可触发";
                }
                else
                {
                    statusTb.Text = "⚠ 被其他软件占用";
                    statusTb.Foreground = new SolidColorBrush(Color.FromRgb(186, 86, 72));
                    statusTb.ToolTip = "该组合键已被电脑上其他正在运行的软件占用，请点击左侧按键框更换其他组合键（例如 Ctrl+Alt+S 或 Alt+Q）";
                }
            }
        }
    }
}
