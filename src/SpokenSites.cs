using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;
internal static class SpokenSites {
    // Only rewrite a complete positive request for a known destination or app.
    static readonly Regex Open=new(@"^(?:(?:hola|oye|orbit|please|por favor|por favor orbit|s'il te plaît|bitte|per favore|por favor pode)[, ]+)*(?:(?:me )?(?:can you|could you|would you|will you|gustaría que|gustaria que|puedes|podrías|podrias|quiero que|necesito que|pode|poderia|puoi|potresti|peux-tu|pourrais-tu|kannst du|könntest du)(?: por favor| bitte)? )?(?:me llevaras a|me lleves a|abre|abrirme|abrir|ábreme|abras|llevarme a|llévame a|muéstrame|entra en|ve a|abra|apri|aprire|ouvre|ouvrir|öffne|открой|افتح|खोलो|打开|開啟|開いて|open)\s*(?:(?:el sitio de|la página de|la pagina de|el|la|los|las|o|le|il|der|die|das) )?(.+?)(?:[, ]+(?:por favor|para mí|para mi|por gentileza|per favore|s'il te plaît|bitte))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant, System.TimeSpan.FromMilliseconds(60));
    internal static string Normalize(string text){
        if(text.Length>180)return text;
        string s=text.Trim().Trim('¿','¡','?','!','.','。','？').Trim();
        // Ordinary English requests already have a direct route.
        if(Regex.IsMatch(s,@"^open\s",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return text;
        var m=Open.Match(s);
        if(!m.Success)return text;
        var target=m.Groups[1].Value.Replace(" ","");
        var site=Intent.Sites.Keys.FirstOrDefault(k=>string.Equals(k.Replace(" ",""),target,System.StringComparison.OrdinalIgnoreCase));
        var app=site==null?Intent.CanonicalApp(m.Groups[1].Value):null;
        return (site ?? app) is string name?"open "+name:text;
    }
}
