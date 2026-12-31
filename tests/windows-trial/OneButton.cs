// A made-up window with one button. A name in the command file goes on the button, and every press is written down.
// It is a program of its own: GODVIEW rightly leaves windows of PowerShell alone.
using System;using System.Drawing;using System.IO;using System.Text;using System.Windows.Forms;
static class OneButton{
    [STAThread] static void Main(string[] a){
        string d=a[0];var f=new Form{Text="Lake shop",StartPosition=FormStartPosition.Manual,Location=new Point(60,330),Size=new Size(700,260)};
        var b=new Button{Text="Settings",Left=230,Top=70,Width=220,Height=60};f.Controls.Add(b);
        b.Click+=delegate{File.AppendAllText(d+"/clicks.txt",b.Text+"\n");};
        var two=new Button{Text="Settings",Left=20,Top=150,Width=160,Height=40,Visible=false};f.Controls.Add(two);
        two.Click+=delegate{File.AppendAllText(d+"/clicks.txt","second "+two.Text+"\n");};
        var list=new ListBox{Left=230,Top=150,Width=220,Height=60,Visible=false};list.Items.AddRange(new object[]{"Letter to the lake club","Plan for the boat"});f.Controls.Add(list);
        var tick=new CheckBox{Text="All pages",Left=20,Top=195,Width=160,Visible=false};f.Controls.Add(tick);
        var timer=new Timer{Interval=15};
        timer.Tick+=delegate{
            string c;try{if(!File.Exists(d+"/do.txt"))return;c=File.ReadAllText(d+"/do.txt",Encoding.UTF8);File.Delete(d+"/do.txt");}catch(IOException){return;}
            if(c=="@move")b.Left=b.Left==230?330:230;
            else if(c=="@two" || c=="@one"){two.Visible=c=="@two";two.Text=two.AccessibleName=b.Text;list.Visible=tick.Visible=tick.Checked=false;}
            else if(c=="@list"){list.Visible=tick.Visible=true;list.SelectedIndex=0;}
            else if(c=="@row"){list.SelectedIndex=1;}
            else if(c=="@tick"){tick.Checked=true;}
            else{b.Text=c;b.AccessibleName=c;}
            f.Refresh();File.WriteAllText(d+"/done.txt",c);
        };
        timer.Start();Application.Run(f);
    }
}
