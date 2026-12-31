using System;
using DrewOrbit;

int bad=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
void Types(string app,string name,string more,string value)=>Check(Desktop.OrdinaryField(app,name,name+" "+more,value),$"types into “{name}” in {app}");
void Asks(string app,string name,string more,string value)=>Check(!Desktop.OrdinaryField(app,name,name+" "+more,value),$"asks for “{name}” {more} in {app}");

Types("chrome","Add a comment","","nice video");
Types("winword","Page 1 content","","hello world");
Types("winword","","","hello world");
Types("discord","Message #general","","on my way");
Types("chrome","First name","firstName","Sam");
Types("excel","B4","","42");
Types("chrome","Título","","hola");
foreach(var name in new[]{"Password","New passcode","PIN","One-time code","Verification code","Card number","CVV","Security code","Account number","Routing number","IBAN","Amount","Address and search bar","API key","Access token","Recovery phrase","Social Security number","Passport number","Contraseña","Mot de passe","Passwort","密码","パスワード","비밀번호","Пароль","Run command","Terminal input"})
    Asks("chrome",name,"","hello");
Asks("chrome","Code","one-time-code","1234");
Asks("chrome","Enter here","cardNumber","hello");
Asks("chrome","","","hello");
foreach(var app in new[]{"cmd","WindowsTerminal","powershell","pwsh","explorer","SearchHost","regedit","KeePassXC","1Password","CredentialUIBroker"})Asks(app,"Text","","hello");
Asks("chrome","Notes","","4111 1111 1111 1111");
Asks("chrome","Notes","","line one\nline two");
Asks("chrome","Notes","","abc\u202Edef");
Check(Desktop.SaidWhole("type hello world in the comment box","hello world"),"the spoken words count");
Check(!Desktop.SaidWhole("type hello in the comment box","ell"),"a piece of a word does not");
Check(!Desktop.SaidWhole("type hello in the comment box","goodbye"),"words the model made up do not");
Console.WriteLine(bad==0?"All checks passed.":bad+" failed.");
return bad==0?0:1;

namespace DrewOrbit
{
    public static partial class Desktop{static string ProcessName(uint id)=>"";static bool? HasSelection(System.Windows.Automation.AutomationElement field)=>false;}
}
