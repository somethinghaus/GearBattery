// Keyboard shortcut to open the popup (off by default).
// Uses RegisterHotKey: Windows notifies the app only when that combination is pressed. It does not read the keyboard,
// installs no hooks and does not touch any game, so it is safe with VAC, FACEIT, Vanguard, EAC and BattlEye.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GearBattery
{
    static class Hotkey
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        public const int WM_HOTKEY = 0x0312;
        const int Id = 1;

        static bool IsModifierKey(Keys k)
        {
            return k == Keys.None || k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu
                || k == Keys.LWin || k == Keys.RWin || k == Keys.LControlKey || k == Keys.RControlKey
                || k == Keys.LShiftKey || k == Keys.RShiftKey || k == Keys.LMenu || k == Keys.RMenu;
        }

        // accept only combinations that do not capture keys people use for typing or for the system
        public static bool Valid(Keys keys)
        {
            Keys k = keys & Keys.KeyCode, m = keys & Keys.Modifiers;
            if (IsModifierKey(k)) return false;
            if (k >= Keys.F13 && k <= Keys.F24) return true;
            bool ctrl = (m & Keys.Control) != 0, alt = (m & Keys.Alt) != 0, shift = (m & Keys.Shift) != 0;
            if (k == Keys.Escape || k == Keys.Tab || k == Keys.Delete || (alt && k == Keys.F4)) return false;
            bool fkey = k >= Keys.F1 && k <= Keys.F12;
            if (fkey) return ctrl || alt || shift;
            int n = (ctrl ? 1 : 0) + (alt ? 1 : 0) + (shift ? 1 : 0);
            return n >= 2 && (ctrl || alt);   // Ctrl+Alt, Ctrl+Shift or Alt+Shift plus a key
        }

        public static string Text(Keys keys)
        {
            Keys k = keys & Keys.KeyCode, m = keys & Keys.Modifiers;
            if (k == Keys.None) return Strings.HotkeyOff;
            string s = "";
            return Mods(m) + KeyName(k);
        }

        // text while recording: only the modifiers pressed
        public static string Partial(Keys m)
        {
            return Mods(m) + "…";
        }

        static string Mods(Keys m)
        {
            string s = "";
            if ((m & Keys.Control) != 0) s += Strings.KeyCtrl + " + ";
            if ((m & Keys.Alt) != 0) s += Strings.KeyAlt + " + ";
            if ((m & Keys.Shift) != 0) s += Strings.KeyShift + " + ";
            return s;
        }

        static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return string.Format(Strings.KeyNum, (int)(k - Keys.NumPad0));
            switch (k)
            {
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "+";
                case Keys.Space: return Strings.KeySpace;
                case Keys.Next: return Strings.KeyPageDown;
                case Keys.Prior: return Strings.KeyPageUp;
                case Keys.Return: return Strings.KeyEnter;
            }
            return k.ToString();
        }

        public static int Modifiers(Keys keys)
        {
            int r = 0x4000;   // MOD_NOREPEAT: holding the key down does not repeat
            if ((keys & Keys.Alt) != 0) r |= 0x1;
            if ((keys & Keys.Control) != 0) r |= 0x2;
            if ((keys & Keys.Shift) != 0) r |= 0x4;
            return r;
        }

        public static bool Register(IntPtr hwnd, Keys keys)
        {
            Unregister(hwnd);
            if ((keys & Keys.KeyCode) == Keys.None) return true;
            try { return RegisterHotKey(hwnd, Id, Modifiers(keys), (int)(keys & Keys.KeyCode)); }
            catch { return false; }
        }

        public static void Unregister(IntPtr hwnd) { try { UnregisterHotKey(hwnd, Id); } catch { } }
    }
}
