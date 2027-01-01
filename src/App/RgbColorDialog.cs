using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace MeiBaiNotes
{
    public enum ColorApplyScope
    {
        Cancelled = 0,
        SingleNoteOnly = 1,
        AllNotesAndDefault = 2,
        DefaultOnly = 3
    }

    public class RgbColorDialog : Window
    {
        public Color SelectedInnerColor { get; private set; }
        public Color SelectedOuterColor { get; private set; }
        public string SelectedPresetKey { get; private set; }
        public ColorApplyScope ResultScope { get; private set; }

        private readonly bool _hasSingleNoteTarget;
        private readonly PaperPalette _dialogUiPalette;
        private bool _editingOuter; // false = editing Inner (内框), true = editing Outer (外框)
        private bool _suppressInputs;

        // HSV state of active channel
        private double _hue; // 0..360
        private double _sat; // 0..1
        private double _val; // 0..1

        // Target selector cards
        private Border _innerTargetCard;
        private Border _innerSwatchBox;
        private TextBlock _innerHexLabel;

        private Border _outerTargetCard;
        private Border _outerSwatchBox;
        private TextBlock _outerHexLabel;

        // 2D HSV picker & Hue bar
        private const int SvWidth = 186;
        private const int SvHeight = 124;
        private const int HueWidth = 186;
        private const int HueHeight = 16;
        private WriteableBitmap _svBitmap;
        private WriteableBitmap _hueBitmap;
        private Canvas _svOverlayCanvas;
        private Ellipse _svCursor;
        private Canvas _hueOverlayCanvas;
        private Border _hueCursor;
        private bool _draggingSv;
        private bool _draggingHue;

        // RGB Sliders & TextBoxes
        private Slider _sliderR;
        private Slider _sliderG;
        private Slider _sliderB;
        private TextBox _boxR;
        private TextBox _boxG;
        private TextBox _boxB;
        private TextBox _boxHex;

        // Live Mini Sticky Note Preview
        private Border _previewOuterFrame;
        private TextBlock _previewHeaderTitle;
        private TextBlock _previewHeaderBtns;
        private Border _previewInnerBox;
        private TextBlock _previewBodyText;
        private TextBlock _previewFooterText;

        private static readonly string[] SwatchHexGrid = new string[]
        {
            // Row 1: Light soothing paper tones
            "#FAF6EE", "#FFFDF9", "#FDF4E3", "#FEF9E1", "#F5EFE0", "#F1F8F3", "#EEF5E8", "#EEF5FA", "#F4F1F9", "#FBF0EE",
            // Row 2: Soft Morandi frame / pastel tones
            "#EDE5D6", "#DFD1BA", "#F2D7B6", "#F4E5AA", "#CFE3C8", "#C4DFDB", "#C8D9EB", "#D8CEE8", "#ECCBCF", "#DCDAD5",
            // Row 3: Rich / Dark accent RGB blocks
            "#7B6651", "#4A3C31", "#527355", "#3C5C66", "#3E5475", "#2C2C30", "#DF7C6A", "#E09E54", "#D2B64C", "#789B73"
        };

        public RgbColorDialog(Window owner, Color initialInner, Color initialOuter, bool hasSingleNoteTarget)
        {
            _hasSingleNoteTarget = hasSingleNoteTarget;
            _dialogUiPalette = ThemeManager.Get("cream");
            SelectedInnerColor = initialInner;
            SelectedOuterColor = initialOuter;
            SelectedPresetKey = "custom";
            ResultScope = ColorApplyScope.Cancelled;

            Resources.MergedDictionaries.Add(UiHelpers.GetSharedStyles());

            Title = "自定义纸张 RGB 颜色（内框与外框）";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = owner != null && owner.IsVisible
                ? WindowStartupLocation.CenterOwner
                : WindowStartupLocation.CenterScreen;
            if (owner != null && owner.IsVisible)
                Owner = owner;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = _dialogUiPalette.BodyBrush;
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            Icon = UiHelpers.LoadWindowIcon();

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            BuildLayout();
            SelectTargetChannel(false);
        }

        private void BuildLayout()
        {
            Border outer = new Border();
            outer.Background = _dialogUiPalette.BodyBrush;
            outer.BorderBrush = _dialogUiPalette.BorderBrush;
            outer.BorderThickness = new Thickness(1);

            StackPanel root = new StackPanel();

            // 1. Header Bar
            Border header = new Border();
            header.Background = _dialogUiPalette.HeaderBrush;
            header.BorderBrush = _dialogUiPalette.BorderBrush;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(16, 10, 12, 10);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid hGrid = new Grid();
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock hTitle = new TextBlock();
            hTitle.Text = "纸张配色 · 自定义内框与外框 RGB 颜色";
            hTitle.FontSize = 14.5;
            hTitle.FontWeight = FontWeights.Bold;
            hTitle.Foreground = _dialogUiPalette.PrimaryInkBrush;
            hTitle.VerticalAlignment = VerticalAlignment.Center;
            hGrid.Children.Add(hTitle);

            Border closeBtn = UiHelpers.CreateFlatIconButton("✕", "关闭", _dialogUiPalette, false, 13, new Thickness(8, 3, 8, 3), delegate
            {
                ResultScope = ColorApplyScope.Cancelled;
                Close();
            });
            Grid.SetColumn(closeBtn, 1);
            hGrid.Children.Add(closeBtn);
            header.Child = hGrid;
            root.Children.Add(header);

            StackPanel body = new StackPanel();
            body.Margin = new Thickness(18, 14, 18, 16);

            // 2. Recommended Presets Row
            TextBlock presetLbl = new TextBlock();
            presetLbl.Text = "推荐米白系预设（点击可一键载入）：";
            presetLbl.FontSize = 12.5;
            presetLbl.Foreground = _dialogUiPalette.MutedInkBrush;
            presetLbl.Margin = new Thickness(0, 0, 0, 6);
            body.Children.Add(presetLbl);

            WrapPanel presetRow = new WrapPanel();
            presetRow.Margin = new Thickness(0, 0, 0, 12);
            for (int i = 0; i < ThemeManager.All.Count; i++)
            {
                PaperPalette p = ThemeManager.All[i];
                presetRow.Children.Add(BuildPresetChip(p));
            }
            body.Children.Add(presetRow);

            // 3. Target Selector: Inner Box vs Outer Frame
            Grid targetGrid = new Grid();
            targetGrid.Margin = new Thickness(0, 0, 0, 12);
            targetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            targetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            targetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _innerTargetCard = BuildTargetCard(
                "正在调整：内框颜色（写字底色）",
                out _innerSwatchBox,
                out _innerHexLabel,
                delegate { SelectTargetChannel(false); });
            Grid.SetColumn(_innerTargetCard, 0);
            targetGrid.Children.Add(_innerTargetCard);

            _outerTargetCard = BuildTargetCard(
                "正在调整：外框颜色（顶栏与外框）",
                out _outerSwatchBox,
                out _outerHexLabel,
                delegate { SelectTargetChannel(true); });
            Grid.SetColumn(_outerTargetCard, 2);
            targetGrid.Children.Add(_outerTargetCard);

            body.Children.Add(targetGrid);

            // 4. 30 RGB Color Swatch Blocks
            TextBlock swatchLbl = new TextBlock();
            swatchLbl.Text = "快捷 RGB 色块（点击直接上色）：";
            swatchLbl.FontSize = 12.5;
            swatchLbl.Foreground = _dialogUiPalette.MutedInkBrush;
            swatchLbl.Margin = new Thickness(0, 0, 0, 6);
            body.Children.Add(swatchLbl);

            WrapPanel blockGrid = new WrapPanel();
            blockGrid.Margin = new Thickness(0, 0, 0, 14);
            for (int i = 0; i < SwatchHexGrid.Length; i++)
            {
                string hex = SwatchHexGrid[i];
                Color c = ThemeManager.ParseHexOrDefault(hex, Colors.White);
                Border blk = new Border();
                blk.Width = 46;
                blk.Height = 22;
                blk.Margin = new Thickness(0, 0, 6, 6);
                blk.CornerRadius = new CornerRadius(4);
                blk.Background = new SolidColorBrush(c);
                blk.BorderBrush = new SolidColorBrush(ThemeManager.ShiftBrightness(c, -30));
                blk.BorderThickness = new Thickness(1);
                blk.Cursor = Cursors.Hand;
                blk.ToolTip = hex;
                Color captured = c;
                blk.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SelectedPresetKey = "custom";
                    SetActiveChannelColor(captured, true);
                };
                blockGrid.Children.Add(blk);
            }
            body.Children.Add(blockGrid);

            // 5. Free 2D RGB Picker + RGB Sliders + Live Preview
            Grid customRow = new Grid();
            customRow.Margin = new Thickness(0, 0, 0, 14);
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

            // 5A. 2D Color Field + Hue Rainbow Strip
            StackPanel pickerCol = new StackPanel();

            Border svBorder = new Border();
            svBorder.BorderBrush = _dialogUiPalette.BorderBrush;
            svBorder.BorderThickness = new Thickness(1);
            svBorder.Width = SvWidth + 2;
            svBorder.Height = SvHeight + 2;

            Grid svGrid = new Grid();
            svGrid.Width = SvWidth;
            svGrid.Height = SvHeight;
            svGrid.ClipToBounds = true;
            svGrid.Cursor = Cursors.Cross;

            _svBitmap = new WriteableBitmap(SvWidth, SvHeight, 96, 96, PixelFormats.Bgra32, null);
            Image svImg = new Image { Source = _svBitmap, Width = SvWidth, Height = SvHeight, Stretch = Stretch.Fill };
            svGrid.Children.Add(svImg);

            _svOverlayCanvas = new Canvas { Width = SvWidth, Height = SvHeight };
            _svCursor = new Ellipse
            {
                Width = 12,
                Height = 12,
                Stroke = Brushes.White,
                StrokeThickness = 2,
                Fill = Brushes.Transparent,
                IsHitTestVisible = false
            };
            _svOverlayCanvas.Children.Add(_svCursor);
            svGrid.Children.Add(_svOverlayCanvas);

            svGrid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _draggingSv = true;
                svGrid.CaptureMouse();
                PickFromSvPoint(e.GetPosition(svGrid));
            };
            svGrid.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingSv)
                    PickFromSvPoint(e.GetPosition(svGrid));
            };
            svGrid.MouseLeftButtonUp += delegate
            {
                if (_draggingSv)
                {
                    _draggingSv = false;
                    svGrid.ReleaseMouseCapture();
                }
            };

            svBorder.Child = svGrid;
            pickerCol.Children.Add(svBorder);

            // Hue Bar
            Border hueBorder = new Border();
            hueBorder.Margin = new Thickness(0, 8, 0, 0);
            hueBorder.BorderBrush = _dialogUiPalette.BorderBrush;
            hueBorder.BorderThickness = new Thickness(1);
            hueBorder.Width = HueWidth + 2;
            hueBorder.Height = HueHeight + 2;

            Grid hueGrid = new Grid { Width = HueWidth, Height = HueHeight, ClipToBounds = true, Cursor = Cursors.Hand };
            _hueBitmap = new WriteableBitmap(HueWidth, HueHeight, 96, 96, PixelFormats.Bgra32, null);
            RenderHueBitmap();
            Image hueImg = new Image { Source = _hueBitmap, Width = HueWidth, Height = HueHeight, Stretch = Stretch.Fill };
            hueGrid.Children.Add(hueImg);

            _hueOverlayCanvas = new Canvas { Width = HueWidth, Height = HueHeight };
            _hueCursor = new Border
            {
                Width = 6,
                Height = HueHeight,
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(2, 1, 2, 1),
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };
            _hueOverlayCanvas.Children.Add(_hueCursor);
            hueGrid.Children.Add(_hueOverlayCanvas);

            hueGrid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _draggingHue = true;
                hueGrid.CaptureMouse();
                PickFromHuePoint(e.GetPosition(hueGrid));
            };
            hueGrid.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingHue)
                    PickFromHuePoint(e.GetPosition(hueGrid));
            };
            hueGrid.MouseLeftButtonUp += delegate
            {
                if (_draggingHue)
                {
                    _draggingHue = false;
                    hueGrid.ReleaseMouseCapture();
                }
            };

            hueBorder.Child = hueGrid;
            pickerCol.Children.Add(hueBorder);

            Grid.SetColumn(pickerCol, 0);
            customRow.Children.Add(pickerCol);

            // 5B. R / G / B Sliders & Hex Input
            StackPanel rgbCol = new StackPanel();
            rgbCol.VerticalAlignment = VerticalAlignment.Center;

            rgbCol.Children.Add(BuildRgbSliderRow("R 红", out _sliderR, out _boxR));
            rgbCol.Children.Add(BuildRgbSliderRow("G 绿", out _sliderG, out _boxG));
            rgbCol.Children.Add(BuildRgbSliderRow("B 蓝", out _sliderB, out _boxB));

            Grid hexRow = new Grid();
            hexRow.Margin = new Thickness(0, 6, 0, 0);
            hexRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            hexRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock hexLbl = new TextBlock
            {
                Text = "HEX",
                FontSize = 12,
                Foreground = _dialogUiPalette.MutedInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(hexLbl, 0);
            hexRow.Children.Add(hexLbl);

            Border hexBoxBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = _dialogUiPalette.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 3, 6, 3)
            };
            _boxHex = new TextBox
            {
                FontSize = 12.5,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                MaxLength = 7
            };
            _boxHex.TextChanged += delegate
            {
                if (_suppressInputs) return;
                Color parsed;
                if (ThemeManager.TryParseHex(_boxHex.Text, out parsed))
                {
                    SelectedPresetKey = "custom";
                    SetActiveChannelColor(parsed, false);
                }
            };
            hexBoxBorder.Child = _boxHex;
            Grid.SetColumn(hexBoxBorder, 1);
            hexRow.Children.Add(hexBoxBorder);

            rgbCol.Children.Add(hexRow);
            Grid.SetColumn(rgbCol, 2);
            customRow.Children.Add(rgbCol);

            // 5C. Live Nested Preview Mini Sticky Note
            StackPanel previewCol = new StackPanel();
            TextBlock pvTitle = new TextBlock
            {
                Text = "内外框实时预览：",
                FontSize = 12,
                Foreground = _dialogUiPalette.MutedInkBrush,
                Margin = new Thickness(0, 0, 0, 6)
            };
            previewCol.Children.Add(pvTitle);

            _previewOuterFrame = new Border
            {
                Height = 128,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 0, 5, 0)
            };

            Grid pvGrid = new Grid();
            pvGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
            pvGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            pvGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });

            Grid pvHeader = new Grid();
            _previewHeaderTitle = new TextBlock
            {
                Text = "＋ [便签]",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0)
            };
            _previewHeaderBtns = new TextBlock
            {
                Text = "待办 ✕",
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 2, 0)
            };
            pvHeader.Children.Add(_previewHeaderTitle);
            pvHeader.Children.Add(_previewHeaderBtns);
            Grid.SetRow(pvHeader, 0);
            pvGrid.Children.Add(pvHeader);

            _previewInnerBox = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 6, 7, 6)
            };
            _previewBodyText = new TextBlock
            {
                Text = "外框包裹内框\r\n写字清晰护眼",
                FontSize = 11.5,
                LineHeight = 17,
                TextWrapping = TextWrapping.Wrap
            };
            _previewInnerBox.Child = _previewBodyText;
            Grid.SetRow(_previewInnerBox, 1);
            pvGrid.Children.Add(_previewInnerBox);

            _previewFooterText = new TextBlock
            {
                Text = "自动保存 · 预览",
                FontSize = 9.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0)
            };
            Grid.SetRow(_previewFooterText, 2);
            pvGrid.Children.Add(_previewFooterText);

            _previewOuterFrame.Child = pvGrid;
            previewCol.Children.Add(_previewOuterFrame);

            Grid.SetColumn(previewCol, 4);
            customRow.Children.Add(previewCol);

            body.Children.Add(customRow);

            // 6. Action Buttons Footer
            Grid actionRow = new Grid();
            actionRow.Margin = new Thickness(0, 4, 0, 0);
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border resetBtn = UiHelpers.CreateActionButton("恢复经典米白", _dialogUiPalette, false, delegate
            {
                PaperPalette def = ThemeManager.Get("cream");
                SelectedPresetKey = "cream";
                SelectedInnerColor = def.BodyBg;
                SelectedOuterColor = def.HeaderBg;
                SyncChannelToControls();
                RefreshPreview();
            });
            Grid.SetColumn(resetBtn, 0);
            actionRow.Children.Add(resetBtn);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal };

            Border cancelBtn = UiHelpers.CreateActionButton("取消", _dialogUiPalette, false, delegate
            {
                ResultScope = ColorApplyScope.Cancelled;
                Close();
            });
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            rightBtns.Children.Add(cancelBtn);

            Border allBtn = UiHelpers.CreateActionButton(
                _hasSingleNoteTarget ? "应用到全部并设为默认" : "应用到全部便签并设为默认",
                _dialogUiPalette,
                !_hasSingleNoteTarget,
                delegate
                {
                    ResultScope = ColorApplyScope.AllNotesAndDefault;
                    Close();
                });
            allBtn.Margin = new Thickness(0, 0, _hasSingleNoteTarget ? 8 : 0, 0);
            rightBtns.Children.Add(allBtn);

            if (_hasSingleNoteTarget)
            {
                Border singleBtn = UiHelpers.CreateActionButton("仅应用到当前便签", _dialogUiPalette, true, delegate
                {
                    ResultScope = ColorApplyScope.SingleNoteOnly;
                    Close();
                });
                rightBtns.Children.Add(singleBtn);
            }
            else
            {
                Border defOnlyBtn = UiHelpers.CreateActionButton("仅设为新建默认", _dialogUiPalette, false, delegate
                {
                    ResultScope = ColorApplyScope.DefaultOnly;
                    Close();
                });
                defOnlyBtn.Margin = new Thickness(8, 0, 0, 0);
                rightBtns.Children.Add(defOnlyBtn);
            }

            Grid.SetColumn(rightBtns, 2);
            actionRow.Children.Add(rightBtns);
            body.Children.Add(actionRow);

            root.Children.Add(body);
            outer.Child = root;
            Content = outer;
        }

        private UIElement BuildPresetChip(PaperPalette p)
        {
            Border chip = new Border();
            chip.CornerRadius = new CornerRadius(5);
            chip.BorderThickness = new Thickness(1);
            chip.BorderBrush = p.BorderBrush;
            chip.Background = p.BodyBrush;
            chip.Padding = new Thickness(8, 4, 10, 4);
            chip.Margin = new Thickness(0, 0, 8, 4);
            chip.Cursor = Cursors.Hand;

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            Border dual = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(3),
                Background = p.HeaderBrush,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 6, 0)
            };
            dual.Child = new Border { Background = p.BodyBrush, CornerRadius = new CornerRadius(1) };
            sp.Children.Add(dual);

            TextBlock tb = new TextBlock
            {
                Text = p.DisplayName.Replace("（默认）", ""),
                FontSize = 12,
                Foreground = p.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(tb);
            chip.Child = sp;

            PaperPalette captured = p;
            chip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                SelectedPresetKey = captured.Key;
                SelectedInnerColor = captured.BodyBg;
                SelectedOuterColor = captured.HeaderBg;
                SyncChannelToControls();
                RefreshPreview();
            };
            return chip;
        }

        private Border BuildTargetCard(string title, out Border swatchBox, out TextBlock hexLabel, Action onSelect)
        {
            Border card = new Border();
            card.CornerRadius = new CornerRadius(6);
            card.Padding = new Thickness(10, 8, 10, 8);
            card.Cursor = Cursors.Hand;
            card.BorderThickness = new Thickness(1.6);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            swatchBox = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(5),
                BorderBrush = new SolidColorBrush(Color.FromRgb(180, 170, 154)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(swatchBox, 0);
            g.Children.Add(swatchBox);

            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock t = new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _dialogUiPalette.PrimaryInkBrush
            };
            hexLabel = new TextBlock
            {
                FontSize = 11.5,
                Foreground = _dialogUiPalette.MutedInkBrush,
                Margin = new Thickness(0, 2, 0, 0)
            };
            sp.Children.Add(t);
            sp.Children.Add(hexLabel);
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);

            card.Child = g;
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onSelect != null) onSelect();
            };
            return card;
        }

        private UIElement BuildRgbSliderRow(string label, out Slider slider, out TextBox numBox)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 7);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = _dialogUiPalette.PrimaryInkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);
            row.Children.Add(lbl);

            Slider sl = new Slider
            {
                Minimum = 0,
                Maximum = 255,
                SmallChange = 1,
                LargeChange = 16,
                IsSnapToTickEnabled = true,
                TickFrequency = 1,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(sl, 1);
            row.Children.Add(sl);

            Border boxWrap = new Border
            {
                Background = Brushes.White,
                BorderBrush = _dialogUiPalette.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 2, 4, 2)
            };
            TextBox tb = new TextBox
            {
                FontSize = 12,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                TextAlignment = TextAlignment.Center,
                MaxLength = 3
            };
            boxWrap.Child = tb;
            Grid.SetColumn(boxWrap, 2);
            row.Children.Add(boxWrap);

            sl.ValueChanged += delegate
            {
                if (_suppressInputs) return;
                SelectedPresetKey = "custom";
                Color c = Color.FromRgb((byte)_sliderR.Value, (byte)_sliderG.Value, (byte)_sliderB.Value);
                SetActiveChannelColor(c, true);
            };

            tb.TextChanged += delegate
            {
                if (_suppressInputs) return;
                int v;
                if (int.TryParse(tb.Text, out v))
                {
                    if (v < 0) v = 0;
                    if (v > 255) v = 255;
                    SelectedPresetKey = "custom";
                    byte r = (tb == _boxR) ? (byte)v : (byte)_sliderR.Value;
                    byte g = (tb == _boxG) ? (byte)v : (byte)_sliderG.Value;
                    byte b = (tb == _boxB) ? (byte)v : (byte)_sliderB.Value;
                    SetActiveChannelColor(Color.FromRgb(r, g, b), true);
                }
            };

            slider = sl;
            numBox = tb;
            return row;
        }

        private void SelectTargetChannel(bool editOuter)
        {
            _editingOuter = editOuter;

            Brush activeBorder = _dialogUiPalette.AccentBrush;
            Brush activeBg = new SolidColorBrush(Color.FromArgb(26, _dialogUiPalette.AccentTone.R, _dialogUiPalette.AccentTone.G, _dialogUiPalette.AccentTone.B));
            Brush normalBorder = _dialogUiPalette.BorderBrush;
            Brush normalBg = new SolidColorBrush(Color.FromRgb(253, 251, 246));

            _innerTargetCard.BorderBrush = !_editingOuter ? activeBorder : normalBorder;
            _innerTargetCard.Background = !_editingOuter ? activeBg : normalBg;

            _outerTargetCard.BorderBrush = _editingOuter ? activeBorder : normalBorder;
            _outerTargetCard.Background = _editingOuter ? activeBg : normalBg;

            SyncChannelToControls();
            RefreshPreview();
        }

        private Color GetActiveChannelColor()
        {
            return _editingOuter ? SelectedOuterColor : SelectedInnerColor;
        }

        private void SetActiveChannelColor(Color c, bool updateHexBox)
        {
            if (_editingOuter)
                SelectedOuterColor = c;
            else
                SelectedInnerColor = c;

            RgbToHsv(c, out _hue, out _sat, out _val);
            RenderSvBitmap();
            UpdatePickerCursors();
            UpdateRgbControls(c, updateHexBox);
            RefreshPreview();
        }

        private void SyncChannelToControls()
        {
            Color c = GetActiveChannelColor();
            RgbToHsv(c, out _hue, out _sat, out _val);
            RenderSvBitmap();
            UpdatePickerCursors();
            UpdateRgbControls(c, true);
        }

        private void UpdateRgbControls(Color c, bool updateHex)
        {
            _suppressInputs = true;
            _sliderR.Value = c.R;
            _sliderG.Value = c.G;
            _sliderB.Value = c.B;
            _boxR.Text = c.R.ToString();
            _boxG.Text = c.G.ToString();
            _boxB.Text = c.B.ToString();
            if (updateHex)
                _boxHex.Text = ThemeManager.ToHex(c);
            _suppressInputs = false;
        }

        private void PickFromSvPoint(Point pt)
        {
            double s = Math.Max(0.0, Math.Min(1.0, pt.X / (SvWidth - 1.0)));
            double v = Math.Max(0.0, Math.Min(1.0, 1.0 - (pt.Y / (SvHeight - 1.0))));
            _sat = s;
            _val = v;
            SelectedPresetKey = "custom";
            Color c = HsvToRgb(_hue, _sat, _val);
            if (_editingOuter)
                SelectedOuterColor = c;
            else
                SelectedInnerColor = c;

            UpdatePickerCursors();
            UpdateRgbControls(c, true);
            RefreshPreview();
        }

        private void PickFromHuePoint(Point pt)
        {
            double h = Math.Max(0.0, Math.Min(359.9, (pt.X / (HueWidth - 1.0)) * 360.0));
            _hue = h;
            SelectedPresetKey = "custom";
            RenderSvBitmap();
            Color c = HsvToRgb(_hue, _sat, _val);
            if (_editingOuter)
                SelectedOuterColor = c;
            else
                SelectedInnerColor = c;

            UpdatePickerCursors();
            UpdateRgbControls(c, true);
            RefreshPreview();
        }

        private void UpdatePickerCursors()
        {
            double cx = _sat * (SvWidth - 1) - 6;
            double cy = (1.0 - _val) * (SvHeight - 1) - 6;
            Canvas.SetLeft(_svCursor, cx);
            Canvas.SetTop(_svCursor, cy);
            _svCursor.Stroke = (_val > 0.6 && _sat < 0.35) ? Brushes.DimGray : Brushes.White;

            double hx = (_hue / 360.0) * (HueWidth - 1) - 3;
            Canvas.SetLeft(_hueCursor, Math.Max(0, Math.Min(HueWidth - 6, hx)));
            Canvas.SetTop(_hueCursor, 0);
        }

        private void RefreshPreview()
        {
            _innerSwatchBox.Background = new SolidColorBrush(SelectedInnerColor);
            _innerHexLabel.Text = string.Format("RGB({0}, {1}, {2})  {3}",
                SelectedInnerColor.R, SelectedInnerColor.G, SelectedInnerColor.B, ThemeManager.ToHex(SelectedInnerColor));

            _outerSwatchBox.Background = new SolidColorBrush(SelectedOuterColor);
            _outerHexLabel.Text = string.Format("RGB({0}, {1}, {2})  {3}",
                SelectedOuterColor.R, SelectedOuterColor.G, SelectedOuterColor.B, ThemeManager.ToHex(SelectedOuterColor));

            PaperPalette previewPal = ThemeManager.BuildCustomPalette(SelectedInnerColor, SelectedOuterColor);
            _previewOuterFrame.Background = previewPal.HeaderBrush;
            _previewOuterFrame.BorderBrush = previewPal.BorderBrush;
            _previewHeaderTitle.Foreground = previewPal.HeaderInkBrush;
            _previewHeaderBtns.Foreground = previewPal.HeaderMutedBrush;

            _previewInnerBox.Background = previewPal.BodyBrush;
            _previewInnerBox.BorderBrush = previewPal.InnerBorderBrush;
            _previewBodyText.Foreground = previewPal.PrimaryInkBrush;
            _previewFooterText.Foreground = previewPal.HeaderMutedBrush;
        }

        private void RenderHueBitmap()
        {
            int[] pixels = new int[HueWidth * HueHeight];
            for (int x = 0; x < HueWidth; x++)
            {
                double h = (x / (double)(HueWidth - 1)) * 360.0;
                Color c = HsvToRgb(h, 1.0, 1.0);
                int bgra = (255 << 24) | (c.R << 16) | (c.G << 8) | c.B;
                for (int y = 0; y < HueHeight; y++)
                {
                    pixels[y * HueWidth + x] = bgra;
                }
            }
            _hueBitmap.WritePixels(new Int32Rect(0, 0, HueWidth, HueHeight), pixels, HueWidth * 4, 0);
        }

        private void RenderSvBitmap()
        {
            int[] pixels = new int[SvWidth * SvHeight];
            for (int y = 0; y < SvHeight; y++)
            {
                double v = 1.0 - (y / (double)(SvHeight - 1));
                for (int x = 0; x < SvWidth; x++)
                {
                    double s = x / (double)(SvWidth - 1);
                    Color c = HsvToRgb(_hue, s, v);
                    pixels[y * SvWidth + x] = (255 << 24) | (c.R << 16) | (c.G << 8) | c.B;
                }
            }
            _svBitmap.WritePixels(new Int32Rect(0, 0, SvWidth, SvHeight), pixels, SvWidth * 4, 0);
        }

        private static Color HsvToRgb(double h, double s, double v)
        {
            if (s <= 0.0001)
            {
                byte gray = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255.0)));
                return Color.FromRgb(gray, gray, gray);
            }

            if (h >= 360.0) h = 0.0;
            double sector = h / 60.0;
            int i = (int)Math.Floor(sector);
            double f = sector - i;
            double p = v * (1.0 - s);
            double q = v * (1.0 - s * f);
            double t = v * (1.0 - s * (1.0 - f));

            double r, g, b;
            switch (i % 6)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }

            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, (int)Math.Round(r * 255.0))),
                (byte)Math.Max(0, Math.Min(255, (int)Math.Round(g * 255.0))),
                (byte)Math.Max(0, Math.Min(255, (int)Math.Round(b * 255.0))));
        }

        private static void RgbToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0;
            double g = c.G / 255.0;
            double b = c.B / 255.0;

            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            v = max;
            s = (max <= 0.0001) ? 0.0 : (delta / max);

            if (delta <= 0.0001)
            {
                h = 0.0;
            }
            else if (max == r)
            {
                h = 60.0 * (((g - b) / delta) % 6.0);
            }
            else if (max == g)
            {
                h = 60.0 * (((b - r) / delta) + 2.0);
            }
            else
            {
                h = 60.0 * (((r - g) / delta) + 4.0);
            }

            if (h < 0) h += 360.0;
        }
    }
}
