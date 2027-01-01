using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
using WinForms = System.Windows.Forms;

[assembly: AssemblyTitle("米白便签 安装程序")]
[assembly: AssemblyDescription("米白便签 Windows 纯净安装包（免登录·无捆绑）")]
[assembly: AssemblyCompany("个人自用")]
[assembly: AssemblyProduct("米白便签")]
[assembly: AssemblyCopyright("Copyright © 2027 个人自用")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: ComVisible(false)]

namespace MeiBaiInstaller
{
    public class InstallerWindow : Window
    {
        private const string QuitEventName = @"Local\MeiBaiNotes_Quit_v1";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MeiBaiNotes";

        private static readonly Color CreamBody = Color.FromRgb(250, 246, 238);
        private static readonly Color CreamHeader = Color.FromRgb(241, 235, 223);
        private static readonly Color CreamCard = Color.FromRgb(253, 251, 246);
        private static readonly Color CreamBorder = Color.FromRgb(219, 210, 193);
        private static readonly Color InkPrimary = Color.FromRgb(45, 41, 36);
        private static readonly Color InkMuted = Color.FromRgb(138, 128, 114);
        private static readonly Color AccentSage = Color.FromRgb(98, 132, 94);
        private static readonly Color AccentSageHover = Color.FromRgb(84, 116, 80);

        private TextBox _pathBox;
        private bool _optDesktopShortcut = true;
        private bool _optStartMenuShortcut = true;
        private bool _optLaunchNow = true;
        private Grid _bodyRoot;
        private TextBlock _errorLabel;

        public InstallerWindow()
        {
            Title = "安装 米白便签 v1.1";
            Width = 490;
            Height = 365;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(CreamBody);
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
            Icon = LoadEmbeddedIcon("MeiBaiInstaller.setup.ico");

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            WindowChrome.SetWindowChrome(this, chrome);

            BuildUi();
        }

