# The pretend PC of tests/conversation, with programs that have buttons and an AI model that takes the wrong one for some words.
$conversationFolder=(Resolve-Path "$PSScriptRoot/../conversation").Path
. ([scriptblock]::Create([IO.File]::ReadAllText("$conversationFolder/World.ps1").Replace('$PSScriptRoot','$conversationFolder')))
Copy-Item "$PSScriptRoot/Pretend.cs" $work
$code['Popup.cs']=(Get-Code 'Popup.cs').Replace('return SpokenProbe.Model("operate:"+goal,"Planned.");','if(Pretend.Press(goal) is {} press){if(press.Name!="")HistoryStep(traceId,"Click "+press.Kind+" “"+press.Name+"” in Notes - App on Display 1");return press.Answer;}return SpokenProbe.Model("operate:"+goal,"Planned.");')
# In a trial the switch is not read from a file.
$code['Popup.cs']=(Get-Code 'Popup.cs').Replace('if(!check && !fieldMode && !conversationOnly && request==0 && !mine && due==null && guess==null','if(!check && !conversationOnly && request==0 && !mine && due==null && guess==null')
Set-Stub 'LearnTurn.cs' 'internal static (string Kind,string Name)[]? Pressable(' 'return Pretend.Shown();'
Set-Stub 'JobEyes.cs' 'internal static bool JobAllowed(IntPtr h)' 'return true;'
Set-Stub 'ReplyPrivate.cs' 'internal static async Task<bool> MayBePrivate(' 'await Task.CompletedTask;return Pretend.Private;'
Set-Stub 'CloudShare.cs' 'static bool HasPassword(IntPtr h)' 'return Pretend.Password;'
Set-Once 'Flow.cs' 'default:throw new InvalidDataException(turn);' 'case "learn":NewParts.LearnsFromMistakes=x[1]=="on";break; case "password":Pretend.Password=x[1]=="on";break; case "private":Pretend.Private=x[1]=="on";break; case "remove":Pretend.Gone.Add(x[1]);break; case "restart":learnedWords=new(AppPaths.Data("learned.bin"),d=>System.Security.Cryptography.ProtectedData.Protect(d,null,System.Security.Cryptography.DataProtectionScope.CurrentUser),d=>System.Security.Cryptography.ProtectedData.Unprotect(d,null,System.Security.Cryptography.DataProtectionScope.CurrentUser));learnLast=null;break; default:throw new InvalidDataException(turn);'
$code['LearnTurn.cs']=(Get-Code 'LearnTurn.cs').Replace('readonly LearnedStore learnedWords','LearnedStore learnedWords')
Set-Once 'Flow.cs' 'void FreshConversation()=>conversation.Clear();' 'void FreshConversation(){conversation.Clear();learnedWords.Clear();learnLast=null;learnedNow=null;NewParts.LearnsFromMistakes=true;Pretend.Fresh();}'
