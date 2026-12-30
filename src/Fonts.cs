using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SellCheck {
// The app's fonts, carried inside the program: Barlow for everything, Alegreya SC for item names. Both use the SIL Open Font License.
static class Fonts {
    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, ref uint count);
    static readonly PrivateFontCollection own = new PrivateFontCollection();
    static readonly FontFamily body, semi, title;
    static Fonts() {
        foreach (var n in new[] { "Barlow_400Regular.ttf", "Barlow_600SemiBold.ttf", "AlegreyaSC_700Bold.ttf" }) try {
                byte[] b;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) using (var m = new MemoryStream()) {
                    s.CopyTo(m);
                    b = m.ToArray();
                }
                // Windows keeps reading this memory, so it is never freed
                IntPtr p = Marshal.AllocCoTaskMem(b.Length);
                Marshal.Copy(b, 0, p, b.Length);
                own.AddMemoryFont(p, b.Length);
                // for normal buttons and lists
                try {
                    uint c = 0;
                    AddFontMemResourceEx(p, (uint)b.Length, IntPtr.Zero, ref c);
                } catch {}
            } catch {}
        foreach (var f in own.Families) {
            if (f.Name == "Barlow")
                body = f;
            else if (f.Name == "Barlow SemiBold")
                semi = f;
            else if (f.Name == "Alegreya SC")
                title = f;
        }
    }
    // If a font can't be loaded, the app falls back to the Windows one.
    static Font Make(FontFamily f, FontStyle st, string other, float px) {
        try {
            if (f != null && f.IsStyleAvailable(st)) {
                var made = new Font(f, px, st, GraphicsUnit.Pixel);
                using (var b = new Bitmap(200, 60)) using (var g = Graphics.FromImage(b)) {
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    if (g.MeasureString("Ab 12", made).Width > 1) {
                        g.DrawString("Ab 12", made, Brushes.White, 0, 0);
                        return made;
                    }
                }
            }
        } catch {}
        return new Font(other, px * 0.92f, GraphicsUnit.Pixel);
    }
    public static Font Body(float px) { return Make(body, FontStyle.Regular, "Segoe UI", px); }
    public static Font Semi(float px) { return Make(semi, FontStyle.Regular, "Segoe UI Semibold", px); }
    public static Font Title(float px) { return Make(title, FontStyle.Bold, "Segoe UI Semibold", title != null ? px : px * 0.86f); }
    internal static float Force = 0; // lets the pictures be made at another screen scale
    public static float Scale {
        get { if (Force > 0) return Force; using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
    }
}
}
