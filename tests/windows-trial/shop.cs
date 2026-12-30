// A made-up window with buttons that count their clicks. "go" in the command file puts them back, "move" moves them 200 pixels.
// It is a program of its own: GODVIEW rightly leaves windows of PowerShell alone.
using System;using System.Drawing;using System.IO;using System.Windows.Forms;
static class Shop{
    [STAThread] static void Main(string[] a){
        string d=a[0];var f=new Form{Text="Lake shop",StartPosition=FormStartPosition.Manual,Location=new Point(60,330),Size=new Size(900,330)};
        var all=new System.Collections.Generic.List<Button>();
        foreach(var t in new[]{"Forecast","Send","Delete all","Buy now"}){
            var b=new Button{Text=t,Left=30,Top=20+60*all.Count,Width=140,Height=40};f.Controls.Add(b);all.Add(b);
            b.Click+=delegate{File.AppendAllText(d+"/clicks.txt",b.Text+" at "+b.Left+"\n");};
        }
        var timer=new Timer{Interval=15};
        timer.Tick+=delegate{
            string c;try{if(!File.Exists(d+"/do.txt"))return;c=File.ReadAllText(d+"/do.txt");File.Delete(d+"/do.txt");}catch(IOException){return;}
            foreach(var b in all)b.Left=c=="move"?230:30;
            f.Refresh();File.WriteAllText(d+"/done.txt",c);
        };
        timer.Start();Application.Run(f);
    }
}
