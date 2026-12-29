using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SellCheck {
// The mouse button is watched on its own thread, so nothing else this program does can slow the mouse down in the game.
class MouseWatch {
    readonly Action<bool> pressed;
    readonly Native.HookProc proc;
    Thread th;
    uint tid;
    IntPtr hook;
    string want = "";
    volatile bool held;
    DateTime heldAt;
    // True while the button is down and only this program knows about it.
    public bool Held {
        get { return held && (DateTime.Now - heldAt).TotalSeconds < 3; }
    }
    // The press handler is told whether Ctrl was down.
    public MouseWatch(Action<bool> onPress) {
        pressed = onPress;
        proc = Hook;
    }
    public bool On {
        get { return th != null; }
    }
    public bool Start(string trigger) {
        if (th != null) return true;
        want = trigger;
        held = false;
        bool ok = false;
        using (var ready = new ManualResetEvent(false)) {
            th = new Thread(() => {
                Native.MSG m;
                tid = Native.GetCurrentThreadId();
                Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 0);
                hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);
                ok = hook != IntPtr.Zero;
                ready.Set();
                if (ok) {
                    while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) {}
                    Native.UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            th.Start();
            ready.WaitOne();
        }
        if (!ok) th = null;
        return ok;
    }
    public void Stop() {
        if (th == null) return;
        Native.PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero);
        th.Join(1000);
        th = null;
    }
    IntPtr Hook(int c, IntPtr w, IntPtr l) {
        int m = (int)w;
        if (c >= 0 && m >= 0x207 && m <= 0x20C && m != 0x20A) {
            string b = m <= 0x209 ? "Mouse:M" : "Mouse:" + (((Native.MSLL)Marshal.PtrToStructure(l, typeof(Native.MSLL))).data >> 16);
            // Never hide a release whose press went to the game: Windows would think the button is still down and stop all clicks.
            if (b == want) {
                if (m == 0x207 || m == 0x20B) {
                    held = true;
                    heldAt = DateTime.Now;
                    pressed((Native.GetAsyncKeyState(0x11) & 0x8000) != 0);
                    return (IntPtr)1;
                }
                if (held) {
                    held = false;
                    return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(hook, c, w, l);
    }
}
}
