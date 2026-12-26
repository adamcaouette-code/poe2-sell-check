using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SellCheck {
// Holds what was on the clipboard (text with its formatting, a picture, or files) for the moment an item check needs it, then puts it back.
// - Nothing is read ahead of time: it's only copied when the check button is pressed.
// - The notes password managers leave for Windows ("keep this out of clipboard history and cloud sync") are put back too, and before the content.
// - The copy lives in Windows memory and is handed straight back, so there is only ever one. It never touches the disk or the network.
class ClipKeep : IDisposable {
    [DllImport("user32.dll")]
    static extern bool OpenClipboard(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool CloseClipboard();
    [DllImport("user32.dll")]
    static extern bool EmptyClipboard();
    [DllImport("user32.dll")]
    static extern bool IsClipboardFormatAvailable(uint f);
    [DllImport("user32.dll")]
    static extern IntPtr GetClipboardData(uint f);
    [DllImport("user32.dll")]
    static extern IntPtr SetClipboardData(uint f, IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint RegisterClipboardFormat(string n);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalAlloc(uint f, UIntPtr n);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern bool GlobalUnlock(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern UIntPtr GlobalSize(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalFree(IntPtr h);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
    static extern void Move(IntPtr to, IntPtr from, UIntPtr n);
    [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory")]
    static extern void Zero(IntPtr at, UIntPtr n);
    const uint UnicodeText = 13;
    const long MB = 1 << 20;
    // The most that is kept of each kind. A 4K screenshot is about 32 MB, two 4K screens together about 64 MB.
    static readonly KeyValuePair<uint, long>[] Kinds = { // plain text, picture, files, then their extras
        K(UnicodeText, 8 * MB), K(8, 100 * MB), K(15, 1 * MB), K(Reg("PNG"), 32 * MB), K(Reg("HTML Format"), 8 * MB),
        K(Reg("Rich Text Format"), 8 * MB), K(Reg("Preferred DropEffect"), 64)
    };
    public const long MaxTotal = 128 * MB;
    public const int MaxItemChars = 32768;
    // Anything carrying one of these must stay out of clipboard history and off other devices.
    static readonly uint Hide = Reg("ExcludeClipboardContentFromMonitorProcessing"), HistoryOk = Reg("CanIncludeInClipboardHistory"),
                         CloudOk = Reg("CanUploadToCloudClipboard"), Ignore = Reg("Clipboard Viewer Ignore");
    static uint Reg(string n) { return RegisterClipboardFormat(n); }
    static KeyValuePair<uint, long> K(uint f, long max) { return new KeyValuePair<uint, long>(f, max); }

    class Held {
        public uint F;
        public IntPtr H;
        public long N;
    }
    readonly List<Held> marks = new List<Held>(), data = new List<Held>();
    long total;
    public bool Protected { get; private set; }
    public bool TooBig { get; private set; }
    public long Bytes {
        get { return total; }
    }
    ClipKeep() {}
    ~ClipKeep() { Free(); }
    public void Dispose() {
        Free();
        GC.SuppressFinalize(this);
    }
    void Free() {
        foreach (var l in new[] { marks, data }) {
            foreach (var d in l) Drop(d, Protected || d.N <= MB);
            l.Clear();
        }
        total = 0;
    }
    // Text is wiped before its memory is given back, so a password doesn't linger there. Wiping a big ordinary picture would only cost time.
    static void Drop(Held d, bool wipe) {
        if (d.H == IntPtr.Zero) return;
        if (wipe) {
            IntPtr p = GlobalLock(d.H);
            if (p != IntPtr.Zero) {
                Zero(p, (UIntPtr)(ulong)d.N);
                GlobalUnlock(d.H);
            }
        }
        GlobalFree(d.H);
        d.H = IntPtr.Zero;
    }

    static bool Open(IntPtr w) {
        for (int i = 0; i < 5; i++) {
            if (OpenClipboard(w)) return true;
            Thread.Sleep(5);
        }
        return false;
    }
    static bool Has(uint f) { return f != 0 && IsClipboardFormatAvailable(f); }
    // "Allowed" only when the note is there and clearly says so. A note that can't be read counts as "no".
    static bool Says(uint f) {
        IntPtr h = GetClipboardData(f);
        if (h == IntPtr.Zero || (long)GlobalSize(h).ToUInt64() < 4) return false;
        IntPtr p = GlobalLock(h);
        if (p == IntPtr.Zero) return false;
        try {
            return Marshal.ReadInt32(p) != 0;
        } finally {
            GlobalUnlock(h);
        }
    }
    static bool Secret() { return Has(Hide) || Has(Ignore) || (Has(HistoryOk) && !Says(HistoryOk)) || (Has(CloudOk) && !Says(CloudOk)); }

    static Held Copy(uint f, long max, out bool big) {
        big = false;
        IntPtr h = GetClipboardData(f);
        if (h == IntPtr.Zero) return null;
        ulong size = GlobalSize(h).ToUInt64();
        if (size == 0) return null;
        if (size > (ulong)max) {
            big = true;
            return null;
        }
        IntPtr mine = GlobalAlloc(2, (UIntPtr)size);
        if (mine == IntPtr.Zero) return null;
        IntPtr from = GlobalLock(h), to = GlobalLock(mine);
        bool ok = from != IntPtr.Zero && to != IntPtr.Zero;
        if (ok) Move(to, from, (UIntPtr)size);
        if (from != IntPtr.Zero) GlobalUnlock(h);
        if (to != IntPtr.Zero) GlobalUnlock(mine);
        if (!ok) {
            GlobalFree(mine);
            return null;
        }
        return new Held { F = f, H = mine, N = (long)size };
    }
    static Held Flag(uint f, int v) {
        IntPtr h = GlobalAlloc(2, (UIntPtr)4);
        if (h == IntPtr.Zero) return null;
        IntPtr p = GlobalLock(h);
        if (p == IntPtr.Zero) {
            GlobalFree(h);
            return null;
        }
        Marshal.WriteInt32(p, v);
        GlobalUnlock(h);
        return new Held { F = f, H = h, N = 4 };
    }

    public static ClipKeep Take(IntPtr w) {
        if (!Open(w)) return null;
        var k = new ClipKeep();
        bool ok = true, big;
        try {
            k.Protected = Secret();
            foreach (var f in new[] { Hide, HistoryOk, CloudOk, Ignore })
                if (Has(f)) {
                    var m = Flag(f, f != Hide && f != Ignore && Says(f) ? 1 : 0);
                    if (m == null)
                        ok = false;
                    else
                        k.marks.Add(m);
                }
            if (ok)
                foreach (var f in Kinds) {
                    if (!Has(f.Key)) continue;
                    var d = Copy(f.Key, Math.Min(f.Value, MaxTotal - k.total), out big);
                    if (big) k.TooBig = true;
                    if (d == null) continue;
                    k.data.Add(d);
                    k.total += d.N;
                }
        } finally {
            CloseClipboard();
        }
        if (!ok || (k.data.Count == 0 && !k.TooBig)) {
            k.Dispose();
            return null;
        }
        return k;
    }

    public enum Back { Done, Newer, Busy }
    // Puts the content back, but only over the item text this program asked for. The check and the change happen while the clipboard is locked, so nothing can slip in between.
    public Back Put(IntPtr w, uint itemSeq, string itemText) {
        if (data.Count == 0) return Back.Done;
        if (!Open(w)) return Back.Busy;
        try {
            if (Native.GetClipboardSequenceNumber() != itemSeq && (Secret() || string.IsNullOrEmpty(itemText) || Read() != itemText))
                return Back.Newer;
            if (!EmptyClipboard()) return Back.Busy;
            // the protection couldn't be put back, so the content isn't either
            foreach (var m in marks)
                if (!Give(m)) {
                    EmptyClipboard();
                    return Back.Done;
                }
            foreach (var d in data) Give(d);
            return Back.Done;
        } finally {
            CloseClipboard();
        }
    }
    // Windows owns the memory once it has accepted it.
    static bool Give(Held d) {
        if (d.H == IntPtr.Zero || SetClipboardData(d.F, d.H) == IntPtr.Zero) return false;
        d.H = IntPtr.Zero;
        return true;
    }

    static string Read() {
        if (!Has(UnicodeText)) return "";
        IntPtr h = GetClipboardData(UnicodeText);
        if (h == IntPtr.Zero) return "";
        long n = (long)GlobalSize(h).ToUInt64() / 2;
        if (n <= 0 || n > MaxItemChars) return "";
        IntPtr p = GlobalLock(h);
        if (p == IntPtr.Zero) return "";
        try {
            string s = Marshal.PtrToStringUni(p, (int)n);
            int z = s.IndexOf('\0');
            return z < 0 ? s : s.Substring(0, z);
        } finally {
            GlobalUnlock(h);
        }
    }
    // The clipboard's text if it could be an item: not marked private and not too long. Otherwise "", or null when it's still changing or busy, so try again in a moment.
    // This runs the instant the game copies, so it must not lock the clipboard: a program that is still finishing its copy would be left waiting, and its copy could fail.
    public static string Text(out uint seq) {
        // the game never adds these notes
        seq = Native.GetClipboardSequenceNumber();
        if (Has(Hide) || Has(Ignore) || Has(HistoryOk) || Has(CloudOk)) return "";
        string t;
        try {
            t = Clipboard.ContainsText() ? Clipboard.GetText() : "";
        } catch (ExternalException) {
            return null;
        }
        return Native.GetClipboardSequenceNumber() != seq ? null : t.Length > MaxItemChars ? "" : t;
    }
}
}
