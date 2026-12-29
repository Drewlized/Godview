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

Set-Content $p $s -Encoding utf8
