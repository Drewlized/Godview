using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed unsafe partial class LiveWindowEyes
    {
        /// <summary>Waiting for a button goes on when the same website shows its next page. All other jobs of live mode end there.</summary>
        internal bool Roams {get;init;}
        /// <summary>For games: each look asks again whether other people or money are part of it.</summary>
        internal bool Game {get;init;}
        string site="";bool known;volatile string cleared="";int silent;
        Condition? named;string[]? namedFor;
        static readonly ControlType[] pressable=[ControlType.Button,ControlType.SplitButton,ControlType.Hyperlink,ControlType.CheckBox,ControlType.RadioButton,ControlType.TabItem,ControlType.MenuItem,ControlType.ListItem,ControlType.Image];

        public IReadOnlyList<LiveControl>? Find(string[] names){
            if(Area() is not {} area)return null;
            SamePage();
            var from=browser?content:root;if(from==null)return null;
            if(named==null || !ReferenceEquals(namedFor,names)){
                var each=names.Select(n=>(Condition)new PropertyCondition(AutomationElement.NameProperty,n,PropertyConditionFlags.IgnoreCase)).ToArray();
                named=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),each.Length==1?each[0]:new OrCondition(each),
                    new OrCondition(pressable.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray()));namedFor=names;
            }
            var list=Listed(from,named,area,40);
            return Area()==area?list:null;
        }
        List<LiveControl> Listed(AutomationElement from,Condition which,Rectangle area,int most){
            var list=new List<LiveControl>();
            using(cache.Activate())
                foreach(AutomationElement e in from.FindAll(TreeScope.Descendants,which)){
                    var c=e.Cached;var p=c.BoundingRectangle;
                    if(p.IsEmpty || p.Width<2 || p.Height<2)continue;
                    var place=new Rectangle((int)p.X,(int)p.Y,(int)p.Width,(int)p.Height);
                    if(!area.Contains(place.X+place.Width/2,place.Y+place.Height/2))continue;
                    place.Offset(-area.X,-area.Y);
                    list.Add(new(c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",place,c.IsEnabled));
                    if(list.Count>=most)break;
                }
            return list;
        }
        public LiveControl? Focus(){
            try{
                var e=AutomationElement.FocusedElement;if(e==null || GetForegroundWindow()!=window)return null;
                var c=e.Current;
                return new(c.IsPassword?"Password":c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",default,c.IsEnabled);
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException){return null;}
        }
        // A score or a clock in the title is no new page.
        static string Lasting(string title)=>Regex.Replace(title,@"[\d:.,\s]+","");
        public bool Cleared()=>cleared==Lasting(Name(window))+" ";
        public string? Private(){
            string title=Lasting(Name(window))+" ";
            if(browser){
                string address=JobAddress(window);
                // While the next page of the same website loads there is none for a moment. Nothing is pressed until it is there.
                if(address.Length==0){cleared="";return ++silent>=6?"I can’t read which page this is any more, so I stopped.":null;}
                if(JobRules.PrivatePage(JobRules.Address(address)) || JobRules.PrivatePage(address))return "This became a sign-in or payment page, so I stopped.";
                string now=Uri.TryCreate(address,UriKind.Absolute,out var uri)?uri.Scheme+"://"+uri.Authority:address;
                if(!known){site=now;known=true;}
                if(now!=site)return "The page went to another website, so I stopped.";
                if(Game && ReactRules.Game(true,address,Name(window),(Controls()??[]).Select(c=>c.Name)) is {} no)return no;
            }else if(Game)return ReactRules.OnlyPages;
            using var limit=new CancellationTokenSource(2500);
            // No answer in that time counts as a password box. A page that is still building itself up gets a second chance, and nothing is pressed meanwhile.
            if(ShowsPassword(window,limit.Token)){
                if(limit.IsCancellationRequested && ++silent<4){cleared="";return null;}
                return "This page asks for a password or a code, or I can’t tell. So I stopped.";
            }
            silent=0;cleared=title;return null;
        }
        public bool Invoke(Point at,string name){
            try{
                for(var (e,i)=(AutomationElement.FromPoint(new(at.X,at.Y)),0);i<6 && e!=null;i++,e=TreeWalker.ControlViewWalker.GetParent(e)){
                    var c=e.Current;
                    if(c.IsPassword || c.ControlType==ControlType.Document || c.ControlType==ControlType.Window)return false;
                    // Whatever carries another name is something else. Only parts without a name of their own are passed.
                    if((c.Name??"").Trim()!=name.Trim()){if((c.Name??"").Trim()!="")return false;continue;}
                    if(!e.TryGetCurrentPattern(InvokePattern.Pattern,out object press)){if(pressable.Contains(c.ControlType))return false;continue;}
                    if(!c.IsEnabled || c.IsOffscreen || GetForegroundWindow()!=window || OnOtherPage)return false;
                    ((InvokePattern)press).Invoke();return true;
                }
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException){}
            return false;
        }
        /// <summary>What the app's own rule about risky windows says to this one press.</summary>
        internal string? Doubt(LiveControl it,IReadOnlyList<LiveControl> items){
            string address=browser?JobAddress(window):"";
            if(browser && address.Length==0)return "I can’t read which page this is.";
            return WindowRisk.Asks(it.Kind,it.Name.Trim(),items.Select(c=>(c.Kind,c.Name)),Name(window),Program(pid),address)?"in this window that needs your own click.":null;
        }
    }
}
