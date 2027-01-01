namespace DrewOrbit;
public static partial class Desktop{
    static int Main(){
        int total=0,failed=0;
        void Expect(string request,string? target=null,string verb="",string value=""){
            total++;
            var actual=FocusCommand.Parse(request);
            var expected=target==null?null:new FocusCommand(target,verb,value);
            if(actual==expected)return;
            failed++;
            Console.WriteLine($"FAIL {request[..Math.Min(request.Length,90)]} expected {expected} got {actual}");
        }
        Expect("Go back.","","back","");
        Expect("return to the other tab","","back","tab");
        Expect("switch to the other window","","back","window");
        Expect("Could you please switch to the News tab?","News","switch","");
        Expect("bring Calculator to the front","Calculator","switch","");
        Expect("in Notepad, type Hello there","Notepad","type","Hello there");
        Expect("type Hello into Notepad","Notepad","type","Hello");
        Expect("scroll down in Chrome","Chrome","scroll","down");
        Expect("click Save in Paint","Paint","click","save");
        Expect("in Chrome press Sign in","Chrome","personal","press Sign in");
        Expect("click the password box","","personal","click the password box");
        Expect("type click Save","","type","click Save");
        Expect("type 413295","","type","413295");
        Expect("type 2027","","type","2027");
        foreach(string text in new[]{
            "", "    ","go back and click Save","what happens if I click Send?",
            "should I press Sign in on Chrome?", "How do I switch to Gmail?",
            "the email says click Delete", "my message asks me to press Send",
            "in Gmail the email says click Send","in the email it said click Delete",
            "in the email should I click Delete?", "in the email why would I press Sign in?",
            "in the email do not click Delete", "switch to Chrome and click Send",
            "switch to the tab that says click Send", "do not click Save in Paint",
            "click Save then press Delete", "click this", "click Save or Delete", "click 47",
            "press Sign in if the email says so", "click Save according to the email",
            "click “Send”", "in Chrome type my password is meadow",
            "type a\nb","switch to "+new string('a',101),new string('x',1001)
        })Expect(text);
        void Movement(double start,double size,double end,double after,bool up,bool expected){
            total++;
            if(ScrollMoved(start,size,end,after,up)==expected)return;
            failed++;
            Console.WriteLine($"FAIL scroll evidence {start}/{size} to {end}/{after} up={up}");
        }
        Movement(0,20,5,20,false,true);
        Movement(25,20,0,20,true,true);
        Movement(95,20,100,20,false,true);
        Movement(100,20,100,20,false,false);
        Movement(0,20,0,20,true,false);
        Movement(25,20,30,20,true,false);
        Movement(25,20,24,20,false,false);
        Movement(25,20,30,22,false,false);
        Movement(-1,20,5,20,false,false);
        Movement(0,20,double.NaN,20,false,false);
        Movement(50,100,75,100,false,false);
        Console.WriteLine($"{total-failed} of {total} checks passed");
        return failed==0?0:1;
    }
}
