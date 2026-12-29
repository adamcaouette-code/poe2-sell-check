using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SellCheck {
static class Native {
    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT {
        public ushort vk, scan;
        public uint flags, time;
        public IntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT {
        public int dx, dy;
        public uint data, flags, time;
        public IntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)]
    public struct UN {
        [FieldOffset(0)]
        public MOUSEINPUT mi;
        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT {
        public uint type;
        public UN u;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct MSLL {
        public int x, y;
        public uint data, flags, time;
        public IntPtr extra;
    }
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")]
    public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")]
    public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    public struct MSG {
        public IntPtr hwnd;
        public uint message;
        public IntPtr w, l;
        public uint time;
        public int x, y;
    }
    [DllImport("user32.dll")]
    public static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")]
    public static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]
    public static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")]
    public static extern bool ClipCursor(IntPtr none);
    public static bool AnyMouseButton() {
        foreach (int k in new[] { 1, 2, 4, 5, 6 })
            if ((GetAsyncKeyState(k) & 0x8000) != 0) return true;
        return false;
    }
    static INPUT Key(ushort vk, bool up) {
        var i = new INPUT { type = 1 };
        i.u.ki = new KEYBDINPUT { vk = vk, scan = (ushort)MapVirtualKey(vk, 0), flags = up ? 2u : 0u };
        return i;
    }
    static uint Send(params INPUT[] a) { return SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT))); }
    // The only input this program ever sends: one Ctrl+C.
    public static bool CtrlC() {
        // You're already holding Ctrl to compare. Letting go of it for you would make the next press count as a plain one.
        if ((GetAsyncKeyState(0x11) & 0x8000) != 0) return Send(Key(0x43, false), Key(0x43, true)) == 2;
        bool ok = Send(Key(0x11, false), Key(0x43, false), Key(0x43, true)) == 3;
        Thread.Sleep(15);
        Send(Key(0x11, true));
        return ok;
    }
    static IntPtr gameWin;
    static uint gamePid;
    public static bool GameInFront() {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (h == gameWin && pid == gamePid) return true;
        var s = new StringBuilder(256);
        GetWindowText(h, s, 256);
        if (s.ToString().Trim() != "Path of Exile 2") return false;
        try {
            using (var p = Process.GetProcessById((int)pid)) if (!p.ProcessName.StartsWith(
                                                                     "PathOfExile", StringComparison.OrdinalIgnoreCase)) return false;
        } catch {
            return false;
        }
        gameWin = h;
        gamePid = pid;
        return true;
    }
}
}
