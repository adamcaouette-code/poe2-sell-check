using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
// Stand-in for the game window. Ctrl+C copies an item; F9 next item; F6 puts a note on the clipboard, F8 a picture; F7 writes down what's on the clipboard.
class F : Form {
    string[] files;
    int i;
    F(string[] a) {
        files = a;
        Text = "Path of Exile 2";
        BackColor = Color.FromArgb(40, 45, 50);
        Bounds = new Rectangle(0, 0, 1100, 700);
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        KeyDown += (s, e) => {
            if (e.KeyCode != Keys.ControlKey) L("key " + e.KeyData);
            if (e.Control && e.KeyCode == Keys.C && files[i] != "NONE") {
                if (slow > 0) {
                    var t = new System.Windows.Forms.Timer { Interval = slow };
                    string f = files[i];
                    t.Tick += (x, y) => {
                        t.Stop();
                        Copy(f);
                    };
                    t.Start();
                } else
                    Copy(files[i]);
            }
            if (e.KeyCode == Keys.F9) i = (i + 1) % files.Length;
            if (e.KeyCode == Keys.F6) Clipboard.SetText("my own note");
            if (e.KeyCode == Keys.F8) using (var b = new Bitmap(33, 22)) Clipboard.SetImage(b);
            if (e.KeyCode == Keys.F7)
                L("clipboard: " +
                    (Clipboard.ContainsImage()         ? "picture " + Clipboard.GetImage().Size
                            : Clipboard.ContainsText() ? "text " + Clipboard.GetText().Split('\n') [0].Trim()
                                                       : "nothing"));
        };
        MouseDown += (s, e) => L("mouse " + e.Button);
        MouseUp += (s, e) => L("up " + e.Button);
    }
    int slow;
    static void Copy(string f) {
        try {
            Clipboard.SetText(File.ReadAllText(f).Replace("\r", "").Replace("\n", "\r\n"));
        } catch (Exception e) {
            L("copy failed " + e.GetType().Name);
        }
    }
    // The tests steer it with messages: 0x8001 = show item number w, 0x8002 = answer after w milliseconds.
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x8001)
            i = (int)m.WParam % files.Length;
        else if (m.Msg == 0x8002)
            slow = (int)m.WParam;
        else
            base.WndProc(ref m);
    }
    static void L(string s) { File.AppendAllText("fake.log", s + "\r\n"); }
    [STAThread]
    static void Main(string[] a) { Application.Run(new F(a)); }
}
