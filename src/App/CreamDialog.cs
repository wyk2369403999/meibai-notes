using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace MeiBaiNotes
{
    public class CreamDialog : Window
    {
        public bool Confirmed { get; private set; }

        private CreamDialog(string title, string message, string okText, string cancelText, bool showCancel)
        {
            PaperPalette palette = ThemeManager.Get("cream");
            Title = title;
            Width = 360;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = palette.BodyBrush;
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            Icon = UiHelpers.LoadWindowIcon();

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            Border outer = new Border();
            outer.Background = palette.BodyBrush;
            outer.BorderBrush = palette.BorderBrush;
            outer.BorderThickness = new Thickness(1);

            StackPanel root = new StackPanel();

            // Header
            Border header = new Border();
            header.Background = palette.HeaderBrush;
            header.Padding = new Thickness(16, 10, 16, 10);
            header.BorderBrush = palette.BorderBrush;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };

            TextBlock titleTb = new TextBlock();
            titleTb.Text = title;
            titleTb.FontSize = 14;
            titleTb.FontWeight = FontWeights.SemiBold;
            titleTb.Foreground = palette.PrimaryInkBrush;
            header.Child = titleTb;
            root.Children.Add(header);

            // Body
            TextBlock msgTb = new TextBlock();
            msgTb.Text = message;
            msgTb.FontSize = 13.5;
            msgTb.Foreground = palette.PrimaryInkBrush;
            msgTb.TextWrapping = TextWrapping.Wrap;
            msgTb.LineHeight = 21;
            msgTb.Margin = new Thickness(18, 18, 18, 18);
            root.Children.Add(msgTb);

            // Buttons
            StackPanel btnRow = new StackPanel();
            btnRow.Orientation = Orientation.Horizontal;
            btnRow.HorizontalAlignment = HorizontalAlignment.Right;
            btnRow.Margin = new Thickness(16, 0, 16, 14);

            if (showCancel)
            {
                Border cancelBtn = UiHelpers.CreateActionButton(cancelText ?? "取消", palette, false, delegate
                {
                    Confirmed = false;
                    Close();
                });
                cancelBtn.Margin = new Thickness(0, 0, 10, 0);
                btnRow.Children.Add(cancelBtn);
            }

            Border okBtn = UiHelpers.CreateActionButton(okText ?? "确定", palette, true, delegate
            {
                Confirmed = true;
                Close();
            });
            btnRow.Children.Add(okBtn);

            root.Children.Add(btnRow);
            outer.Child = root;
            Content = outer;

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Confirmed = false;
                    Close();
                }
                else if (e.Key == Key.Enter)
                {
                    Confirmed = true;
                    Close();
                }
            };
        }

        public static bool Confirm(Window owner, string title, string message, string okText, string cancelText)
        {
            CreamDialog dlg = new CreamDialog(title, message, okText, cancelText, true);
            if (owner != null && owner.IsVisible)
            {
                dlg.Owner = owner;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            dlg.ShowDialog();
            return dlg.Confirmed;
        }

        public static void Info(Window owner, string title, string message)
        {
            CreamDialog dlg = new CreamDialog(title, message, "知道了", null, false);
            if (owner != null && owner.IsVisible)
            {
                dlg.Owner = owner;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            dlg.ShowDialog();
        }
    }
}
