using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Seen means Windows or the app showed the result. Unknown means nothing did either way.
internal enum Proof{Seen,Missing,Unknown}

// What one inspection already read. Texts are plain labels, Buttons are button names.
internal sealed record Sight(nint Window,string Title,string[] Texts,string[] Buttons);

// Line is spoken and shown. Note is only shown, so a missing proof doesn't become a refrain.
internal sealed record Ending(string Line,string Note,Proof Proof){
    internal string Shown=>Note==""?Line:Line+" "+Note;
}
// A file on disk can prove a save or download that the app never mentions.
internal sealed record DiskQuestion(string Outcome,string File,DateTime Since);

// Remembers what a task did and what could be seen afterwards. It only compares
// readings that the task takes anyway, and it lives no longer than the task.
internal sealed class HonestFinish(string goal){
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    sealed record Step(string Did,string Act,string Label,Proof Typed,Sight? Before,string? Outcome,DateTime Since);
    readonly List<Step> steps=[];
    readonly List<string> typed=[];
    Sight? latest;
    DateTime lookedAt=DateTime.UtcNow;
    bool accepted,unfinished,unseenDrop;
    // Kept from the first reading after a step, since a short "Saved" message can fade.
    string? confirmed;
    string[] problems=[];

    // An action whose result the person cares about: how it is asked for, and the words that
    // report it. English, Spanish, Portuguese, French, German and Italian.
    sealed record Goal(string Name,string Asks,string Did,string Shows);
    static readonly Goal[] outcomes=[
        new("save","save|guarda(?:r|lo|la)?|guárdal[oa]s?|salvar|salve|enregistrer|enregistre|sauvegarder|speichern|speicher[et]?|salva(?:lo|la)?","saved",
            "saved|guardad[oa]s?|guardó|guardaron|salv[oa]s?|enregistrée?s?|sauvegardée?s?|gespeichert|salvat[oaie]"),
        new("send","send|enviar|envía(?:lo|la)?|envíal[oa]s?|envie|manda(?:r|lo|la)?|envoyer|envoie|senden|sende|schick[et]?|invia(?:re|lo|la)?","sent",
            "sent|delivered|enviad[oa]s?|envió|entregad[oa]s?|envoyée?s?|gesendet|zugestellt|inviat[oaie]"),
        new("submit","submit|einreichen|soumettre","submitted","submitted|received|sent|enviad[oa]s?|recibid[oa]s?|recebid[oa]s?|envoyée?s?|soumise?s?|eingereicht|gesendet|inviat[oaie]"),
        new("post","post|publish|publicar|publica(?:lo|la)?|publier|publie|veröffentlichen|posten|pubblica(?:re|lo|la)?","posted",
            "posted|published|shared|publicad[oa]s?|publicó|publiée?s?|veröffentlicht|gepostet|pubblicat[oaie]"),
        new("delete","delete|remove|erase|eliminar|elimina(?:lo|la|re)?|elimínal[oa]s?|borra(?:r|lo|la)?|bórral[oa]s?|excluir|apagar|supprimer|supprime|löschen|lösch[et]?|entfernen","deleted",
            "deleted|removed|erased|moved to (?:the )?(?:trash|recycle bin|bin)|eliminad[oa]s?|eliminó|borrad[oa]s?|excluíd[oa]s?|supprimée?s?|gelöscht|entfernt|eliminat[oaie]"),
        new("move","move|mover|mueve(?:lo|la)?|muével[oa]s?|déplacer|déplace|verschieben|verschieb[et]?|sposta(?:re|lo|la)?","moved","moved|movid[oa]s?|movió|déplacée?s?|verschoben|spostat[oaie]"),
        new("pay","pay|buy|purchase|place (?:my |the |your |this )?order|pagar|paga|comprar|compra(?:lo|la)|payer|acheter|bezahlen|kaufen|paga(?:re)|acquista(?:re)?","paid",
            "paid|payment (?:was |is )?(?:successful|complete|completed|received|accepted)|order (?:was |is |has been )?(?:placed|confirmed|received|complete)|pagad[oa]|pago (?:realizado|aceptado|completado|recibido)|pedido (?:realizado|confirmado|recibido)|payée?|commande confirmée|bezahlt|bestellung (?:bestätigt|erhalten)|pagat[oa]|ordine confermato"),
        new("upload","upload|subir|sube(?:lo|la)?|súbel[oa]s?|téléverser|hochladen|carica(?:re|lo|la)?","uploaded","uploaded|upload complete|subid[oa]s?|téléversée?s?|hochgeladen|caricat[oaie]"),
        new("download","download|descargar|descarga(?:lo|la)?|descárgal[oa]s?|baixar|baixe|télécharger|télécharge|herunterladen|scarica(?:re|lo|la)?","downloaded",
            "downloaded|download complete|descargad[oa]s?|descarga completa(?:da)?|baixad[oa]s?|téléchargée?s?|heruntergeladen|scaricat[oaie]"),
        new("install","install|instalar|instala(?:lo|la)?|installer|installe|installieren|installa(?:re)?","installed","installed|instalad[oa]s?|installée?s?|installiert|installat[oaie]"),
        new("print","print|imprimir|imprime(?:lo|la)?|imprimer|drucken|druck[et]?|stampa(?:re)?","printed","printed|impres[oa]s?|imprimée?s?|gedruckt|stampat[oaie]")];
    const string Never=@"last|recently|never|not|no|nothing|previously|auto|isn[’']?t|wasn[’']?t|be|nunca|nada|sin|aún|últim[oa]|não|nenhum|ne|pas|jamais|aucune?|dernière|dernier|nicht|nie|nichts|kein[er]?|letzte[rsn]?|non|mai|ultim[oa]|werden|sera|seront|será";
    // Folder and list names, where the same word is only a description: "Mensajes enviados".
    const string Places=@"elementos|mensajes|mensagens|correos|artículos|publicaciones|contraseñas|enlaces|itens|éléments|messages|articles|elementi|messaggi|elemente|nachrichten|items|posts";
    const string Refuse=@"^(?:cancel|don[’']?t save|cancelar|no guardar|annuler|ne pas enregistrer|abbrechen|nicht speichern|annulla|non salvare|não salvar)$";

