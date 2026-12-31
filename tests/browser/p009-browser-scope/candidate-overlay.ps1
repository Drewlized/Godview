# Candidate overlay: only the disposable harness copy is modified.
$ErrorActionPreference = 'Stop'
$p = 'artifacts/browser/Wiki.cs'
$s = Get-Content $p -Raw
function Replace-Exact([string]$old,[string]$new) {
    if (!$script:s.Contains($old)) { throw "Candidate base mismatch: $old" }
    $script:s = $script:s.Replace($old,$new)
}
Replace-Exact "Actions.CommandText(text).TrimEnd('!','.','?')" "Actions.CommandText(text)"
# Preserve legacy sentence punctuation only for the two established conversational forms.
Replace-Exact 'string term=m.Groups[1].Value.Trim();' @'
string term=m.Groups[1].Value.Trim();
        if (Regex.IsMatch(q,@"(?i)^(?:in wikipedia,|could you search wikipedia for )"))
            term=term.TrimEnd('!','.','?');
'@
Replace-Exact 'if(boxes.Length==0 || buttons.Length==0)' 'if(boxes.Length!=1 || buttons.Length!=1)'
Replace-Exact 'for(int attempt=0;attempt<4;attempt++)' 'for(int attempt=0;attempt<1;attempt++)'
Replace-Exact 'Press(submit);break;' 'ct.ThrowIfCancellationRequested();Press(submit);break;'
$old = 'return "Wikipedia received the search, but I couldn' + [char]0x2019 + 't verify the result.";'
Replace-Exact $old 'return "I could not verify a Wikipedia search result.";'

# Capture the initial document runtime identity and reject stale or replaced targets.
Replace-Exact 'string original=Val(doc);' 'string original=Val(doc); var originalId=doc.GetRuntimeId();'
Replace-Exact 'if(Val(doc)!=original)break;' 'if(Val(doc)!=original || !doc.GetRuntimeId().SequenceEqual(originalId))break;'
Replace-Exact 'var box=boxes[0];var rect=box.Current.BoundingRectangle;' 'var box=boxes[0];var boxId=box.GetRuntimeId();var rect=box.Current.BoundingRectangle;'
Replace-Exact 'if(Val(doc)!=original)throw Error("Wikipedia moved to another page.");' @'
var live=WikiDoc(h);
        if(live==null || Val(live)!=original || !live.GetRuntimeId().SequenceEqual(originalId))
            throw Error("Wikipedia document changed.");
        ct.ThrowIfCancellationRequested();
'@
Replace-Exact 'ct.ThrowIfCancellationRequested();Press(submit);break;' @'
var current=WikiDoc(h);
        if(current==null || Val(current)!=original || !current.GetRuntimeId().SequenceEqual(originalId))break;
        var freshBoxes=Controls(current,ControlType.Edit,ControlType.ComboBox).Where(e=>!e.Current.IsPassword && !e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)search|find") && e.TryGetCurrentPattern(ValuePattern.Pattern,out var p)&&!((ValuePattern)p).Current.IsReadOnly).ToArray();
        var freshButtons=Controls(current,ControlType.Button).Where(e=>!e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)^search(?: wikipedia)?$")).ToArray();
        if(freshBoxes.Length!=1 || freshButtons.Length!=1 || !freshBoxes[0].GetRuntimeId().SequenceEqual(boxId) || !freshButtons[0].GetRuntimeId().SequenceEqual(submit.GetRuntimeId()) || Val(freshBoxes[0])!=term)break;
        ct.ThrowIfCancellationRequested();Press(freshButtons[0]);break;
'@
Set-Content $p $s -Encoding utf8
