using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using F=System.Windows.Forms;

// "Make a shopping list from the recipe I'm holding up", with a made-up picture in the place of the camera. The reading is
// Windows' own, and so are the question, the yes and the list.
static partial class Program{
    static void Sheet(string file,float turn,params string[] lines){
        using var b=new Bitmap(1920,1080);using(var g=Graphics.FromImage(b)){
            using var wall=new LinearGradientBrush(new Rectangle(0,0,1920,1080),Color.FromArgb(60,70,80),Color.FromArgb(120,110,100),30f);g.FillRectangle(wall,0,0,1920,1080);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            g.TranslateTransform(960,540);g.RotateTransform(turn);g.FillRectangle(new SolidBrush(Color.FromArgb(238,236,228)),-420,-480,840,960);
            using var font=new Font("Georgia",34,GraphicsUnit.Pixel);for(int i=0;i<lines.Length;i++)g.DrawString(lines[i],font,Brushes.Black,-370,-440+i*62);
        }
        b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    }
    static void Paper(){
        string paper=said+".paper.png",camera=said+".camera";File.Delete(paper);File.Delete(camera);
        string Camera(){try{return File.Exists(camera)?string.Join(" ",File.ReadAllLines(camera)):"";}catch(IOException){return "?";}}
        var since=DateTime.UtcNow;string home=Environment.GetEnvironmentVariable("USERPROFILE")!;
        string[] Media()=>Files(home,since).Where(f=>f!=paper && Kind(f)!=null).ToArray();
        var before=Media();
        // The first time it asks, and nothing goes on before the yes.
        Sheet(paper,2.5f,"Pancakes","Serves 4","Ingredients","2 cups flour, sifted","3 eggs","1 cup milk","salt","Method","1. Mix the flour and the eggs in a large bowl.");
        Ask("make a shopping list from the recipe I'm holding up");string asked=Said("Turn the camera on",6000);Thread.Sleep(800);
        Check(asked.Contains("Turn the camera on") && Camera()=="","it asks before the camera goes on: “"+asked+"”");Photo("camera-question");
        Ask("no");Thread.Sleep(2500);Check(Camera()=="","after no the camera stays off: “"+Words("Answer")+"”");
        Ask("make a shopping list from the recipe I'm holding up");Said("Turn the camera on",6000);Ask("yes");string read=Said("I read",25000);
        Check(new[]{"flour","3 eggs","1 cup milk","salt"}.All(x=>read.Contains(x)) && !read.Contains("Mix") && !read.Contains("Serves") && !read.Contains("sifted"),"it shows what goes on the list, and nothing else: “"+read.Replace('\n',' ')+"”");Photo("paper-list");
        Check(Camera().StartsWith("on look look") && Camera().EndsWith("off") && !Camera().Contains("off on"),"the camera went on once and off again: "+Camera());
        Ask("what's on my shopping list?");Thread.Sleep(2500);Check(!Words("Answer").Contains("eggs"),"without a yes nothing is on the list: “"+Words("Answer")+"”");
        File.Delete(camera);Ask("make a shopping list from the recipe I'm holding up");read=Said("I read",25000);Check(read.Contains("I read"),"the second time it looks without asking");
        Ask("yes");string added=Said("I added",8000);Check(added.Contains("I added"),"after yes: “"+added+"”");
        Ask("what's on my shopping list?");string list=Said("eggs",6000);Check(new[]{"flour","eggs","milk","salt"}.All(list.Contains),"they are on the list: “"+list+"”");
        Sheet(paper,-3f,"Dear Rose,","the key is under the blue pot.","Please water the tulips.","Thank you, Sam");
        Ask("read what I'm holding up");string note=Said("blue pot",25000);Check(note.Contains("the key is under the blue pot"),"it reads a note: “"+note.Replace('\n',' ')+"”");
        Sheet(paper,0f);Ask("read what I'm holding up");Check(Said("couldn’t read",25000).Contains("couldn’t read"),"an empty paper: “"+Words("Answer")+"”");
        File.Delete(paper);Ask("read what I'm holding up");string none=Said("camera",12000);Check(none.Contains("don’t see a camera"),"this computer has no camera, and it says so: “"+none+"”");
        Thread.Sleep(500);var kept=Media().Except(before).ToArray();Check(kept.Length==0,"no picture of the paper is kept "+string.Join(", ",kept));
    }
}
