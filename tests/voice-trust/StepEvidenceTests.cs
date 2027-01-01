namespace DrewOrbit;

public partial class Popup
{
    static void StepEvidenceTests(){
        foreach(string label in new[]{
            "classifying request","page choice required","site observed Destination","site timeout Browser","site timeout FocusLost",
            "control requested","control checking input","control observing","control observed","control planned",
            "control planning timed out","control queue cleared",
            "focus verified","focus unavailable","focus choice required","focus launch requested","focus cancelled","focus deferred",
            "scroll verified","scroll unconfirmed","scroll unavailable","scroll cancelled","scroll deferred",
            "not meant for me","read once","full transcript selected","streaming transcript retained",
            "confirmation disagreement","stale decoded confirmation","stale queued review","half-heard correction",
            "third reader differs","part of a sentence held","several requests","speech dispatched",
            "chat reported command","chat read-only","route other sound","route unresolved","direct user control",
            "site dispatch","installed dispatch","launch returned","click execution returned",
            "click destination verified","click destination unconfirmed","response","end","cancelled",
            "follow-up queued depth=3","follow-up declined at capacity","follow-up declined after queue expiry",
            "queued control could not be identified","queued pointer unavailable or changed"
        })Is(StepLog.Kept(label)==label,"safe step kept: "+label);
        foreach(var (input,expected) in new[]{
            ("intent control / PrivateModel","intent control"),("control observed Private title","other step"),
            ("intent app / PrivateModel","intent app"),("intent invented / PrivateModel","intent"),
            ("route site private.invalid","route site"),("route private.invalid","route"),
            ("browser selected Private title","browser selected"),("overlay 12,34 .. 56,78 click-through","overlay"),
            ("dispatch (123,456) host=private.invalid","dispatch"),("verified private.invalid","verified"),
            ("site observed private.invalid","site observed"),("known steps completed 2","known steps"),
            ("early words private transcript","early words"),("action completed Private title","action completed"),
            ("nothing done · Private title","nothing done"),("follow-up queued depth=2 private transcript","follow-up queued"),
            ("not meant for me private transcript","other step"),("response private transcript","response"),
            ("full transcript selected private transcript","full"),("queued Private title","queued")
        })Is(StepLog.Kept(input)==expected,"step redacts variable details: "+expected);
        Is(StepLog.Kept("window sample Private title")==null,"omit periodic window samples");
    }
}
