using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Draw a red star in Paint". Pure code: the words, the lines of a drawing and where it fits on the canvas.
/// Lines are in a square of 0 to 100, with 0,0 at the top left.
/// </summary>
internal sealed record PaintSketch(string Subject,string[] Known,string Ink,bool Here,bool Pointed,double Size)
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Colors="red|orange|yellow|green|blue|purple|pink|brown|black|gray|grey";

    /// <param name="cmd">The words after Actions.CommandText.</param>
    /// <param name="inPaint">Paint is the window in front.</param>
    internal static PaintSketch? Read(string cmd,bool inPaint)
    {
        if(cmd.Length>200 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        string q=Regex.Replace(cmd.Trim().TrimEnd('.','?','!'),@"\s+"," ");
        if(Regex.IsMatch(q,@"\b(?:don['’]?t|do not|never|without|instead of|how (?:do|to|can)|photoshop|in (?:word|excel|powerpoint)|send|save|email|print|delete|close)\b",Options))return null;
        const string app=@"(?:(?:microsoft|ms) )?paint";
        bool named=false;
        string Strip(string pattern){
            var m=Regex.Match(q,pattern,Options);
            if(m.Success){named=true;return q.Remove(m.Index,m.Length).Trim(' ',',');}
            return q;
        }
        q=Strip(@"^(?:open|start|launch|use|go to) "+app+@",?(?: and then| and| then| to)? (?=(?:draw|sketch|doodle|make|create|paint)\b)");
        q=Strip(@"^in "+app+@",? ");
        q=Strip(@",? (?:in|using|with|on) "+app+@"$");
        if(!named)q=Strip(@" (?:in|using|with) "+app+@"(?= (?:here|on|in)\b)");
        if(!named && !inPaint)return null;
        var draw=Regex.Match(q,@"^(?:(?:draw|sketch|doodle)|(?<weak>make|create|add|put|paint))(?: me)? (?<what>.+)$",Options);
        if(!draw.Success)return null;
        string what=draw.Groups["what"].Value;
        // "Here" means the picture that is open. Only then is an existing canvas used.
        var here=Regex.Match(what,@",? (?:(?<point>(?:right )?(?:here|there)|where i['’]?m pointing|at (?:my|the) (?:mouse|pointer|cursor))|(?:in|on|into|onto|to) (?:this|that|the|my) (?:open |current |same )?(?:picture|drawing|canvas|image|page|painting))$",Options);
        if(here.Success)what=what[..here.Index];
        if(draw.Groups["weak"].Success && !here.Success && !named)return null;
        double size=.7;
        var big=Regex.Match(what,@"\b(?<big>big|large|huge|giant)\b|\b(?:small|little|tiny)\b",Options);
        if(big.Success)size=big.Groups["big"].Success?.92:.35;
        what=Regex.Replace(what,@"\b(?:big|large|huge|giant|small|little|tiny|simple|nice|cute|basic|quick|please|for me|picture of|drawing of|sketch of|outline of)\b"," ",Options);
        var inks=Regex.Matches(what,@"\b(?:"+Colors+@")\b",Options).Select(m=>m.Value.ToLowerInvariant()).Distinct().ToArray();
        what=Regex.Replace(what,@"\b(?:"+Colors+@")\b"," ",Options);
        what=Regex.Replace(Regex.Replace(what,@"\s+"," ").Trim(' ',','),@"^(?:(?:a|an|the|some|my) )+","",Options);
        if(inks.Contains("white") || what.Length is <2 or >90 || Regex.IsMatch(what,@"\b(?:then|and (?:click|open|type|go|press|write))\b",Options))return null;
        var parts=Regex.Split(what,@",? and (?:a |an |the |some )?|, (?:a |an |the |some )?",Options).Select(p=>Shape(p)).ToArray();
        var known=parts.OfType<string>().ToArray();
        return new(what,known.Length==parts.Length && parts.Length<=4?known:[],inks.Length==1?(inks[0]=="grey"?"gray":inks[0]):inks.Length==0?"":"several",here.Success,here.Groups["point"].Success,size);
    }

    static string? Shape(string name)=>Regex.Replace(name.ToLowerInvariant().Trim(),@"^(?:a|an|the|some) ","") switch{
        "star" or "stars"=>"star","heart" or "love heart"=>"heart","house" or "home"=>"house",
        "smiley" or "smiley face" or "smile" or "happy face" or "face" or "smiling face"=>"smiley",
        "arrow"=>"arrow","wave" or "waves" or "wavy line" or "squiggle"=>"wave","sun" or "sunshine"=>"sun","tree" or "trees"=>"tree",
        "flower" or "flowers" or "daisy"=>"flower","cat" or "cat face" or "kitty" or "kitten"=>"cat","fish"=>"fish","car"=>"car","boat" or "sailboat" or "ship"=>"boat",
        "person" or "stick figure" or "stick man" or "stickman" or "man" or "stick person"=>"person","snowman"=>"snowman","cloud"=>"cloud","moon" or "crescent moon" or "crescent"=>"moon",
        "lightning" or "lightning bolt" or "bolt"=>"bolt","spiral" or "swirl"=>"spiral","diamond"=>"diamond",
        "circle" or "ring"=>"circle","square" or "box"=>"square","triangle"=>"triangle","rectangle"=>"rectangle","line" or "straight line"=>"line","cross" or "x"=>"cross","check mark" or "checkmark" or "tick"=>"check",
        _=>null};

    static PointF[] P(params double[] xy)=>Enumerable.Range(0,xy.Length/2).Select(i=>new PointF((float)xy[2*i],(float)xy[2*i+1])).ToArray();
    // Angles in degrees, 0 to the right and 90 down.
    static PointF[] Arc(double x,double y,double rx,double ry,double from=0,double to=360){
        int n=Math.Clamp((int)(Math.Abs(to-from)/360*Math.Max(rx,ry)*1.6),8,72);
        return Enumerable.Range(0,n+1).Select(i=>{double a=(from+(to-from)*i/n)*Math.PI/180;return new PointF((float)(x+rx*Math.Cos(a)),(float)(y+ry*Math.Sin(a)));}).ToArray();
    }
    static PointF[] Along(int n,Func<double,(double X,double Y)> f)=>Enumerable.Range(0,n+1).Select(i=>{var (x,y)=f((double)i/n);return new PointF((float)x,(float)y);}).ToArray();

    internal static readonly string[] Names=["star","heart","house","smiley","arrow","wave","sun","tree","flower","cat","fish","car","boat","person","snowman","cloud","moon","bolt","spiral","diamond","circle","square","triangle","rectangle","line","cross","check"];
    internal static PointF[][] Lines(string shape)=>shape switch{
        "star"=>[Along(10,t=>{double a=(-90+t*360)*Math.PI/180,r=(int)Math.Round(t*10)%2==0?50:20;return (50+r*Math.Cos(a),53+r*Math.Sin(a));})],
        "heart"=>[Along(64,t=>{double a=t*2*Math.PI;return (50+2.9*16*Math.Pow(Math.Sin(a),3),46-2.9*(13*Math.Cos(a)-5*Math.Cos(2*a)-2*Math.Cos(3*a)-Math.Cos(4*a)));})],
        "house"=>[P(12,45,12,96,88,96,88,45),P(4,50,50,8,96,50),P(42,96,42,66,58,66,58,96),P(20,56,34,56,34,70,20,70,20,56),P(66,56,80,56,80,70,66,70,66,56),P(68,24,68,10,78,10,78,34)],
        "smiley"=>[Arc(50,50,46,46),Arc(34,38,4,7),Arc(66,38,4,7),Arc(50,52,27,25,15,165)],
        "arrow"=>[P(4,50,94,50),P(68,26,95,50,68,74)],
        "wave"=>[Along(72,t=>(2+96*t,50-18*Math.Sin(t*6*Math.PI)))],
        "sun"=>[Arc(50,50,22,22),..Enumerable.Range(0,8).Select(i=>{double a=i*Math.PI/4;return P(50+30*Math.Cos(a),50+30*Math.Sin(a),50+48*Math.Cos(a),50+48*Math.Sin(a));})],
        "tree"=>[P(43,98,43,66),P(57,98,57,66),P(50,4,18,36,34,36,10,66,90,66,66,36,82,36,50,4)],
        "flower"=>[..Enumerable.Range(0,6).Select(i=>{double a=i*Math.PI/3;return Arc(50+22*Math.Cos(a),35+22*Math.Sin(a),11,11);}),Arc(50,35,10,10),P(50,66,50,99),Along(20,t=>(50+26*Math.Sin(t*Math.PI)*t,84-20*t))],
        "cat"=>[Arc(50,58,36,34),P(19,41,18,8,40,27),P(60,27,82,8,81,41),Arc(36,52,4,6),Arc(64,52,4,6),P(46,65,54,65,50,70,46,65),Arc(43,70,7,6,0,180),Arc(57,70,7,6,0,180),P(26,66,2,61),P(26,71,2,75),P(74,66,98,61),P(74,71,98,75)],
        "fish"=>[Arc(42,50,38,22),P(78,43,98,28,98,72,78,57),Arc(20,45,2.5,2.5),Arc(28,50,12,14,-60,60)],
        "car"=>[P(18,70,4,70,4,50,22,46,36,28,68,28,82,46,97,51,97,70,86,70),P(36,70,68,70),Arc(27,71,9,9),Arc(77,71,9,9),P(30,46,39,33,51,33,51,46,30,46),P(56,46,56,33,66,33,75,46,56,46)],
        "boat"=>[P(6,70,94,70,78,92,22,92,6,70),P(50,70,50,6),P(54,10,54,62,90,62,54,10),P(46,18,46,62,18,62,46,18)],
        "person"=>[Arc(50,17,13,13),P(50,30,50,64),P(22,44,78,44),P(26,98,50,64,74,98)],
        "snowman"=>[Arc(50,16,13,13),Arc(50,44,17,16),Arc(50,79,22,20),Arc(45,13,1.5,1.5),Arc(55,13,1.5,1.5),P(50,16,62,19,50,20),P(34,40,10,26),P(66,40,90,26)],
        "cloud"=>[[..Arc(27,60,18,18,90,250),..Arc(42,42,20,20,200,310),..Arc(66,46,16,16,240,370),..Arc(78,63,15,15,280,450),new(27,78)]],
        "moon"=>[[..Arc(50,50,45,45,-60,-300),..Arc(74,50,39,39,-267.8,-92.2)]],
        "bolt"=>[P(60,3,22,56,46,56,36,97,78,40,54,40,60,3)],
        "spiral"=>[Along(110,t=>{double a=t*7*Math.PI,r=2+45*t;return (50+r*Math.Cos(a),50+r*Math.Sin(a));})],
        "diamond"=>[P(50,4,88,50,50,96,12,50,50,4)],
        "circle"=>[Arc(50,50,47,47)],"square"=>[P(6,6,94,6,94,94,6,94,6,6)],"triangle"=>[P(50,6,96,92,4,92,50,6)],
        "rectangle"=>[P(3,22,97,22,97,78,3,78,3,22)],"line"=>[P(3,50,97,50)],"cross"=>[P(8,8,92,92),P(92,8,8,92)],"check"=>[P(8,54,38,88,94,12)],
        _=>throw new ArgumentException(shape)};

    internal const string ModelRules="""
Plan a very simple line drawing of the subject. It is drawn with a pen, without fill, in a square from 0,0 (top left) to 100,100 (bottom right).
Respond ONLY with JSON: {"shapes":[["oval",50,40,20,15],["line",10,90,90,90],["box",20,60,60,90],["arc",50,50,20,20,0,180]]}
oval: center x, center y, half width, half height. line: x,y pairs, 2 to 6 points. box: left, top, right, bottom. arc: like oval, then start and end angle in degrees, 0 right, 90 down.
Use 3 to 10 shapes and whole numbers. Large recognizable parts first. No words or letters.
""";
    /// <summary>A drawing planned by the model. Every number is checked, and anything odd means no drawing at all.</summary>
    internal static PointF[][]? FromModel(string json){
        try{
            using var doc=JsonDocument.Parse(json);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object || !doc.RootElement.TryGetProperty("shapes",out var list) || list.ValueKind!=JsonValueKind.Array || list.GetArrayLength() is <1 or >16)return null;
            var lines=new List<PointF[]>();
            foreach(var row in list.EnumerateArray()){
                if(row.ValueKind!=JsonValueKind.Array || row.GetArrayLength() is <5 or >13 || row[0].ValueKind!=JsonValueKind.String)return null;
                var n=new double[row.GetArrayLength()-1];
                for(int i=0;i<n.Length;i++)if(row[i+1].ValueKind!=JsonValueKind.Number || !row[i+1].TryGetDouble(out n[i]) || !double.IsFinite(n[i]) || Math.Abs(n[i])>720)return null;
                PointF[]? line=row[0].GetString() switch{
                    "oval" when n.Length==4 && n[2]>0 && n[3]>0=>Arc(n[0],n[1],n[2],n[3]),
                    "arc" when n.Length==6 && n[2]>0 && n[3]>0=>Arc(n[0],n[1],n[2],n[3],n[4],n[5]),
                    "box" when n.Length==4=>P(n[0],n[1],n[2],n[1],n[2],n[3],n[0],n[3],n[0],n[1]),
                    "line" when n.Length%2==0=>P(n),_=>null};
                if(line==null || line.Any(p=>p.X<-1 || p.Y<-1 || p.X>101 || p.Y>101))return null;
                lines.Add(line);
            }
            // A dot or a single tiny mark is not a drawing.
            var all=lines.SelectMany(l=>l).ToArray();
            return Math.Max(all.Max(p=>p.X)-all.Min(p=>p.X),all.Max(p=>p.Y)-all.Min(p=>p.Y))<25?null:lines.ToArray();
        }catch(JsonException){return null;}
    }

    /// <summary>The largest empty white part of the window. Everything is drawn inside it, so nothing that is there is drawn over.</summary>
    internal static Rectangle Blank(int width,int height,Func<int,int,bool> white,int step=4){
        int columns=width/step,rows=height/step;
        // Every pixel, because a line can be one pixel thin.
        bool All(int left,int top){
            for(int y=top;y<top+step;y++)for(int x=left;x<left+step;x++)if(!white(x,y))return false;
            return true;
        }
        var tall=new int[columns+1];
        var best=Rectangle.Empty;long area=0;
        var stack=new Stack<int>();
        for(int y=0;y<rows;y++){
            for(int x=0;x<columns;x++)tall[x]=All(x*step,y*step)?tall[x]+1:0;
            stack.Clear();
            for(int x=0;x<=columns;x++){
                while(stack.Count>0 && tall[stack.Peek()]>=tall[x]){
                    int top=tall[stack.Pop()],left=stack.Count==0?0:stack.Peek()+1;
                    if((long)top*(x-left)>area){area=(long)top*(x-left);best=new(left*step,(y-top+1)*step,(x-left)*step,top*step);}
                }
                stack.Push(x);
            }
        }
        return best;
    }
    /// <summary>Real points on the screen, or null when there is not enough room.</summary>
    internal static List<Point[]>? Place(PointF[][][] drawings,Rectangle room,double size,Point? center=null){
        const int margin=14;
        var inner=Rectangle.Inflate(room,-margin,-margin);
        if(drawings.Length==0 || inner.Width<90 || inner.Height<90)return null;
        double cell=(double)inner.Width/drawings.Length,side=Math.Min(Math.Min(cell,inner.Height)*size,640);
        if(center is {} c){
            side=Math.Min(side,220*Math.Max(1,size/.7));
            // Around the pointer, and still completely inside the empty part.
            double half=side/2;
            if(c.X-half<inner.Left || c.X+half>inner.Right || c.Y-half<inner.Top || c.Y+half>inner.Bottom)return null;
        }
        if(side<60)return null;
        var lines=new List<Point[]>();
        for(int i=0;i<drawings.Length;i++){
            double left=center is {} at?at.X-side*drawings.Length/2+i*side:inner.Left+cell*i+(cell-side)/2,top=center is {} on?on.Y-side/2:inner.Top+(inner.Height-side)/2;
            foreach(var line in drawings[i]){
                var points=line.Select(p=>new Point((int)Math.Round(left+Math.Clamp(p.X,0,100)*side/100),(int)Math.Round(top+Math.Clamp(p.Y,0,100)*side/100))).ToArray();
                var clean=points.Where((p,n)=>n==0 || p!=points[n-1]).ToArray();
                if(clean.Length>1)lines.Add(clean);
            }
        }
        return lines.Count==0 || lines.Any(l=>l.Any(p=>!inner.Contains(p) && !(p.X<=inner.Right && p.Y<=inner.Bottom && p.X>=inner.Left && p.Y>=inner.Top)))?null:lines;
    }
    internal static bool LooksLike(string ink,Color c)=>ink switch{
        "red"=>c.R>150 && c.G<90 && c.B<90,"orange"=>c.R>200 && c.G is >80 and <190 && c.B<90,"yellow"=>c.R>200 && c.G>180 && c.B<130,
        "green"=>c.G>c.R+40 && c.G>c.B+30,"blue"=>c.B>c.R+50 && c.B>c.G,"purple"=>c.R>80 && c.B>100 && c.G<c.R && c.G<c.B-40,
        "pink"=>c.R>210 && c.B>120 && c.G<c.R-40,"brown"=>c.R is >90 and <200 && c.G<c.R && c.B<c.G,"gray"=>Math.Abs(c.R-c.G)<16 && Math.Abs(c.G-c.B)<16 && c.R is >60 and <210,
        _=>c.R<70 && c.G<70 && c.B<70};
    static (int R,int G,int B) Pure(string ink)=>ink switch{"red"=>(237,28,36),"orange"=>(255,127,39),"yellow"=>(255,242,0),"green"=>(34,177,76),"blue"=>(63,72,204),
        "purple"=>(163,73,164),"pink"=>(255,174,201),"brown"=>(185,122,87),"gray"=>(127,127,127),_=>(0,0,0)};
    /// <summary>The middle of the evenly filled square that is closest to a color, in a picture of Paint's palette. Null when none is.</summary>
    internal static Point? Swatch(int width,int height,Func<int,int,Color> at,string ink){
        const int Side=9;
        Point? best=null;int least=int.MaxValue;var pure=Pure(ink);
        for(int y=0;y+Side<=height;y+=3)
            for(int x=0;x+Side<=width;x+=3){
                var c=at(x,y);
                if(!LooksLike(ink,c))continue;
                int far=Math.Abs(c.R-pure.R)+Math.Abs(c.G-pure.G)+Math.Abs(c.B-pure.B);
                if(far>=least)continue;
                bool even=true;
                for(int i=0;i<Side*Side && even;i++)even=at(x+i%Side,y+i/Side).ToArgb()==c.ToArgb();
                if(!even)continue;
                int r=x,b=y;while(r+1<width && at(r+1,y).ToArgb()==c.ToArgb())r++;while(b+1<height && at(x,b+1).ToArgb()==c.ToArgb())b++;
                best=new((x+r)/2,(y+b)/2);least=far;
            }
        return best;
    }
    /// <summary>What Paint calls the color. The first one that is there is used.</summary>
    internal static string[] InkNames(string ink)=>ink switch{"blue"=>["Blue","Indigo"],"pink"=>["Pink","Rose"],"gray"=>["Gray-50%","Gray","Grey","Gray 50%"],"green"=>["Green","Lime"],""=>["Black"],_=>[char.ToUpperInvariant(ink[0])+ink[1..]]};
}
