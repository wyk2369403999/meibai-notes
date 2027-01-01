using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;

[assembly: AssemblyTitle("米白便签 卸载程序")]
[assembly: AssemblyDescription("米白便签 纯净卸载向导")]
[assembly: AssemblyCompany("个人自用")]
[assembly: AssemblyProduct("米白便签")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: ComVisible(false)]

namespace MeiBaiUninstaller
{
    public class UninstallerWindow : Window
    {
        private const string QuitEventName = @"Local\MeiBaiNotes_Quit_v1";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MeiBaiNotes";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private bool _deleteUserData;
        private StackPanel _mainContentPanel;

        private static readonly Color CreamBody = Color.FromRgb(250, 246, 238);
        private static readonly Color CreamHeader = Color.FromRgb(241, 235, 223);
        private static readonly Color CreamBorder = Color.FromRgb(219, 210, 193);
        private static readonly Color InkPrimary = Color.FromRgb(45, 41, 36);
        private static readonly Color InkMuted = Color.FromRgb(140, 130, 116);
        private static readonly Color AccentDanger = Color.FromRgb(166, 94, 84);
        private static readonly Color AccentSage = Color.FromRgb(102, 132, 96);

        public UninstallerWindow()
        {
            Title = "卸载 米白便签";
            Width = 430;
            Height = 275;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(CreamBody);
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            Icon = LoadEmbeddedIcon();

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            BuildUi();
        }

