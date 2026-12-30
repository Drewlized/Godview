// A harmless stand-in window. Its name comes from the file name, such as Spotify.exe.
using System;using System.Drawing;using System.IO;using System.Windows.Forms;
static class P{[STAThread]static void Main(){var n=Path.GetFileNameWithoutExtension(Application.ExecutablePath);Application.EnableVisualStyles();
var f=new Form{Text=n,ClientSize=new Size(900,560),StartPosition=FormStartPosition.Manual,Location=new Point(180,140)};
f.Controls.Add(new Label{Text="Made-up window for tests",AutoSize=true,Location=new Point(24,20)});f.Controls.Add(new Button{Text="Play",Location=new Point(24,60)});Application.Run(f);}}
