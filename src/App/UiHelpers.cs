using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MeiBaiNotes
{
    public static class UiHelpers
    {
        private static ResourceDictionary _sharedStyles;

        public static ResourceDictionary GetSharedStyles()
        {
            if (_sharedStyles != null)
                return _sharedStyles;

            string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style x:Key='ScrollThumbStyle' TargetType='{x:Type Thumb}'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Border Background='#CFC4B0' CornerRadius='3' Margin='1,0,1,0' Opacity='0.75'/>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type ScrollBar}'>
        <Setter Property='Width' Value='8'/>
        <Setter Property='MinWidth' Value='8'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ScrollBar}'>
                    <Grid Background='Transparent' Width='8'>
                        <Track x:Name='PART_Track' IsDirectionReversed='true'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
                            </Track.DecreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb Style='{StaticResource ScrollThumbStyle}'/>
                            </Track.Thumb>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
                            </Track.IncreaseRepeatButton>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type ToolTip}'>
        <Setter Property='Background' Value='#3A342D'/>
        <Setter Property='Foreground' Value='#FAF6EE'/>
        <Setter Property='BorderBrush' Value='#574E44'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='8,4'/>
        <Setter Property='FontSize' Value='12'/>
    </Style>
    <Style TargetType='{x:Type ContextMenu}'>
        <Setter Property='Background' Value='#FAF6EE'/>
        <Setter Property='Foreground' Value='#2D2924'/>
        <Setter Property='BorderBrush' Value='#D4C9B6'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='2'/>
        <Setter Property='FontSize' Value='13'/>
    </Style>