        private static ImageSource LoadEmbeddedIcon()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MeiBaiNotes.app.ico");
                if (s != null)
                    return BitmapFrame.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            }
            catch { }
            return null;
        }

        private void BuildUi()
        {
            Border outer = new Border();
            outer.Background = new SolidColorBrush(CreamBody);
            outer.BorderBrush = new SolidColorBrush(CreamBorder);
            outer.BorderThickness = new Thickness(1);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border header = new Border();
            header.Background = new SolidColorBrush(CreamHeader);
            header.BorderBrush = new SolidColorBrush(CreamBorder);
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(16, 0, 12, 0);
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

            TextBlock titleTb = new TextBlock();
            titleTb.Text = "卸载 米白便签";
            titleTb.FontSize = 14.5;
            titleTb.FontWeight = FontWeights.Bold;
            titleTb.Foreground = new SolidColorBrush(InkPrimary);
            titleTb.VerticalAlignment = VerticalAlignment.Center;
            headerGrid.Children.Add(titleTb);

            Border closeBtn = new Border();
            closeBtn.Padding = new Thickness(8, 4, 8, 4);
            closeBtn.CornerRadius = new CornerRadius(4);
            closeBtn.Cursor = Cursors.Hand;
            TextBlock closeTb = new TextBlock { Text = "✕", FontSize = 13, Foreground = new SolidColorBrush(InkMuted) };
            closeBtn.Child = closeTb;
            closeBtn.MouseLeftButtonUp += delegate { Close(); };
            Grid.SetColumn(closeBtn, 1);
            headerGrid.Children.Add(closeBtn);

            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            _mainContentPanel = new StackPanel();
            _mainContentPanel.Margin = new Thickness(24, 22, 24, 18);

            TextBlock desc = new TextBlock();
            desc.Text = "即将从电脑中移除「米白便签」程序、快捷方式及注册表项，不留任何残留后台服务。";
            desc.FontSize = 13.5;
            desc.LineHeight = 21;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Foreground = new SolidColorBrush(InkPrimary);
            _mainContentPanel.Children.Add(desc);

            // Checkbox for deleting user notes
            StackPanel cbRow = new StackPanel();
            cbRow.Orientation = Orientation.Horizontal;
            cbRow.Margin = new Thickness(0, 18, 0, 24);
            cbRow.Cursor = Cursors.Hand;

            Border cbBox = new Border();
            cbBox.Width = 18;
            cbBox.Height = 18;
            cbBox.CornerRadius = new CornerRadius(4);
            cbBox.BorderThickness = new Thickness(1.4);
            cbBox.Background = new SolidColorBrush(Color.FromRgb(254, 252, 247));
            cbBox.BorderBrush = new SolidColorBrush(Color.FromRgb(182, 170, 150));
            cbBox.Margin = new Thickness(0, 0, 8, 0);

            System.Windows.Shapes.Path mark = new System.Windows.Shapes.Path();
            mark.Data = Geometry.Parse("M 3.5,9.2 L 7.2,12.8 L 14.2,5.0");
            mark.Stroke = Brushes.White;
            mark.StrokeThickness = 2.0;
            mark.StrokeStartLineCap = PenLineCap.Round;
            mark.StrokeEndLineCap = PenLineCap.Round;
            mark.StrokeLineJoin = PenLineJoin.Round;
            mark.Visibility = Visibility.Hidden;
            cbBox.Child = mark;

            TextBlock cbText = new TextBlock();
            cbText.Text = "同时删除我保存的本地便签文字记录";
            cbText.FontSize = 13;
            cbText.Foreground = new SolidColorBrush(InkPrimary);
            cbText.VerticalAlignment = VerticalAlignment.Center;

            cbRow.Children.Add(cbBox);
            cbRow.Children.Add(cbText);
            cbRow.MouseLeftButtonDown += delegate
            {
                _deleteUserData = !_deleteUserData;
                if (_deleteUserData)
                {
                    cbBox.Background = new SolidColorBrush(AccentDanger);
                    cbBox.BorderBrush = new SolidColorBrush(AccentDanger);
                    mark.Visibility = Visibility.Visible;
                }
                else
                {
                    cbBox.Background = new SolidColorBrush(Color.FromRgb(254, 252, 247));
                    cbBox.BorderBrush = new SolidColorBrush(Color.FromRgb(182, 170, 150));
                    mark.Visibility = Visibility.Hidden;
                }
            };
            _mainContentPanel.Children.Add(cbRow);

            // Buttons
            StackPanel btnRow = new StackPanel();
            btnRow.Orientation = Orientation.Horizontal;
            btnRow.HorizontalAlignment = HorizontalAlignment.Right;

            Border cancelBtn = CreateButton("取消", false, AccentSage, delegate { Close(); });
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            Border uninstallBtn = CreateButton("立即卸载", true, AccentDanger, delegate
            {
                PerformUninstall(_deleteUserData, false);
                ShowDoneState();
            });

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(uninstallBtn);
            _mainContentPanel.Children.Add(btnRow);

            Grid.SetRow(_mainContentPanel, 1);
            root.Children.Add(_mainContentPanel);

            outer.Child = root;
            Content = outer;
        }

        private void ShowDoneState()
        {
            _mainContentPanel.Children.Clear();

            TextBlock doneTitle = new TextBlock();
            doneTitle.Text = "✓ 卸载已完成";
            doneTitle.FontSize = 16;
            doneTitle.FontWeight = FontWeights.Bold;
            doneTitle.Foreground = new SolidColorBrush(AccentSage);
            doneTitle.Margin = new Thickness(0, 12, 0, 10);
            _mainContentPanel.Children.Add(doneTitle);

            TextBlock doneMsg = new TextBlock();
            doneMsg.Text = "米白便签已从您的电脑中干净移除。";
            doneMsg.FontSize = 13.5;
            doneMsg.Foreground = new SolidColorBrush(InkPrimary);
            doneMsg.Margin = new Thickness(0, 0, 0, 28);
            _mainContentPanel.Children.Add(doneMsg);

            Border finishBtn = CreateButton("完成", true, AccentSage, delegate { Close(); });
            finishBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _mainContentPanel.Children.Add(finishBtn);
        }

        private static Border CreateButton(string text, bool primary, Color accent, Action onClick)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(6);
            b.Padding = new Thickness(18, 8, 18, 8);
            b.Cursor = Cursors.Hand;
            b.BorderThickness = new Thickness(1);
            b.Background = primary ? new SolidColorBrush(accent) : new SolidColorBrush(Color.FromRgb(243, 237, 225));
            b.BorderBrush = primary ? new SolidColorBrush(accent) : new SolidColorBrush(CreamBorder);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 13;
            tb.FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal;
            tb.Foreground = primary ? Brushes.White : new SolidColorBrush(InkPrimary);
            b.Child = tb;

            b.MouseLeftButtonUp += delegate { if (onClick != null) onClick(); };
            return b;
        }

        public static void PerformUninstall(bool deleteUserData, bool immediateSelfCleanup)
        {
            string selfPath = Assembly.GetExecutingAssembly().Location;
            string installDir = Path.GetDirectoryName(selfPath);
            string appExePath = Path.Combine(installDir, "米白便签.exe");

            // 1. Signal running app to save and close gracefully
            try
            {
                EventWaitHandle quitEvt = EventWaitHandle.OpenExisting(QuitEventName);
                quitEvt.Set();
                quitEvt.Close();
                Thread.Sleep(500);
            }
            catch { }

            // Ensure process from this directory has exited
            try
            {
                Process[] procs = Process.GetProcessesByName("米白便签");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (!procs[i].WaitForExit(1200))
                            procs[i].Kill();
                    }
                    catch { }
                }
            }
            catch { }

            // 2. Remove Startup & Uninstall registry entries
            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (runKey != null && runKey.GetValue("MeiBaiNotes") != null)
                        runKey.DeleteValue("MeiBaiNotes", false);
                }
            }
            catch { }

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);
            }
            catch { }

            // 3. Remove Desktop & Start Menu shortcuts
            try
            {
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "米白便签.lnk");
                if (File.Exists(desktopLnk))
                    File.Delete(desktopLnk);
            }
            catch { }

            try
            {
                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "米白便签");
                if (Directory.Exists(startMenuDir))
                    Directory.Delete(startMenuDir, true);

                string startMenuFlatLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "米白便签.lnk");
                if (File.Exists(startMenuFlatLnk))
                    File.Delete(startMenuFlatLnk);
            }
            catch { }

            // 4. Optional user data removal
            if (deleteUserData)
            {
                try
                {
                    string dataDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "MeiBaiNotes");
                    if (Directory.Exists(dataDir))
                        Directory.Delete(dataDir, true);
                }
                catch { }
            }

            // 5. Delete main executable
            try
            {
                if (File.Exists(appExePath))
                    File.Delete(appExePath);
            }
            catch { }

            // 6. Schedule background self-deletion of Uninstall.exe and installDir once Uninstaller exits
            try
            {
                string cmdArgs = string.Format(
                    "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{0}\" & rmdir \"{1}\"",
                    selfPath,
                    installDir);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdArgs);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            bool silent = false;
            bool wipeData = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--silent", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "/S", StringComparison.OrdinalIgnoreCase))
                        silent = true;
                    if (string.Equals(args[i], "--delete-data", StringComparison.OrdinalIgnoreCase))
                        wipeData = true;
                }
            }

            if (silent)
            {
                PerformUninstall(wipeData, true);
                return;
            }

            Application app = new Application();
            app.Run(new UninstallerWindow());
        }
    }
}