        private static ImageSource LoadEmbeddedIcon(string resName)
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
                if (s != null)
                    return BitmapFrame.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            }
            catch { }
            return null;
        }

        public static string GetDefaultInstallDirectory()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegPath, false))
                {
                    if (key != null)
                    {
                        object existing = key.GetValue("InstallLocation");
                        if (existing != null && !string.IsNullOrWhiteSpace(existing.ToString()))
                            return existing.ToString().Trim();
                    }
                }
            }
            catch { }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(localAppData, "Programs", "MeiBaiNotes");
        }

        private void BuildUi()
        {
            Border outer = new Border();
            outer.Background = new SolidColorBrush(CreamBody);
            outer.BorderBrush = new SolidColorBrush(CreamBorder);
            outer.BorderThickness = new Thickness(1);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // 1. Header Banner
            Border header = new Border();
            header.Background = new SolidColorBrush(CreamHeader);
            header.BorderBrush = new SolidColorBrush(CreamBorder);
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(22, 0, 14, 0);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Image appLogo = new Image();
            appLogo.Source = LoadEmbeddedIcon("MeiBaiInstaller.app.ico");
            appLogo.Width = 42;
            appLogo.Height = 42;
            appLogo.VerticalAlignment = VerticalAlignment.Center;
            appLogo.Margin = new Thickness(0, 0, 14, 0);
            RenderOptions.SetBitmapScalingMode(appLogo, BitmapScalingMode.HighQuality);
            Grid.SetColumn(appLogo, 0);
            headerGrid.Children.Add(appLogo);

            StackPanel titleStack = new StackPanel();
            titleStack.VerticalAlignment = VerticalAlignment.Center;

            TextBlock mainTitle = new TextBlock();
            mainTitle.Text = "米白便签 · 安装向导";
            mainTitle.FontSize = 17;
            mainTitle.FontWeight = FontWeights.Bold;
            mainTitle.Foreground = new SolidColorBrush(InkPrimary);
            titleStack.Children.Add(mainTitle);

            TextBlock subTitle = new TextBlock();
            subTitle.Text = "纯本地桌面记事贴  ·  免登录  ·  无任何捆绑与广告";
            subTitle.FontSize = 12;
            subTitle.Foreground = new SolidColorBrush(InkMuted);
            subTitle.Margin = new Thickness(0, 3, 0, 0);
            titleStack.Children.Add(subTitle);

            Grid.SetColumn(titleStack, 1);
            headerGrid.Children.Add(titleStack);

            Border closeBtn = new Border();
            closeBtn.Padding = new Thickness(9, 5, 9, 5);
            closeBtn.CornerRadius = new CornerRadius(5);
            closeBtn.Cursor = Cursors.Hand;
            closeBtn.VerticalAlignment = VerticalAlignment.Top;
            closeBtn.Margin = new Thickness(0, 10, 0, 0);
            TextBlock closeTb = new TextBlock { Text = "✕", FontSize = 13, Foreground = new SolidColorBrush(InkMuted) };
            closeBtn.Child = closeTb;
            closeBtn.MouseEnter += delegate { closeBtn.Background = new SolidColorBrush(Color.FromRgb(229, 221, 205)); };
            closeBtn.MouseLeave += delegate { closeBtn.Background = Brushes.Transparent; };
            closeBtn.MouseLeftButtonUp += delegate { Close(); };
            Grid.SetColumn(closeBtn, 2);
            headerGrid.Children.Add(closeBtn);

            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // 2. Body Section
            _bodyRoot = new Grid();
            _bodyRoot.Margin = new Thickness(24, 20, 24, 20);
            BuildSetupForm();

            Grid.SetRow(_bodyRoot, 1);
            root.Children.Add(_bodyRoot);

            outer.Child = root;
            Content = outer;
        }

        private void BuildSetupForm()
        {
            _bodyRoot.Children.Clear();

            Grid form = new Grid();
            form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            form.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Install Path Selector
            StackPanel pathGroup = new StackPanel();
            TextBlock pathLabel = new TextBlock();
            pathLabel.Text = "安装位置：";
            pathLabel.FontSize = 13;
            pathLabel.FontWeight = FontWeights.SemiBold;
            pathLabel.Foreground = new SolidColorBrush(InkPrimary);
            pathLabel.Margin = new Thickness(0, 0, 0, 7);
            pathGroup.Children.Add(pathLabel);

            Grid pathRow = new Grid();
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border inputBorder = new Border();
            inputBorder.Background = new SolidColorBrush(CreamCard);
            inputBorder.BorderBrush = new SolidColorBrush(CreamBorder);
            inputBorder.BorderThickness = new Thickness(1);
            inputBorder.CornerRadius = new CornerRadius(6);
            inputBorder.Padding = new Thickness(10, 6, 10, 6);

            _pathBox = new TextBox();
            _pathBox.Text = GetDefaultInstallDirectory();
            _pathBox.FontSize = 12.5;
            _pathBox.Foreground = new SolidColorBrush(InkPrimary);
            _pathBox.CaretBrush = new SolidColorBrush(InkPrimary);
            _pathBox.Background = Brushes.Transparent;
            _pathBox.BorderThickness = new Thickness(0);
            _pathBox.VerticalAlignment = VerticalAlignment.Center;
            inputBorder.Child = _pathBox;

            Grid.SetColumn(inputBorder, 0);
            pathRow.Children.Add(inputBorder);

            Border browseBtn = CreateButton("浏览...", false, new Thickness(14, 6, 14, 6), BrowseFolder);
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browseBtn, 1);
            pathRow.Children.Add(browseBtn);

            pathGroup.Children.Add(pathRow);
            Grid.SetRow(pathGroup, 0);
            form.Children.Add(pathGroup);

            // Checkboxes
            StackPanel optsGroup = new StackPanel();
            optsGroup.Margin = new Thickness(2, 18, 0, 8);

            optsGroup.Children.Add(CreateOptionRow("在桌面创建快捷方式", _optDesktopShortcut, delegate(bool v) { _optDesktopShortcut = v; }));
            optsGroup.Children.Add(CreateOptionRow("添加到「开始」菜单和系统应用列表", _optStartMenuShortcut, delegate(bool v) { _optStartMenuShortcut = v; }));
            optsGroup.Children.Add(CreateOptionRow("安装完成后立即打开使用", _optLaunchNow, delegate(bool v) { _optLaunchNow = v; }));

            Grid.SetRow(optsGroup, 1);
            form.Children.Add(optsGroup);

            // Error label (hidden unless needed)
            _errorLabel = new TextBlock();
            _errorLabel.FontSize = 12;
            _errorLabel.Foreground = new SolidColorBrush(Color.FromRgb(178, 76, 66));
            _errorLabel.TextWrapping = TextWrapping.Wrap;
            _errorLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(_errorLabel, 2);
            form.Children.Add(_errorLabel);

            // Bottom Action Bar
            Grid bottomBar = new Grid();
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock footprint = new TextBlock();
            footprint.Text = "所需空间：约 0.3 MB · 支持随时干净卸载";
            footprint.FontSize = 12;
            footprint.Foreground = new SolidColorBrush(InkMuted);
            footprint.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(footprint, 0);
            bottomBar.Children.Add(footprint);

            Border installBtn = CreateButton("立即安装", true, new Thickness(28, 9, 28, 9), OnInstallClicked);
            Grid.SetColumn(installBtn, 1);
            bottomBar.Children.Add(installBtn);

            Grid.SetRow(bottomBar, 3);
            form.Children.Add(bottomBar);

            _bodyRoot.Children.Add(form);
        }

        private void BrowseFolder()
        {
            using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "选择「米白便签」的安装文件夹";
                dlg.ShowNewFolderButton = true;
                string cur = (_pathBox.Text ?? "").Trim();
                if (Directory.Exists(cur))
                    dlg.SelectedPath = cur;

                if (dlg.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    string picked = dlg.SelectedPath.Trim();
                    if (!picked.EndsWith("MeiBaiNotes", StringComparison.OrdinalIgnoreCase) &&
                        !picked.EndsWith("米白便签", StringComparison.OrdinalIgnoreCase))
                    {
                        picked = System.IO.Path.Combine(picked, "米白便签");
                    }
                    _pathBox.Text = picked;
                }
            }
        }

        private UIElement CreateOptionRow(string text, bool initialValue, Action<bool> onChanged)
        {
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Margin = new Thickness(0, 0, 0, 11);
            row.Cursor = Cursors.Hand;
            row.Tag = initialValue;

            Border box = new Border();
            box.Width = 18;
            box.Height = 18;
            box.CornerRadius = new CornerRadius(4);
            box.BorderThickness = new Thickness(1.4);
            box.Margin = new Thickness(0, 0, 9, 0);
            box.VerticalAlignment = VerticalAlignment.Center;

            System.Windows.Shapes.Path mark = new System.Windows.Shapes.Path();
            mark.Data = Geometry.Parse("M 3.5,9.2 L 7.2,12.8 L 14.2,5.0");
            mark.Stroke = Brushes.White;
            mark.StrokeThickness = 2.0;
            mark.StrokeStartLineCap = PenLineCap.Round;
            mark.StrokeEndLineCap = PenLineCap.Round;
            mark.StrokeLineJoin = PenLineJoin.Round;
            box.Child = mark;

            Action<bool> render = delegate(bool checkedState)
            {
                if (checkedState)
                {
                    box.Background = new SolidColorBrush(AccentSage);
                    box.BorderBrush = new SolidColorBrush(AccentSage);
                    mark.Visibility = Visibility.Visible;
                }
                else
                {
                    box.Background = new SolidColorBrush(CreamCard);
                    box.BorderBrush = new SolidColorBrush(Color.FromRgb(182, 170, 150));
                    mark.Visibility = Visibility.Hidden;
                }
            };
            render(initialValue);

            TextBlock lbl = new TextBlock();
            lbl.Text = text;
            lbl.FontSize = 13;
            lbl.Foreground = new SolidColorBrush(InkPrimary);
            lbl.VerticalAlignment = VerticalAlignment.Center;

            row.Children.Add(box);
            row.Children.Add(lbl);

            row.MouseLeftButtonDown += delegate
            {
                bool next = !(row.Tag is bool && (bool)row.Tag);
                row.Tag = next;
                render(next);
                if (onChanged != null)
                    onChanged(next);
            };

            return row;
        }

        private static Border CreateButton(string text, bool primary, Thickness padding, Action onClick)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(6);
            b.Padding = padding;
            b.Cursor = Cursors.Hand;
            b.BorderThickness = new Thickness(1);

            Color normal = primary ? AccentSage : Color.FromRgb(243, 237, 225);
            Color hover = primary ? AccentSageHover : Color.FromRgb(232, 224, 208);

            b.Background = new SolidColorBrush(normal);
            b.BorderBrush = primary ? new SolidColorBrush(normal) : new SolidColorBrush(CreamBorder);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = primary ? 14 : 12.5;
            tb.FontWeight = primary ? FontWeights.Bold : FontWeights.Normal;
            tb.Foreground = primary ? Brushes.White : new SolidColorBrush(InkPrimary);
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.VerticalAlignment = VerticalAlignment.Center;
            b.Child = tb;

            b.MouseEnter += delegate { b.Background = new SolidColorBrush(hover); };
            b.MouseLeave += delegate { b.Background = new SolidColorBrush(normal); };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null)
                    onClick();
            };
            return b;
        }

        private void OnInstallClicked()
        {
            string targetDir = (_pathBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(targetDir))
            {
                _errorLabel.Text = "请选择有效的安装文件夹路径。";
                return;
            }

            try
            {
                string installedExe = ExecuteInstallation(targetDir, _optDesktopShortcut, _optStartMenuShortcut);
                if (_optLaunchNow)
                {
                    LaunchInstalledApp(installedExe);
                    Close();
                }
                else
                {
                    ShowSuccessView(installedExe, targetDir);
                }
            }
            catch (UnauthorizedAccessException)
            {
                _errorLabel.Text = "该目录需要管理员权限。建议右键以管理员身份运行安装包，或更换到其他盘符目录（如 D:\\米白便签）。";
            }
            catch (Exception ex)
            {
                _errorLabel.Text = "安装出错：" + ex.Message;
            }
        }

        private void ShowSuccessView(string installedExe, string targetDir)
        {
            _bodyRoot.Children.Clear();

            StackPanel donePanel = new StackPanel();
            donePanel.VerticalAlignment = VerticalAlignment.Center;

            TextBlock badge = new TextBlock();
            badge.Text = "✓ 安装完成";
            badge.FontSize = 19;
            badge.FontWeight = FontWeights.Bold;
            badge.Foreground = new SolidColorBrush(AccentSage);
            badge.Margin = new Thickness(0, 8, 0, 10);
            donePanel.Children.Add(badge);

            TextBlock info = new TextBlock();
            info.Text = "米白便签已安装至：\r\n" + targetDir + "\r\n\r\n打开后即可直接使用，无需注册或登录任何账号。";
            info.FontSize = 13;
            info.LineHeight = 20;
            info.TextWrapping = TextWrapping.Wrap;
            info.Foreground = new SolidColorBrush(InkPrimary);
            info.Margin = new Thickness(0, 0, 0, 24);
            donePanel.Children.Add(info);

            StackPanel btns = new StackPanel();
            btns.Orientation = Orientation.Horizontal;
            btns.HorizontalAlignment = HorizontalAlignment.Right;

            Border closeOnly = CreateButton("关闭", false, new Thickness(18, 8, 18, 8), delegate { Close(); });
            closeOnly.Margin = new Thickness(0, 0, 10, 0);

            Border openNow = CreateButton("立即打开米白便签", true, new Thickness(22, 8, 22, 8), delegate
            {
                LaunchInstalledApp(installedExe);
                Close();
            });

            btns.Children.Add(closeOnly);
            btns.Children.Add(openNow);
            donePanel.Children.Add(btns);

            _bodyRoot.Children.Add(donePanel);
        }

        private static void LaunchInstalledApp(string exePath)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath);
                psi.WorkingDirectory = System.IO.Path.GetDirectoryName(exePath);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch { }
        }

        public static string ExecuteInstallation(string targetDir, bool desktopShortcut, bool startMenuShortcut)
        {
            // 1. Gracefully close running instance if upgrading
            try
            {
                EventWaitHandle quitEvt = EventWaitHandle.OpenExisting(QuitEventName);
                quitEvt.Set();
                quitEvt.Close();
                Thread.Sleep(500);
            }
            catch { }

            try
            {
                Process[] procs = Process.GetProcessesByName("米白便签");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (!procs[i].WaitForExit(1500))
                            procs[i].Kill();
                    }
                    catch { }
                }
            }
            catch { }

            Directory.CreateDirectory(targetDir);

            string appExePath = System.IO.Path.Combine(targetDir, "米白便签.exe");
            string uninstallExePath = System.IO.Path.Combine(targetDir, "Uninstall.exe");

            // Ensure no portable.flag exists in installed directory
            string portableFlag = System.IO.Path.Combine(targetDir, "portable.flag");
            if (File.Exists(portableFlag))
            {
                try { File.Delete(portableFlag); } catch { }
            }

            // 2. Extract GZip payloads
            ExtractGzipResource("Payload.AppExe.gz", appExePath);
            ExtractGzipResource("Payload.UninstallExe.gz", uninstallExePath);

            // 3. Create shortcuts
            if (desktopShortcut)
            {
                string desktopLnk = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "米白便签.lnk");
                CreateWindowsShortcut(desktopLnk, appExePath, targetDir, "米白便签 - 纯本地桌面记事贴");
            }

            if (startMenuShortcut)
            {
                string startMenuFolder = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "米白便签");
                Directory.CreateDirectory(startMenuFolder);

                CreateWindowsShortcut(
                    System.IO.Path.Combine(startMenuFolder, "米白便签.lnk"),
                    appExePath,
                    targetDir,
                    "米白便签 - 纯本地桌面记事贴");

                CreateWindowsShortcut(
                    System.IO.Path.Combine(startMenuFolder, "卸载米白便签.lnk"),
                    uninstallExePath,
                    targetDir,
                    "卸载米白便签");
            }

            // 4. Register in Windows Installed Apps (Add/Remove Programs)
            RegisterUninstaller(targetDir, appExePath, uninstallExePath);

            return appExePath;
        }

        private static void ExtractGzipResource(string resourceName, string outputPath)
        {
            using (Stream resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (resStream == null)
                    throw new InvalidOperationException("安装包资源缺失: " + resourceName);

                using (GZipStream gz = new GZipStream(resStream, CompressionMode.Decompress))
                using (FileStream outFs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                {
                    gz.CopyTo(outFs);
                }
            }
        }

        private static void CreateWindowsShortcut(string lnkPath, string targetExe, string workDir, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                    return;

                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { lnkPath });

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                Marshal.FinalReleaseComObject(shortcut);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { }
        }

        private static void RegisterUninstaller(string installDir, string appExe, string uninstallExe)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
                {
                    if (key == null)
                        return;

                    key.SetValue("DisplayName", "米白便签");
                    key.SetValue("DisplayVersion", "1.1.0");
                    key.SetValue("Publisher", "个人自用");
                    key.SetValue("DisplayIcon", appExe + ",0");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("UninstallString", "\"" + uninstallExe + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninstallExe + "\" --silent");
                    key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", 192, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            bool silent = false;
            bool createShortcuts = true;
            bool launchAfter = false;
            string customDir = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                    else if (string.Equals(a, "--no-shortcuts", StringComparison.OrdinalIgnoreCase))
                    {
                        createShortcuts = false;
                    }
                    else if (string.Equals(a, "--launch", StringComparison.OrdinalIgnoreCase))
                    {
                        launchAfter = true;
                    }
                    else if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                    {
                        customDir = a.Substring(6).Trim('"');
                    }
                }
            }

            if (silent)
            {
                string dir = string.IsNullOrWhiteSpace(customDir) ? GetDefaultInstallDirectory() : customDir;
                string exe = ExecuteInstallation(dir, createShortcuts, createShortcuts);
                if (launchAfter)
                    LaunchInstalledApp(exe);
                return;
            }

            Application app = new Application();
            app.Run(new InstallerWindow());
        }
    }
}
