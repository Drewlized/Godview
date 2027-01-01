using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    static readonly BoundedReader credentialReader=new();
    static readonly Regex credentialLabel=new(
        @"\b(?:pass ?(?:word|phrase|code)|(?:pin|otp|totp)\d?|cvv|cvc|2fa|mfa|one time (?:code|pin|password)|"+
        @"(?:verification|verify|security|authentication|authenticator|confirmation|recovery|backup|login|sign in|access|auth|email|sms|two factor|two step|\d digit) (?:code|token)|"+
        @"(?:api|secret|recovery) key|(?:access|refresh|bearer) token|digit \d+ of [4-8])\b|"+
        @"^(?:(?:enter|type) (?:your |the )?)?code(?: (?:field|box|input))?$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool CredentialLabel(string? label){
        if(string.IsNullOrWhiteSpace(label))return false;
        if(label.Length>2048)return true;
        string words=Regex.Replace(label,@"(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," ");
        return credentialLabel.IsMatch(Regex.Replace(words,@"[^\p{L}\p{N}]+"," ").Trim());
    }
    // Only field metadata. Never request a value, text range, selection or image.
    static bool CredentialControl(AutomationElement field){
        var info=field.Current;
        if(info.IsPassword)return true;
        var role=info.ControlType;
        if(role!=ControlType.Edit && role!=ControlType.ComboBox && role!=ControlType.Spinner)return false;
        if(CredentialLabel(info.AutomationId) || CredentialLabel(info.Name) || CredentialLabel(info.HelpText) ||
           CredentialLabel(info.LabeledBy?.Current.Name))return true;
        // Split verification codes often put the label on the enclosing group.
        var parent=TreeWalker.ControlViewWalker.GetParent(field);
        return parent!=null && parent.Current.ControlType==ControlType.Group &&
            (CredentialLabel(parent.Current.AutomationId) || CredentialLabel(parent.Current.Name));
    }
    static bool PriorCredential(nint window,CancellationToken token){
        var thread=GetWindowThreadProcessId(window,out uint pid);
        if(thread==0 || pid==Environment.ProcessId)return false;
        var gui=new FocusInfo{Size=Marshal.SizeOf<FocusInfo>()};
        if(GetGUIThreadInfo(thread,ref gui) && gui.Focus!=0 && GetAncestor(gui.Focus,2)==window){
            var native=AutomationElement.FromHandle(gui.Focus);
            if(CredentialControl(native))return true;
            if(native.Current.ControlType==ControlType.Edit)return false;
        }
        // Browser and WPF fields can share an HWND. Only consider a provider's
        // focused child. An unrelated password box on the page says nothing.
        token.ThrowIfCancellationRequested();
        var root=AutomationElement.FromHandle(window);
        var field=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.HasKeyboardFocusProperty,true));
        return field!=null && !field.Current.IsOffscreen && field.Current.IsEnabled && CredentialControl(field);
    }
    sealed record CredentialState(bool Private);
    // A busy or inaccessible provider can't establish that logging is safe.
    internal static bool CredentialFieldFocused(nint previous=0){
        try{
            nint front=GetForegroundWindow();
            if(front==0 || GetWindowThreadProcessId(front,out uint pid)==0)return true;
            bool bar=pid==Environment.ProcessId;
            if(bar && previous==0)return false;
            var state=credentialReader.TryRead(token=>{
                bool protect;
                if(bar)protect=PriorCredential(previous,token);
                else{
                    var focus=AutomationElement.FocusedElement;
                    protect=focus==null || CredentialControl(focus) || !InWindow(front,focus);
                }
                return new CredentialState(protect || front!=GetForegroundWindow());
            },TimeSpan.FromMilliseconds(180),CancellationToken.None).GetAwaiter().GetResult();
            return state?.Private??true;
        }catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or COMException or
            ArgumentException or UnauthorizedAccessException or NotSupportedException or OperationCanceledException){return true;}
    }
}
