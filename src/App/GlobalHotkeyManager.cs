using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace MeiBaiNotes
{
    public enum HotkeyActionId
    {
        ToggleVisible = 1,
        ToggleTopmost = 2,
        NewNote = 3,
        ToggleLock = 4
    }

    public enum HotkeyBindStatus
    {
        Disabled = 0,
        Registered = 1,
        InvalidOrConflict = 2
    }

    public class GlobalHotkeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private HwndSource _hwndSource;
        private readonly Dictionary<HotkeyActionId, HotkeyBindStatus> _statuses;
        private readonly List<int> _registeredIds;
        private readonly Action<HotkeyActionId> _onHotkeyPressed;

        public GlobalHotkeyManager(Action<HotkeyActionId> onHotkeyPressed)
        {
            _onHotkeyPressed = onHotkeyPressed;
            _statuses = new Dictionary<HotkeyActionId, HotkeyBindStatus>();
            _registeredIds = new List<int>();
            EnsureMessageWindow();
        }

        private void EnsureMessageWindow()
        {
            if (_hwndSource != null)
                return;

            HwndSourceParameters p = new HwndSourceParameters("MeiBaiNotesHotkeySink");
            p.Width = 0;
            p.Height = 0;
            p.PositionX = 0;
            p.PositionY = 0;
            p.WindowStyle = 0;
            p.ParentWindow = new IntPtr(-3); // HWND_MESSAGE (invisible message-only window)

            _hwndSource = new HwndSource(p);
            _hwndSource.AddHook(WndProc);
        }

        public void ApplyFromSettings(AppSettings settings)
        {
            UnregisterAll();

            if (settings == null)
                return;

            BindOne(HotkeyActionId.ToggleVisible, settings.HotkeyToggleVisible);
            BindOne(HotkeyActionId.ToggleTopmost, settings.HotkeyToggleTopmost);
            BindOne(HotkeyActionId.NewNote, settings.HotkeyNewNote);
            BindOne(HotkeyActionId.ToggleLock, settings.HotkeyToggleLock);
        }

        private void BindOne(HotkeyActionId action, string gestureText)
        {
            if (string.IsNullOrWhiteSpace(gestureText))
            {
                _statuses[action] = HotkeyBindStatus.Disabled;
                return;
            }

            uint mods;
            uint vk;
            if (!TryParseGesture(gestureText, out mods, out vk))
            {
                _statuses[action] = HotkeyBindStatus.InvalidOrConflict;
                return;
            }

            EnsureMessageWindow();
            int id = (int)action;
            bool ok = RegisterHotKey(_hwndSource.Handle, id, mods | MOD_NOREPEAT, vk);
            if (!ok)
            {
                // Fallback without MOD_NOREPEAT on older systems
                ok = RegisterHotKey(_hwndSource.Handle, id, mods, vk);
            }

            if (ok)
            {
                _registeredIds.Add(id);
                _statuses[action] = HotkeyBindStatus.Registered;
            }
            else
            {
                _statuses[action] = HotkeyBindStatus.InvalidOrConflict;
            }
        }

        public HotkeyBindStatus GetStatus(HotkeyActionId action)
        {
            HotkeyBindStatus st;
            if (_statuses.TryGetValue(action, out st))
                return st;
            return HotkeyBindStatus.Disabled;
        }

        public void UnregisterAll()
        {
            if (_hwndSource != null && _hwndSource.Handle != IntPtr.Zero)
            {
                for (int i = 0; i < _registeredIds.Count; i++)
                {
                    try { UnregisterHotKey(_hwndSource.Handle, _registeredIds[i]); } catch { }
                }
            }
            _registeredIds.Clear();
            _statuses.Clear();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (Enum.IsDefined(typeof(HotkeyActionId), id))
                {
                    handled = true;
                    if (_onHotkeyPressed != null)
                    {
                        _onHotkeyPressed((HotkeyActionId)id);
                    }
                }
            }
            return IntPtr.Zero;
        }

        public static bool IsModifierOnlyKey(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl ||
                   key == Key.LeftAlt || key == Key.RightAlt ||
                   key == Key.LeftShift || key == Key.RightShift ||
                   key == Key.LWin || key == Key.RWin ||
                   key == Key.System || key == Key.None;
        }

        public static string FormatGesture(ModifierKeys mods, Key key)
        {
            if (IsModifierOnlyKey(key))
                return "";

            // Require at least one modifier unless it's a Function key (F1..F12)
            bool isFunctionKey = (key >= Key.F1 && key <= Key.F12);
            if (mods == ModifierKeys.None && !isFunctionKey)
                return "";

            List<string> parts = new List<string>();
            if ((mods & ModifierKeys.Control) == ModifierKeys.Control)
                parts.Add("Ctrl");
            if ((mods & ModifierKeys.Alt) == ModifierKeys.Alt)
                parts.Add("Alt");
            if ((mods & ModifierKeys.Shift) == ModifierKeys.Shift)
                parts.Add("Shift");
            if ((mods & ModifierKeys.Windows) == ModifierKeys.Windows)
                parts.Add("Win");

            parts.Add(FormatKeyToken(key));
            return string.Join("+", parts.ToArray());
        }

        private static string FormatKeyToken(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9)
                return ((int)(key - Key.D0)).ToString();
            if (key == Key.OemPlus) return "Plus";
            if (key == Key.OemMinus) return "Minus";
            if (key == Key.OemTilde) return "`";
            return key.ToString();
        }

        public static bool TryParseGesture(string text, out uint win32Mods, out uint vk)
        {
            win32Mods = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string[] tokens = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
                return false;

            Key parsedKey = Key.None;
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim();
                if (string.Equals(t, "Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "Control", StringComparison.OrdinalIgnoreCase))
                {
                    win32Mods |= MOD_CONTROL;
                }
                else if (string.Equals(t, "Alt", StringComparison.OrdinalIgnoreCase))
                {
                    win32Mods |= MOD_ALT;
                }
                else if (string.Equals(t, "Shift", StringComparison.OrdinalIgnoreCase))
                {
                    win32Mods |= MOD_SHIFT;
                }
                else if (string.Equals(t, "Win", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(t, "Windows", StringComparison.OrdinalIgnoreCase))
                {
                    win32Mods |= MOD_WIN;
                }
                else
                {
                    if (!TryParseKeyToken(t, out parsedKey))
                        return false;
                }
            }

            if (parsedKey == Key.None)
                return false;

            bool isFn = (parsedKey >= Key.F1 && parsedKey <= Key.F12);
            if (win32Mods == 0 && !isFn)
                return false;

            int rawVk = KeyInterop.VirtualKeyFromKey(parsedKey);
            if (rawVk <= 0)
                return false;

            vk = (uint)rawVk;
            return true;
        }

        private static bool TryParseKeyToken(string token, out Key key)
        {
            key = Key.None;
            if (token.Length == 1 && token[0] >= '0' && token[0] <= '9')
            {
                key = Key.D0 + (token[0] - '0');
                return true;
            }
            if (string.Equals(token, "Plus", StringComparison.OrdinalIgnoreCase))
            {
                key = Key.OemPlus;
                return true;
            }
            if (string.Equals(token, "Minus", StringComparison.OrdinalIgnoreCase))
            {
                key = Key.OemMinus;
                return true;
            }
            if (token == "`")
            {
                key = Key.OemTilde;
                return true;
            }
            if (string.Equals(token, "Esc", StringComparison.OrdinalIgnoreCase))
            {
                key = Key.Escape;
                return true;
            }

            Key temp;
            if (Enum.TryParse<Key>(token, true, out temp) && !IsModifierOnlyKey(temp))
            {
                key = temp;
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            UnregisterAll();
            if (_hwndSource != null)
            {
                try
                {
                    _hwndSource.RemoveHook(WndProc);
                    _hwndSource.Dispose();
                }
                catch { }
                _hwndSource = null;
            }
        }
    }
}
