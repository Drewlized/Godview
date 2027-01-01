using System.Windows.Automation;

// The default target provides a fake provider with no value or text API.
// -p:CheckWindowsApi=true compiles against real UIA but exercises only pure labels.
namespace DrewOrbit {
    public static partial class Desktop {
        struct FocusInfo{public int Size;public nint Focus;}
        static nint front=1;
        static nint GetForegroundWindow()=>front;
        static uint GetWindowThreadProcessId(nint window,out uint pid){
            pid=window==2?(uint)Environment.ProcessId:123456789;
            return 1;
        }
        static bool GetGUIThreadInfo(uint thread,ref FocusInfo info){info.Focus=0;return false;}
        static nint GetAncestor(nint window,int relation)=>window;
        static bool InWindow(nint window,AutomationElement element)=>window==front;
        static int passed;
        static void Check(bool ok,string name){
            if(!ok)throw new Exception(name);
            passed++;
        }
        static void Main(){
            foreach(string label in new[]{"Password","Current password","newPassword","pass_code","verification-code",
                "one-time code","otpInput","OTPCode","otp2","mfa_code","2FA","Two-factor code","PIN","Security Code",
                "access_token","Enter your code","6 digit code","Code","Digit 2 of 6","API key"})
                Check(CredentialLabel(label),"missing credential label: "+label);
            foreach(string label in new[]{"Compose","Search","Code editor","Zip code","Country code","Address","Message","Spinning",""})
                Check(!CredentialLabel(label),"ordinary label: "+label);
#if !WINDOWS
            void Focus(AutomationElement field)=>AutomationElement.FocusedElement=field;
            Focus(new(){IsPassword=true,ThrowOnName=true});
            Check(CredentialFieldFocused(),"password flag short-circuits metadata");
            Focus(new(){Name="Message"});
            Check(!CredentialFieldFocused(),"ordinary edit");
            Focus(new(){AutomationId="verificationCode"});
            Check(CredentialFieldFocused(),"identifier only");
            Focus(new(){LabeledBy=new(){Name="One-time passcode"}});
            Check(CredentialFieldFocused(),"associated label");
            Focus(new(){Parent=new(){ControlType=ControlType.Group,Name="Enter your code"}});
            Check(CredentialFieldFocused(),"split code field");
            Focus(new(){ControlType=ControlType.Button,Name="Change password"});
            Check(!CredentialFieldFocused(),"ordinary button");
            Focus(new(){ThrowOnName=true});
            Check(CredentialFieldFocused(),"provider failure keeps the turn private");
            front=2;
            AutomationElement.Children=[new(){Name="Verification code",IsOffscreen=true,HasKeyboardFocus=true},new(){Name="Search"}];
            Check(!CredentialFieldFocused(1),"hidden editor is ignored");
            AutomationElement.Children=[new(){IsPassword=true,ThrowOnName=true},new(){Name="Search",HasKeyboardFocus=true}];
            Check(!CredentialFieldFocused(1),"unrelated visible password field is ignored");
            AutomationElement.Children=[new(){Name="OTP",HasKeyboardFocus=true}];
            Check(CredentialFieldFocused(1),"previous window when bar owns focus");
            front=0;
            Check(CredentialFieldFocused(),"foreground unavailable");
#endif
            Console.WriteLine($"{passed} checks passed");
        }
    }
}

#if !WINDOWS
namespace System.Windows.Automation{
    enum ControlType { Edit,ComboBox,Spinner,Group,Button }
    class ElementNotAvailableException:Exception;
    enum TreeScope { Descendants }
    sealed record PropertyCondition(object Property,bool Value);
    sealed class TreeWalker{
        internal static readonly TreeWalker ControlViewWalker=new();
        internal AutomationElement? GetParent(AutomationElement field)=>field.Parent;
    }
    sealed class AutomationElement{
        internal static AutomationElement? FocusedElement;
        internal static readonly object HasKeyboardFocusProperty=new();
        internal static AutomationElement[] Children=[];
        internal bool HasKeyboardFocus;
        internal AutomationElement? FindFirst(TreeScope scope,PropertyCondition filter)=>
            Children.FirstOrDefault(c=>filter.Property==HasKeyboardFocusProperty && c.HasKeyboardFocus==filter.Value);
        internal static AutomationElement FromHandle(nint h)=>new();
        internal AutomationElement Current=>this;
        internal AutomationElement? LabeledBy,Parent;
        internal bool IsPassword,IsOffscreen,ThrowOnName,IsEnabled=true;
        internal ControlType ControlType;
        string name="";
        internal string Name{get=>ThrowOnName?throw new ElementNotAvailableException():name;init=>name=value;}
        internal string AutomationId="",HelpText="";
    }
}
#endif
