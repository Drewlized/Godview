using System;
using System.Text.RegularExpressions;
namespace DrewOrbit;
internal static class TaskLanguage {
    internal static string Normalize(string raw,string language){
        if(raw.Length>160 || raw.IndexOfAny(new[]{'"','“','”'})>=0)return raw;
        var text=AssistantAddress.Body(raw).Trim().Trim('¿','¡','!','?','.','。','？').ToLowerInvariant();
        if(language is "es" or "auto"){
            var core=Regex.Replace(text,@"^(?:(?:oye|por favor|puedes|podrías|podrias|me puedes|me podrías)[, ]+)+|[, ]+por favor$","");
            if(Regex.IsMatch(core,@"^(?:detente|detén la tarea|cancela la tarea|cancelar la tarea|para ahora|detener la tarea|cancela eso|para la tarea)$"))return "stop";
            if(Regex.IsMatch(core,@"^(?:pausa la tarea|pausar la tarea|pon la tarea en pausa)$"))return "pause task";
            if(Regex.IsMatch(core,@"^(?:continúa con la tarea|continua la tarea|reanuda la tarea|reanudar la tarea|sigue con la tarea)$"))return "resume task";
            if(Regex.IsMatch(core,@"^(?:vuelve atrás|regresa a la página anterior|volver atrás|vuelve a la página anterior)$"))return "go back";
        }
        return raw;
    }
}
