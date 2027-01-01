using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("米白便签")]
[assembly: AssemblyDescription("纯本地免登录 Windows 桌面便签与记事贴")]
[assembly: AssemblyCompany("个人自用")]
[assembly: AssemblyProduct("米白便签")]
[assembly: AssemblyCopyright("Copyright © 2027 个人自用")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: ComVisible(false)]

namespace MeiBaiNotes
{
    public static class Program
    {
        private const string MutexName = @"Local\MeiBaiNotes_SingleInstance_v1";
        private const string ActivateEventName = @"Local\MeiBaiNotes_Activate_v1";
        private const string QuitEventName = @"Local\MeiBaiNotes_Quit_v1";

        [STAThread]
        public static void Main(string[] args)
        {
            bool isAutoStart = false;
            bool requestQuit = false;
            bool openSettingsOnStart = false;
            bool openRgbOnStart = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--autostart", StringComparison.OrdinalIgnoreCase))
                        isAutoStart = true;
                    else if (string.Equals(args[i], "--quit", StringComparison.OrdinalIgnoreCase))
                        requestQuit = true;
                    else if (string.Equals(args[i], "--open-settings", StringComparison.OrdinalIgnoreCase))
                        openSettingsOnStart = true;
                    else if (string.Equals(args[i], "--open-rgb", StringComparison.OrdinalIgnoreCase))
                        openRgbOnStart = true;
                }
            }

            if (requestQuit)
            {
                try
                {
                    EventWaitHandle quitEvt = EventWaitHandle.OpenExisting(QuitEventName);
                    quitEvt.Set();
                    quitEvt.Close();
                }
                catch { }
                return;
            }

            bool createdNew;
            using (Mutex singleMutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        EventWaitHandle activateEvt = EventWaitHandle.OpenExisting(ActivateEventName);
                        activateEvt.Set();
                        activateEvt.Close();
                    }
                    catch { }
                    return;
                }

                EventWaitHandle activateHandle = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
                EventWaitHandle quitHandle = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                AppController controller = new AppController();

                // Background IPC listener thread
                Thread ipcThread = new Thread(delegate()
                {
                    WaitHandle[] handles = new WaitHandle[] { activateHandle, quitHandle };
                    while (true)
                    {
                        int idx;
                        try
                        {
                            idx = WaitHandle.WaitAny(handles);
                        }
                        catch
                        {
                            break;
                        }

                        if (idx == 0)
                        {
                            app.Dispatcher.BeginInvoke(new Action(delegate
                            {
                                controller.ActivateFromExternalLaunch();
                            }));
                        }
                        else if (idx == 1)
                        {
                            app.Dispatcher.BeginInvoke(new Action(delegate
                            {
                                controller.ExitApplication();
                            }));
                            break;
                        }
                    }
                });
                ipcThread.IsBackground = true;
                ipcThread.Start();

                app.Startup += delegate
                {
                    controller.Initialize(isAutoStart);
                    if (openSettingsOnStart)
                    {
                        controller.ShowSettingsWindow();
                    }
                    if (openRgbOnStart)
                    {
                        RgbColorDialog previewDlg = new RgbColorDialog(null, System.Windows.Media.Color.FromRgb(250, 246, 238), System.Windows.Media.Color.FromRgb(237, 229, 214), true);
                        previewDlg.Show();
                    }
                };

                app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    try { controller.SaveImmediately(); } catch { }
                    e.Handled = true;
                };

                app.Run();

                try
                {
                    activateHandle.Close();
                    quitHandle.Close();
                }
                catch { }
            }
        }
    }
}