</ResourceDictionary>";

            _sharedStyles = (ResourceDictionary)XamlReader.Parse(xaml);
            return _sharedStyles;
        }

        public static ImageSource LoadWindowIcon()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MeiBaiNotes.app.ico");
                if (s != null)
                {
                    return BitmapFrame.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                }
            }
            catch { }
            return null;
        }

        public static System.Drawing.Icon LoadTrayIcon()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MeiBaiNotes.app.ico");
                if (s != null)
                {
                    return new System.Drawing.Icon(s, new System.Drawing.Size(32, 32));
                }
                string loc = Assembly.GetExecutingAssembly().Location;
                return System.Drawing.Icon.ExtractAssociatedIcon(loc);
            }
            catch
            {
                return System.Drawing.SystemIcons.Application;
            }
        }

        public static Border CreateFlatIconButton(
            string label,
            string tooltip,
            PaperPalette palette,
            bool isActive,
            double fontSize,
            Thickness padding,
            Action onClick)
        {
            Border box = new Border();
            box.CornerRadius = new CornerRadius(5);
            box.Padding = padding;
            box.Margin = new Thickness(1, 0, 1, 0);
            box.Cursor = Cursors.Hand;
            box.ToolTip = tooltip;
            box.VerticalAlignment = VerticalAlignment.Center;

            TextBlock tb = new TextBlock();
            tb.Text = label;
            tb.FontSize = fontSize;
            tb.FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            tb.VerticalAlignment = VerticalAlignment.Center;
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            box.Child = tb;

            ApplyFlatButtonVisual(box, tb, palette, isActive, false);

            box.MouseEnter += delegate
            {
                bool activeNow = box.Tag is bool && (bool)box.Tag;
                ApplyFlatButtonVisual(box, tb, palette, activeNow, true);
            };
            box.MouseLeave += delegate
            {
                bool activeNow = box.Tag is bool && (bool)box.Tag;
                ApplyFlatButtonVisual(box, tb, palette, activeNow, false);
            };
            box.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null)
                    onClick();
            };

            box.Tag = isActive;
            return box;
        }

        public static void SetFlatButtonState(Border box, PaperPalette palette, bool isActive, string newLabel)
        {
            if (box == null)
                return;
            box.Tag = isActive;
            TextBlock tb = box.Child as TextBlock;
            if (tb != null && newLabel != null)
                tb.Text = newLabel;
            ApplyFlatButtonVisual(box, tb, palette, isActive, box.IsMouseOver);
        }

        private static void ApplyFlatButtonVisual(Border box, TextBlock tb, PaperPalette palette, bool isActive, bool isHover)
        {
            if (isActive)
            {
                box.Background = new SolidColorBrush(Color.FromArgb(42, palette.AccentTone.R, palette.AccentTone.G, palette.AccentTone.B));
                box.BorderBrush = new SolidColorBrush(Color.FromArgb(110, palette.AccentTone.R, palette.AccentTone.G, palette.AccentTone.B));
                box.BorderThickness = new Thickness(1);
                if (tb != null)
                {
                    tb.Foreground = palette.PrimaryInkBrush;
                    tb.FontWeight = FontWeights.SemiBold;
                }
            }
            else
            {
                box.Background = isHover ? palette.HoverBrush : Brushes.Transparent;
                box.BorderBrush = Brushes.Transparent;
                box.BorderThickness = new Thickness(1);
                if (tb != null)
                {
                    tb.Foreground = isHover ? palette.PrimaryInkBrush : new SolidColorBrush(Color.FromRgb(98, 90, 78));
                    tb.FontWeight = FontWeights.Normal;
                }
            }
        }

        public static Border CreateActionButton(string text, PaperPalette palette, bool primary, Action onClick)
        {
            Border btn = new Border();
            btn.CornerRadius = new CornerRadius(6);
            btn.Padding = new Thickness(14, 7, 14, 7);
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(1);

            Color normalBg = primary
                ? palette.AccentTone
                : Color.FromRgb(243, 237, 225);
            Color hoverBg = primary
                ? Color.FromRgb(
                    (byte)Math.Max(0, palette.AccentTone.R - 14),
                    (byte)Math.Max(0, palette.AccentTone.G - 14),
                    (byte)Math.Max(0, palette.AccentTone.B - 14))
                : palette.HoverBg;

            btn.Background = new SolidColorBrush(normalBg);
            btn.BorderBrush = primary
                ? new SolidColorBrush(normalBg)
                : palette.BorderBrush;

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 13;
            tb.FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            tb.FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal;
            tb.Foreground = primary
                ? new SolidColorBrush(Color.FromRgb(253, 251, 247))
                : palette.PrimaryInkBrush;
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.VerticalAlignment = VerticalAlignment.Center;
            btn.Child = tb;

            btn.MouseEnter += delegate { btn.Background = new SolidColorBrush(hoverBg); };
            btn.MouseLeave += delegate { btn.Background = new SolidColorBrush(normalBg); };
            btn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null)
                    onClick();
            };
            return btn;
        }

        public static Border CreateCreamCheckbox(bool isChecked, PaperPalette palette, bool isEnabled, Action<bool> onToggle)
        {
            Border outer = new Border();
            outer.Width = 18;
            outer.Height = 18;
            outer.CornerRadius = new CornerRadius(4);
            outer.BorderThickness = new Thickness(1.4);
            outer.Cursor = isEnabled ? Cursors.Hand : Cursors.Arrow;
            outer.VerticalAlignment = VerticalAlignment.Top;
            outer.Margin = new Thickness(0, 3, 8, 0);

            System.Windows.Shapes.Path checkMark = new System.Windows.Shapes.Path();
            checkMark.Data = Geometry.Parse("M 3.5,9.2 L 7.2,12.8 L 14.2,5.0");
            checkMark.Stroke = new SolidColorBrush(Color.FromRgb(252, 250, 245));
            checkMark.StrokeThickness = 2.0;
            checkMark.StrokeStartLineCap = PenLineCap.Round;
            checkMark.StrokeEndLineCap = PenLineCap.Round;
            checkMark.StrokeLineJoin = PenLineJoin.Round;
            outer.Child = checkMark;

            Action<bool> render = delegate(bool state)
            {
                outer.Tag = state;
                if (state)
                {
                    outer.Background = palette.AccentBrush;
                    outer.BorderBrush = palette.AccentBrush;
                    checkMark.Visibility = Visibility.Visible;
                }
                else
                {
                    outer.Background = new SolidColorBrush(Color.FromRgb(254, 252, 247));
                    outer.BorderBrush = new SolidColorBrush(Color.FromRgb(182, 170, 150));
                    checkMark.Visibility = Visibility.Hidden;
                }
            };

            render(isChecked);

            if (isEnabled)
            {
                outer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    bool next = !(outer.Tag is bool && (bool)outer.Tag);
                    render(next);
                    if (onToggle != null)
                        onToggle(next);
                };
            }

            return outer;
        }
    }
}
