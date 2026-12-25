using System; using System.IO; using System.Drawing; using System.Windows.Forms;
// Stand-in for the game window. Ctrl+C copies an item; F9 next item; F6 puts a note on the clipboard, F8 a picture; F7 writes down what's on the clipboard.
class F : Form { string[] files; int i; F(string[] a){ files=a; Text="Path of Exile 2"; BackColor=Color.FromArgb(40,45,50); Bounds=new Rectangle(0,0,1100,700); StartPosition=FormStartPosition.Manual; KeyPreview=true;
 KeyDown+=(s,e)=>{ if(e.KeyCode!=Keys.ControlKey) L("key "+e.KeyData);
  if(e.Control&&e.KeyCode==Keys.C&&files[i]!="NONE") Clipboard.SetText(File.ReadAllText(files[i]).Replace("\n","\r\n"));
  if(e.KeyCode==Keys.F9) i=(i+1)%files.Length; if(e.KeyCode==Keys.F6) Clipboard.SetText("my own note"); if(e.KeyCode==Keys.F8) using(var b=new Bitmap(33,22)) Clipboard.SetImage(b);
  if(e.KeyCode==Keys.F7) L("clipboard: "+(Clipboard.ContainsImage()?"picture "+Clipboard.GetImage().Size:Clipboard.ContainsText()?"text "+Clipboard.GetText().Split('\n')[0].Trim():"nothing")); };
 MouseDown+=(s,e)=>L("mouse "+e.Button); MouseUp+=(s,e)=>L("up "+e.Button); }
 static void L(string s){ File.AppendAllText("fake.log",s+"\r\n"); }
 [STAThread] static void Main(string[] a){ Application.Run(new F(a)); } }
