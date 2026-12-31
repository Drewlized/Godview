using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.IO;
using System.Runtime.InteropServices;
using F=System.Windows.Forms;
namespace DrewOrbit;
public static partial class Desktop {
    internal record Mark(Monitor Panel,Point Position,string Text,int Size,Color Ink,bool Line,string Shape="");
    internal static Mark? ReadMark(string cmd,Monitor[]? layout=null,Point? anchor=null){
        if(Intent.IsDiscussion(cmd) || Regex.IsMatch(cmd,@"(?i)\b(?:not|never|instead of|if i|in paint|without|cancel|stop)\b"))return null;
        var note=Regex.Match(cmd,@"(?i)\b(?:add|place|put|leave|show|display|create|write|give me|make)\s+(?:me |a |the |small |big |short |little )*(?:note|callout|label|caption|annotation|message)\s+(?:(?:that |which )?(?:says|reads|reading|saying|with the text|with|for)\s+)?(.{1,140}?)\s+(?:on|at|over)\s+(?=(?:the |my )?(?:monitor|display|screen|left|right|portrait|main|middle|laptop|vertical)\b)");
        var shape=Regex.Match(cmd,@"(?i)\b(?:draw|add|put|place|show|make)\s+(?:me |a |the )*(?:(red|yellow|white|blue|cyan|green) )?(circle|ring|rectangle|box)\b");
        if(note.Success || shape.Success){
            var panel=SelectMonitor(cmd,layout??Monitors(),null);
            if(panel==null)return null;
            var bounds=panel.Bounds;
            var center=new Point(bounds.X+bounds.Width/2,bounds.Y+bounds.Height/2);
            if(note.Success){
                var content=note.Groups[1].Value.Trim(' ','"','“','”');
                if(content.Length==0)throw Error("What should the label say?");
                return new(panel,center,content,36,Color.Cyan,false);
            }
            if(Regex.IsMatch(cmd,@"(?i)\b(around|here|this|that|there|pointer|cursor|mouse)\b")){
                if(anchor==null && layout==null && GetCursorPos(out var cursor))anchor=cursor;
                if(!Regex.IsMatch(cmd,@"(?i)\b(this|that|here|there|pointer|cursor|mouse)\b") || anchor==null || !bounds.Contains(anchor.Value))
                    throw Error("Please point to the spot on the requested display.");
                center=anchor.Value;
            }
            var ink=shape.Groups[1].Value.ToLowerInvariant() switch{"red"=>Color.Red,"white"=>Color.White,"yellow"=>Color.Gold,"blue"=>Color.DeepSkyBlue,"green"=>Color.Lime,_=>Color.Cyan};
            return new(panel,center,"",32,ink,false,Regex.IsMatch(shape.Groups[2].Value,"(?i)circle|ring")?"circle":"rectangle");
        }
        if(Regex.IsMatch(cmd,@"(?i)\b(?:draw|sketch)\b.*\b(?:line|circle|arrow|rectangle|box|square|triangle|oval|ring)\b"))return null;
        cmd=cmd.ToLowerInvariant();
        string q=Regex.Split(cmd,@"(?i)\b(?:actually|i mean|make that|sorry)\b").Last().Trim(' ',',');
        bool moving=Regex.IsMatch(cmd,@"(?i)\b(?:move|bring|take|send|put|slide|guide|park|position|get|shift|go|head|travel)\b") && Regex.IsMatch(cmd,@"(?i)\b(?:cursor|pointer|mouse)\b");
        if(Regex.IsMatch(cmd,@"(?i)\b(?:don't|never|not|how to|click|drag|if i)\b"))return null;
        var label=Regex.Match(cmd,@"(?i)\b(?:show|display|write|draw|put|place|print|say)\s+(?:me |a |the |text |label |in |cyan |white |yellow |big |large |small )*[""“']?(.{1,100}?)[""”']?\s+(?:in cyan |in white )?(?:on|at|over)\b");
        if(!moving && (!label.Success || !Regex.IsMatch(cmd,@"(?i)\b(?:label|text|cyan|yellow|white|hello|write|draw|print|say)\b")))return null;
        var screen=SelectMonitor(q,layout??Monitors(),null);if(screen==null)return null;
        var b=screen.Bounds;
        var p=new Point(b.Left+b.Width/2,b.Top+b.Height*(q.Contains("top")&&!q.Contains("laptop")||q.Contains("upper")?1:q.Contains("bottom")?3:2)/4);
        var xy=Regex.Match(q,@"\bat\s+(\d+)[ ,]+(\d+)");
        if(xy.Success){p=new Point(b.Left+int.Parse(xy.Groups[1].Value),b.Top+int.Parse(xy.Groups[2].Value));if(!b.Contains(p))throw Error("Those pixels are outside the display.");}
        string text=label.Groups[1].Value;
        if(text=="hello" || text=="hello!")text="Hello!";
        return new(screen,p,moving?"":text.Replace("\\n","\n"),cmd.Contains("small")?22:cmd.Contains("big")?52:36,cmd.Contains("white")?Color.White:cmd.Contains("yellow")?Color.Gold:Color.Cyan,cmd.Contains("underline"));
    }
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    internal static void DrawOutline(Graphics g,Mark mark,Rectangle area,float thick=4){
        using var pen=new Pen(mark.Ink,thick);
        if(mark.Shape=="circle")g.DrawEllipse(pen,area);else g.DrawRectangle(pen,area);
    }
    sealed class LabelPlate:LabelSurface{
        internal LabelPlate(Mark m){
            var b=m.Panel.Bounds;
            double scale=ScaleAt(b);
            using var image=Render(m.Text,(int)Math.Round(m.Size*scale),m.Ink,m.Line,Math.Min(b.Width,(int)(960*scale)));
            if(image.Width>b.Width || image.Height>b.Height)throw Error("That label does not fit on the display.");
            var p=Place(b,image.Size,m.Position,false,scale);
            ShowLayer(image,p,7000,true,b);
            var check=new F.Timer{Interval=250};
            check.Tick+=(_,_)=>{if(!Monitors().Contains(m.Panel) || ScaleAt(b)!=scale)Close();};
            FormClosed+=(_,_)=>check.Dispose();check.Start();
        }
    }
    sealed class Plate: F.Form{
        protected override bool ShowWithoutActivation=>true;
        protected override F.CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x080800A0;return c;}}
        internal Plate(Mark m){
            AutoScaleMode=F.AutoScaleMode.None;FormBorderStyle=F.FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=F.FormStartPosition.Manual;
            BackColor=TransparencyKey=Color.Magenta;
            Font=new Font("Segoe UI",m.Size,FontStyle.Bold,GraphicsUnit.Pixel);
            var b=m.Panel.Bounds;var s=F.TextRenderer.MeasureText(m.Text,Font,new Size(b.Width-50,b.Height-50),F.TextFormatFlags.WordBreak);
            double scale=LabelSurface.ScaleAt(b);
            int w=Math.Min(s.Width+36,b.Width),h=Math.Min(s.Height+28,b.Height);
            if(m.Shape!=""){w=GuideLayout.At(scale,m.Shape=="circle"?100:148);h=GuideLayout.At(scale,m.Shape=="circle"?100:88);}
            var r=new Rectangle(Math.Clamp(m.Position.X-w/2,b.Left,b.Right-w),Math.Clamp(m.Position.Y-h/2,b.Top,b.Bottom-h),w,h);
            if(m.Shape!="" && (Math.Abs(r.Left+w/2-m.Position.X)>1 || Math.Abs(r.Top+h/2-m.Position.Y)>1))throw Error("Point farther from the display edge so the shape fits.");
            Bounds=r;
            Paint+=(_,e)=>{var g=e.Graphics;if(m.Shape!=""){int edge=GuideLayout.At(scale,5);DrawOutline(g,m,new Rectangle(edge,edge,Width-2*edge,Height-2*edge),(float)(4*scale));return;}using var plate=new SolidBrush(Color.FromArgb(10,19,32));g.FillRectangle(plate,1,1,Width-2,Height-2);
                F.TextRenderer.DrawText(g,m.Text,Font,new Rectangle(16,9,Width-32,Height-16),m.Ink,F.TextFormatFlags.WordBreak|F.TextFormatFlags.NoPrefix);
                if(m.Line){using var pen=new Pen(Color.Gold,4);g.DrawLine(pen,16,Height-10,Width-16,Height-10);}
            };
            Show();Bounds=r;SetWindowDisplayAffinity(Handle,17);Refresh();
            var timer=new F.Timer{Interval=200};int remaining=35;
            timer.Tick+=(_,_)=>{if(--remaining==0 || !Monitors().Contains(m.Panel))Close();};
            FormClosed+=(_,_)=>timer.Dispose();timer.Start();
        }
    }
    internal static async Task<string> RenderMark(Mark m,CancellationToken ct,Action<string>? log=null){
        ct.ThrowIfCancellationRequested();
        if(!Monitors().Contains(m.Panel))throw Error("Display layout changed. Please try again.");
        string where=$"Display {m.Panel.Number} {m.Panel.Device} {m.Panel.Bounds} requested {m.Position}";
        log?.Invoke(where);
        if(m.Text.Length>0 || m.Shape!=""){
            F.Form f=m.Shape==""?new LabelPlate(m):new Plate(m);
            try{await Task.Delay(130,ct);}
            catch{if(!f.IsDisposed)f.Close();throw;}
            if(f.IsDisposed)throw Error("The overlay closed before placement could be checked.");
            if(!GetWindowRect(f.Handle,out var r)||!m.Panel.Bounds.Contains(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom))||WindowFromPoint(m.Position)==f.Handle){f.Close();throw Error("Overlay placement failed.");}
            log?.Invoke($"overlay {r.Left},{r.Top} .. {r.Right},{r.Bottom} click-through");return (m.Shape==""?"Label":m.Shape)+$" on display {m.Panel.Number}.";
        }
        await Task.Run(()=>MovePointer(0,m.Position,ct),ct);
        ct.ThrowIfCancellationRequested();
        log?.Invoke("overlay "+m.Position);return $"Godview pointer on display {m.Panel.Number}.";
    }
    internal static void Probe(bool model){
        var app=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
        app.Startup+=async (_,_)=>{
            using var file=new StreamWriter(model?"grounding.txt":"displays.txt"){AutoFlush=true};
            long t=Environment.TickCount64;
            void Log(string s)=>file.WriteLine($"{Environment.TickCount64-t}ms {s}");
            try{
                if(model)return;
                foreach(var monitor in Monitors()){
                    using var b=new Bitmap(monitor.Bounds.Width,monitor.Bounds.Height);
                    using(var g=Graphics.FromImage(b))g.CopyFromScreen(monitor.Bounds.Location,Point.Empty,b.Size);
                    var words=(await ScreenText.Read(EncodeView(b,System.Drawing.Imaging.ImageFormat.Png),"")).text;
                    Log($"Display {monitor.Number} game candidate "+(Regex.IsMatch(words,"(?i)mlb|the show")&&Regex.IsMatch(words,"(?i)network error|lost connection")));
                    await RenderMark(ReadMark("write hello on monitor "+monitor.Number)!,default,Log);
                }
                if(!GetCursorPos(out var start))throw Error("No cursor");
                Log("origin "+start);Point last=start;
                foreach(string q in new[]{"bring my mouse to the middle screen","could you slide the pointer over to the upper part of the vertical 4k screen","move the cursor back to my main display","take my mouse to the laptop","return"}){
                    if(!GetCursorPos(out var p)||p!=last)throw Error("Interrupted");
                    Log(q);var m=q=="return"?new Mark(Monitors().First(s=>s.Bounds.Contains(start)),start,"",0,Color.Empty,false):ReadMark(q)!;
                    await RenderMark(m,default,Log);last=m.Position;
                }
                Log("PASS restored");await Task.Delay(1300);
            }catch(Exception e){Log(e.ToString());Environment.ExitCode=1;}
            finally{app.Shutdown();}
        };app.Run();
    }
}