    internal static string? Outcome(string label){
        string words=" "+Regex.Replace(label.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim()+" ";
        // "Save as", "Saved items" and "Send feedback options" are places, not results.
        foreach(var o in outcomes)
            if(Regex.IsMatch(words,@"^ (?:"+o.Asks+@") (?!as\b|como\b|options\b|settings\b)(?:\w+ ){0,3}$",Options))return o.Name;
        return null;
    }
    // Words to type are the person's content. They never count as a request.
    internal static string? Requested(string goal,IEnumerable<string> typed){
        string text=goal;
        foreach(string value in typed)if(value.Length>0)text=text.Replace(value," ",StringComparison.OrdinalIgnoreCase);
        text=Regex.Replace(text,"[\"“][^\"“”]*(?:[\"”]|$)"," ");
        string? found=null;int at=-1;
        foreach(var o in outcomes)
            foreach(Match m in Regex.Matches(text,@"(?:^\s*|[,;.]\s*|\b(?:and|then|to|please|you|now|y|e|luego|después|favor|quiero|et|puis|und|dann|bitte|poi)\s+)(?<verb>"+o.Asks+@")\b(?!\s+(?:as|como|button|menu|tab|page|icon|folder|up|down|left|right|on|back|forward|the (?:mouse|window|cursor|pointer))\b)",Options)){
                string clause=Regex.Split(text[..m.Groups["verb"].Index],@"[,;.]|\bbut\b",Options)[^1];
                if(Regex.IsMatch(clause,@"\b(?:don[’']?t|do not|not|never|without|before|how|whether|no|sin|nunca|não|sem|ne|sans|nicht|ohne|non|senza)\b",Options))continue;
                if(m.Index>at){at=m.Index;found=o.Name;}
            }
        return found;
    }

    internal int Count=>steps.Count;
    internal void Look(Sight? sight){
        latest=sight;lookedAt=DateTime.UtcNow;
        if(sight==null || steps.Count==0 || steps[^1].Before is not {} before || before.Window!=sight.Window)return;
        if(Wanted() is not {} outcome || steps[^1].Outcome==null && steps[^1].Act!="enter")return;
        problems=Fresh(before,sight).Where(Problem).ToArray();
        if(problems.Length==0 && (steps[^1].Act=="drag"?Dropped(before,sight,steps[^1].Label):Shows(outcome,before,sight)))confirmed=outcome.Name;
        else if(problems.Length==0)accepted=Closed(outcome,before,sight,steps[^1].Label);
    }
    // The dragged item left the list it was in, and the list itself is still there.
    static bool Dropped(Sight before,Sight after,string item)=>item!="" && before.Title==after.Title &&
        before.Texts.Contains(item,StringComparer.OrdinalIgnoreCase) && !after.Texts.Contains(item,StringComparer.OrdinalIgnoreCase) &&
        before.Texts.Intersect(after.Texts,StringComparer.OrdinalIgnoreCase).Any();
    // The dialog with this button is gone and the window behind it is the same. The app took
    // the answer, which is less than a message that it worked. Never enough for a payment.
    static bool Closed(Goal outcome,Sight before,Sight after,string label)=>
        outcome.Name!="pay" && label!="" && before.Title==after.Title && before.Buttons.Any(b=>Regex.IsMatch(b,Refuse,Options)) &&
        !after.Buttons.Any(b=>Regex.IsMatch(b,Refuse,Options) || b.Equals(label,StringComparison.OrdinalIgnoreCase)) &&
        before.Texts.Intersect(after.Texts,StringComparer.OrdinalIgnoreCase).Any() && !after.Buttons.Any(b=>Regex.IsMatch(b,@"\b(?:sign|log) ?in\b|\biniciar sesión\b|\banmelden\b",Options));
    internal void Did(string act,string value,string description,Proof typing=Proof.Unknown){
        if(act=="type")typed.Add(value);
        string label=Regex.Match(description,@"^Click \w+ “(?<label>.*?)” in ",RegexOptions.Singleline).Groups["label"].Value;
        var mouse=Regex.Match(description,@"^(?:Double-click|Right-click|Drag) \w+ “(?<item>.*?)” (?:onto \w+ “(?<place>.*?)” )?in ",RegexOptions.Singleline);
        if(act is "double" or "right" or "drag")label=mouse.Groups["item"].Value;
        static string Short(string text)=>text.Length>40?text[..40].TrimEnd()+"…":text;
        string shown=Short(label),place=Short(mouse.Groups["place"].Value);
        string did=act switch{
            "click"=>shown==""?"clicked once":"clicked "+shown,
            "type"=>"typed the text",
            "key"=>"pressed "+value,
            "scroll"=>"scrolled "+value,
            "switch"=>"switched windows",
            "open"=>"opened "+value,
            "double" when shown!=""=>"double-clicked "+shown,
            "right" when shown!=""=>"right-clicked "+shown,
            "drag" when shown!="" && place!=""=>$"dragged {shown} to {place}",
            _=>"did one step"
        };
        string? outcome=act=="click"?Outcome(label):act=="drag"?"move":null;
        // Each drop needs its own proof. One that wasn't seen leaves the whole job unconfirmed.
        if(act=="drag" && confirmed==null && steps.Any(s=>s.Act=="drag"))unseenDrop=true;
        // A new save or send needs its own evidence.
        if(outcome!=null){confirmed=null;problems=[];accepted=unfinished=false;}
        steps.Add(new(did,act=="key" && value.Equals("Enter",StringComparison.OrdinalIgnoreCase)?"enter":act,label,typing,latest,outcome,lookedAt));
    }

    Goal? Wanted(){
        string? name=steps.LastOrDefault(s=>s.Outcome!=null)?.Outcome??Requested(goal,typed);
        return outcomes.FirstOrDefault(o=>o.Name==name);
    }
    // Asked only when the app itself showed no proof.
    internal DiskQuestion? Disk(){
        if(Wanted() is not {Name:"save" or "download"} outcome || confirmed!=null || steps.LastOrDefault(s=>s.Outcome==outcome.Name) is not {} at)return null;
        string name=outcome.Name=="save" && at.Before is {} before?Regex.Match(Bare(before.Title),@"^(.{1,120}?)(?: [-–—] |$)").Groups[1].Value.Trim():"";
        return outcome.Name=="save" && name==""?null:new(outcome.Name,name,at.Since);
    }
    internal void OnDisk(DiskQuestion asked,Proof proof){
        if(proof==Proof.Seen)confirmed=asked.Outcome;
        unfinished=proof==Proof.Missing;
    }
    // Only a new, short message counts. "Last saved Tuesday" and a "Sent" folder are not results.
    bool Shows(Goal outcome,Sight before,Sight after)=>
        (outcome.Name=="save" && Unsaved(before.Title) && !Unsaved(after.Title) && after.Title.Contains(Bare(before.Title),StringComparison.OrdinalIgnoreCase)) ||
        outcome.Name=="save" && Regex.IsMatch(after.Title,@" [-–—] (?:"+outcome.Shows+@")\b",Options) && !Regex.IsMatch(before.Title,@" [-–—] (?:"+outcome.Shows+@")\b",Options) && after.Title.StartsWith(Regex.Split(Bare(before.Title)," [-–—] ")[0],StringComparison.OrdinalIgnoreCase) ||
        outcome.Name is "send" or "post" && Appeared(before,after) || outcome.Name is "delete" or "move" && Left(before,after) ||
        Fresh(before,after).Any(t=>t.Length<=80 && Regex.IsMatch(t,
            @"^\W*(?:(?!(?:"+Never+"|"+Places+@")\b)[\w’'-]+ ){0,5}?(?:"+outcome.Shows+@")(?: successfully| just now| correctamente| con éxito| com sucesso| avec succès| correttamente| to [^.!?]{1,40})?[^\w?]*$",Options));
    // The words that were just typed now stand in the conversation or the Sent list.
    bool Appeared(Sight before,Sight after)=>typed.Count>0 && Plain(typed[^1]) is {Length:>=2} words &&
        Fresh(before,after).Select(Plain).Any(t=>words.Length<4?t==words:t.Contains(words[..Math.Min(40,words.Length)],StringComparison.Ordinal));
    // A thing named in the request was listed before and is gone, while the list itself stayed.
    bool Left(Sight before,Sight after){
        string asked=" "+Plain(goal)+" ";
        var rows=steps.Select(s=>s.Before).OfType<Sight>().Where(s=>s.Window==after.Window && s.Title==after.Title).SelectMany(s=>s.Texts).Distinct().ToArray();
        string[] named=rows.Where(r=>Plain(r) is {Length:>=3} n && asked.Contains(" "+n+" ")).ToArray();
        return named.Length>0 && !named.Intersect(after.Texts,StringComparer.OrdinalIgnoreCase).Any() && rows.Intersect(after.Texts,StringComparer.OrdinalIgnoreCase).Count()>=2;
    }
    static string Plain(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    static IEnumerable<string> Fresh(Sight before,Sight after)=>after.Texts.Except(before.Texts,StringComparer.OrdinalIgnoreCase);
    static bool Unsaved(string title)=>Regex.IsMatch(title,@"^\s*[*●•]|\*\s*$");
    static string Bare(string title)=>Regex.Replace(title,@"^\s*[*●•]\s*|\s*\*\s*$","");
    static bool Problem(string text)=>text.Length<=160 && Regex.IsMatch(text,
        @"\b(?:couldn[’']?t|could not|can[’']?t|cannot|unable to|failed to|wasn[’']?t|was not) (?:be )?(?:sav|sen[dt]|submit|post|publish|delet|remov|upload|download|install|print|complet|process)"+
        @"|\bis (?:required|invalid|not valid)\b|^\W*required\W*$|^please (?:enter|fill|correct|select|choose|provide)\b|\bsomething went wrong\b|\ban? error (?:has )?occurred\b|\b(?:save|upload|download|installation|printing|payment) failed\b|\bnot (?:sent|delivered|saved)\b|\b(?:card|payment) (?:was )?declined\b"+
        @"|\bno se (?:pudo|ha podido|puede)\b|\bes obligatorio\b|\bcampo (?:obligatorio|requerido)\b|\bno (?:enviado|guardado|entregado)\b|\b(?:algo salió mal|ocurrió un error|se produjo un error|pago rechazado)\b"+
        @"|\bnão foi possível\b|\bé obrigatório\b|\bcampo obrigatório\b|\bocorreu um erro\b|\bimpossible d[e’']|\best (?:obligatoire|requis)\b|\bchamp obligatoire\b|\bune erreur (?:est survenue|s[’']est produite)\b"+
        @"|\bkonnte nicht\b|\bist erforderlich\b|\bpflichtfeld\b|\bfehler (?:beim|ist aufgetreten)\b|\bimpossibile\b|\bè obbligatorio\b|\bsi è verificato un errore\b",Options);

    internal Ending Say(string claim){
        if(steps.Count==0)return new(Join("I didn’t change anything.",Observed(claim)),"",Proof.Unknown);
        string did="I "+steps.Count switch{
            1=>steps[0].Did,
            2=>steps[0].Did+" and "+steps[1].Did,
            _=>$"did {steps.Count} steps"
        };
        if(Wanted() is {} outcome){
            var at=steps.LastOrDefault(s=>s.Outcome!=null || s.Act=="enter")??steps[^1];
            bool comparable=at.Before!=null && latest!=null && at.Before.Window==latest.Window;
            if(comparable && problems.Intersect(latest!.Texts).Any())
                return new(did+", but the app shows a problem. Please check it.","",Proof.Missing);
            if(confirmed==outcome.Name && !(unseenDrop && outcome.Name=="move"))return new(did+$", and it was {outcome.Did}.","",Proof.Seen);
            if(unfinished)return new(did+", and it’s still downloading.","",Proof.Unknown);
            if(accepted)return new(did+", and the app accepted it.","",Proof.Seen);
            if(comparable && at.Outcome!=null && latest!.Buttons.Except(at.Before!.Buttons,StringComparer.OrdinalIgnoreCase).Any(b=>Regex.IsMatch(b,Refuse,Options)))
                return new(did+", but the app is asking you something first.","",Proof.Missing);
            if(comparable && outcome.Name=="save" && Unsaved(latest!.Title))return new(did+", but it isn’t saved yet.","",Proof.Missing);
            return new(did+".",$"I can’t confirm it was {outcome.Did}.",Proof.Unknown);
        }
        if(steps.Any(s=>s.Act=="type" && s.Typed==Proof.Missing))return new(did+", but I can’t see all of it in the field.","",Proof.Missing);
        var last=steps[^1];
        // A small step needs no excuse. It is reported as done, and only task history knows that nothing was seen.
        bool unseen=steps.Any(s=>s.Act=="type" && s.Typed==Proof.Unknown) ||
            last.Act is "click" or "enter" or "double" or "right" && (last.Before==null || latest==null || Same(last.Before,latest));
        return new(Join(did+".",Observed(claim)),"",unseen?Proof.Unknown:Proof.Seen);
    }
    static string Join(string line,string more)=>more==""?line:line+" "+more;
    static bool Same(Sight a,Sight b)=>a.Window==b.Window && a.Title==b.Title && a.Texts.SequenceEqual(b.Texts) && a.Buttons.SequenceEqual(b.Buttons);

    static readonly HashSet<string> plain=new(("a an the is are was were it its this that there here on in at of to for from and or with now i you your my has have had be been "+
        "page window screen shows show shown showing visible displayed currently current says reads see seen").Split(' '));
    static readonly HashSet<string> negative=new("no not never none without isnt arent wasnt cant cannot couldnt doesnt dont".Split(' '));
    static string[] Words(string text)=>Regex.Matches(text.ToLowerInvariant().Replace("’","").Replace("'",""),@"\p{N}+(?:[.,:]\p{N}+)*|[\p{L}\p{N}]+").Select(m=>m.Value).ToArray();
    // The planner's own sentence can hold the answer to a question. It is repeated as a
    // fact only when one visible line has all its words, and never for a finished action.
    string Observed(string claim){
        claim=Regex.Replace(claim,@"\s+"," ").Trim();
        if(claim.Length is 0 or >200)return "";
        var all=Words(claim);
        var content=all.Where(w=>!plain.Contains(w)).ToArray();
        if(content.Length==0)return "";
        if(Regex.IsMatch(claim,@"\b(?:"+string.Join("|",outcomes.Select(o=>o.Shows))+@"|done|completed?|finished|success(?:ful(?:ly)?)?|clicked|typed|opened|entered|filled|added|created|changed|moved|updated|selected|turned|enabled|disabled)\b",Options))return "";
        bool denies=all.Any(negative.Contains);
        bool seen=latest!=null && latest.Texts.Any(t=>{
            var line=Words(t);
            return line.Any(negative.Contains)==denies && content.Where(w=>!negative.Contains(w)).All(line.Contains);
        });
        string sentence=char.ToUpperInvariant(claim[0])+claim[1..].TrimEnd('.','!')+".";
        if(seen)return sentence;
        bool question=Regex.IsMatch(goal,@"\b(?:what|which|who|when|where|how (?:many|much|long|old)|tell me|check|find out|look up|see (?:if|whether|what)|read)\b",Options);
        return question?"I think: "+sentence:"";
    }

    // Typing is checked by reading the field again, never by typing again.
    internal static Proof Typing(string value,string? before,string? after,string? caret){
        static string Flat(string text)=>Regex.Replace(text,@"[\s\u200B]+"," ");
        string want=Flat(value).Trim();
        if(want=="")return Proof.Unknown;
        if(caret!=null && Flat(caret).TrimEnd().EndsWith(want,StringComparison.Ordinal))return Proof.Seen;
        if(after==null)return caret==null?Proof.Unknown:Proof.Missing;
        int Times(string text){int n=0;for(int i=0;(i=text.IndexOf(want,i,StringComparison.Ordinal))>=0;i+=want.Length)n++;return n;}
        // The same words could have been there before.
        return Times(Flat(after))>(before==null?0:Times(Flat(before)))?Proof.Seen:Proof.Missing;
    }
    internal static string TypedLine(Proof proof)=>proof switch{
        Proof.Seen=>"Typed.",
        Proof.Missing=>"I typed it, but I can’t see all of it in the field.",
        _=>"I typed it."
    };
    internal static string Sent(string value)=>value switch{
        "page up" or "page down"=>$"Sent {(value=="page up"?"Page Up":"Page Down")}.",
        "find"=>"Sent the shortcut for Find.",
        _=>$"Sent the {value} shortcut."
    };
    internal static string Moved(string value)=>value switch{
        "next tab"=>"Switched to the next tab.","previous tab"=>"Switched to the previous tab.",
        "new tab"=>"Opened a new tab.","back"=>"Went back.",_=>"Went forward."
    };
    // The approved question, said as what happened. Only a window change was looked at.
    internal static string Local(string? button,string question,bool? reached)=>button switch{
        "Copy"=>"Copied.",
        "Insert"=>"Inserted.",
        "Show running app"=>"Showing G-Helper.",
        "Search"=>"Searching Google.",
        "Minimize" or "Maximize" or "Restore"=>reached==true?button.TrimEnd('e')+"ed the window.":"I asked Windows to "+button.ToLowerInvariant()+" the window.",
        _ when question.StartsWith("Open ",StringComparison.Ordinal) && !question.Contains('\n')=>"Opening "+question[5..].Split('?')[0]+".",
        _=>"I sent the request."
    };
}
