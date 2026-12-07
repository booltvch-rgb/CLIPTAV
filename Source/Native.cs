using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CLIPTAV {
    public sealed class Shortcut {
        public uint Modifiers;
        public uint Key;
        public string Name;
        public static Shortcut Parse(string value) {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException(I18n.T("יש להזין קיצור, למשל Ctrl+Alt+1"));
            string[] parts = value.Split('+'); uint mods = 0; Keys key = Keys.None;
            var names = new List<string>();
            foreach (string part in parts) {
                string token = part.Trim(); uint bit = 0;
                switch (token.ToUpperInvariant()) {
                    case "CTRL": case "CONTROL": bit = 2; break;
                    case "ALT": bit = 1; break;
                    case "SHIFT": bit = 4; break;
                    case "WIN": case "WINDOWS": bit = 8; break;
                    default:
                        if (key != Keys.None) throw new ArgumentException(I18n.T("יש להשתמש במקש אחד ובמקשי צירוף."));
                        Keys parsed;
                        if (token.Length == 1 && token[0] >= '0' && token[0] <= '9') parsed = Keys.D0 + (token[0] - '0');
                        else if (!Enum.TryParse<Keys>(token, true, out parsed)) throw new ArgumentException(I18n.T("מקש לא מוכר: ") + token);
                        int code = (int)parsed;
                        if (!((code >= 65 && code <= 90) || (code >= 48 && code <= 57) ||
                            (code >= 112 && code <= 135) || parsed == Keys.Space || parsed == Keys.Insert ||
                            parsed == Keys.Home || parsed == Keys.End || parsed == Keys.PageUp || parsed == Keys.PageDown))
                            throw new ArgumentException(I18n.T("בחרו אות, ספרה, F1–F24, Space, Insert, Home, End או PageUp/PageDown."));
                        key = parsed; break;
                }
                if (bit != 0) { if ((mods & bit) != 0) throw new ArgumentException(I18n.T("מקש צירוף כפול.")); mods |= bit; }
            }
            if ((mods & 11) == 0 || key == Keys.None) throw new ArgumentException(I18n.T("נדרש Ctrl, Alt או Win יחד עם מקש נוסף."));
            if ((mods & 2) != 0) names.Add("Ctrl"); if ((mods & 1) != 0) names.Add("Alt");
            if ((mods & 4) != 0) names.Add("Shift"); if ((mods & 8) != 0) names.Add("Win");
            names.Add((int)key >= 48 && (int)key <= 57 ? ((int)key - 48).ToString() : key.ToString());
            return new Shortcut { Modifiers = mods, Key = (uint)key, Name = string.Join("+", names) };
        }
    }
    public static class Native {
        [DllImport("user32.dll", SetLastError=true)] public static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError=true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", SetLastError=true)] public static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public UNION data; }
        [StructLayout(LayoutKind.Explicit)] public struct UNION {
            [FieldOffset(0)] public KEYBDINPUT keyboard;
            [FieldOffset(0)] public MOUSEINPUT mouse;
        }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT {
            public ushort vk, scan; public uint flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT {
            public int dx, dy; public uint mouseData, flags, time; public UIntPtr extra;
        }
        public static bool ModifiersReleased() {
            return new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 0x0D }.All(x => (GetAsyncKeyState(x) & 0x8000) == 0);
        }
        public static bool Paste() {
            var keys = new ushort[] { 0x11, 0x56, 0x56, 0x11 };
            var input = keys.Select((key, i) => new INPUT { type = 1,
                data = new UNION { keyboard = new KEYBDINPUT { vk = key, flags = (uint)(i >= 2 ? 2 : 0) } } }).ToArray();
            return SendInput(4, input, Marshal.SizeOf(typeof(INPUT))) == 4;
        }
    }
}
