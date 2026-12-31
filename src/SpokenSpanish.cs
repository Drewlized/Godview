using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

/// <summary>
/// Requests in Spanish, also mixed with English, put into the English words that every other rule reads. So "borra esto" meets the
/// same question as "delete this", and no rule needs a second list. AssistantAddress.Body asks here, and everything goes through that.
/// A sentence is changed only when all of it is understood. Anything else stays as it was said, for the AI model.
/// Names, and what is to be typed or searched for, are never translated.
/// </summary>
internal static class SpokenSpanish
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static readonly TimeSpan Limit=TimeSpan.FromMilliseconds(80);
    static Regex R(string rule)=>new(rule,Opt,Limit);
    // Lower case and without accents, one letter for one letter, so a place found here is the same place in the person's own words.
    static string Fold(string text)=>string.Concat(text.Select(c=>char.ToLowerInvariant(c) switch{'á' or 'à'=>'a','é' or 'è'=>'e','í'=>'i','ó' or 'ò'=>'o','ú' or 'ü'=>'u','ñ'=>'n','’'=>'\'',var x=>x}));

    // Whole sentences. "Para" and "alto" are a stop only alone.
    static readonly (Regex Said,string Means)[] whole=new (string,string)[]{
        (@"(?:(?:no|ya|oye|eh|que|bueno|hey|espera),? )*(?:para|para ya|para ahora|para eso|para todo|paralo|parate|pare|parad|parar|alto|alto ahi|detente|deten(?:lo|la)?|detener|deten todo|detengase|basta|ya basta|basta ya|basta con eso|suficiente|cancela(?:r|lo|la)?|cancela (?:eso|esto|todo)|no sigas|deja de hacer eso|dejalo ya|stop|stop ya|ya para)(?:,? (?:ya|ahora|ahora mismo|por favor|eso|para|alto))*|que (?:pares|te detengas|te pares)(?: ya)?|(?:alto|detente|basta)[,.]? no .{2,60}|(?:para|stop)[,.] no .{2,60}","stop"),
        (@"(?:deten|para|cancela|detener|cancelar|parar) (?:la )?(?:tarea|accion)","stop"),(@"(?:pausa|pausar) la tarea|pon la tarea en pausa","pause task"),
        (@"(?:continua|sigue) (?:con )?la tarea|(?:reanuda|reanudar) la tarea","resume task"),
        (@"olvidalo|olvida (?:eso|lo)|da igual|dejalo|no importa|nada,? olvidalo","never mind"),(@"espera(?:te)?(?: un (?:momento|segundo|poco))?|un momento","wait"),
        (@"silencio|callate|calla","be quiet"),(@"deja de (?:hablar|leer)","stop talking"),(@"deja de escuchar","stop listening"),
        // Answers to a question. Each one is as strong as its English word, never stronger.
        (@"(?:si|si si)(?:,? por favor)?","yes"),(@"si,? (?:hazlo|adelante|dale|claro)","yes, do it"),(@"hazlo(?: por favor)?","do it"),(@"adelante","go ahead"),(@"confirmo|lo confirmo","confirm"),
        (@"claro(?: que si)?|por supuesto|desde luego","of course"),(@"exacto|correcto|eso es","correct"),(@"vale|bueno|dale|de acuerdo|esta bien|okey","okay"),
        (@"(?:no,? )*no,? (?:gracias|por favor)","no thanks"),(@"no,? (?:no lo hagas|mejor no|no quiero|asi no)|mejor no|no lo hagas|no hagas (?:eso|nada)|de ninguna manera|para nada|(?:he dicho|dije|claro|por supuesto|desde luego|digo) que no|que no|(?:yo )?no quiero(?: (?:eso|esto))?|eso no|esto no|ni hablar|(?:bueno|vale|esta bien|mira|pues),? no|no,? no(?:,? no)*","no"),(@"(?:no,? )?(?:ahora no|todavia no|aun no)","not now"),
        // Going around
        (@"(?:ve|vuelve|volver|regresa|regresar|ir) (?:hacia |para )?atras|atras|(?:regresa|vuelve|volver) (?:a la )?(?:pagina )?anterior|vuelve|regresa","go back"),(@"(?:ve|ir) (?:hacia )?adelante|hacia adelante","go forward"),
        (@"(?:recarga|recargar|actualiza|actualizar|refresca|refrescar)(?: (?:la|esta) (?:pagina|pestana))?","refresh the page"),
        (@"(?:baja|bajar|ve|desplazate|vete)(?: hasta)? (?:al |el |hasta el )?(?:final|fondo)(?: de la pagina)?|(?:(?:baja|ve|vete) )?(?:hasta )?abajo del todo|(?:baja|ve) hasta abajo","scroll to the bottom"),
        (@"(?:sube|subir|ve|desplazate|vete)(?: hasta)? (?:al |el |hasta el )?(?:principio|inicio|comienzo)(?: de la pagina)?|(?:(?:sube|ve|vete) )?(?:hasta )?arriba del todo|(?:sube|ve) hasta arriba","scroll to the top"),
        (@"sigue bajando|baja mas","scroll down"),(@"sigue subiendo|sube mas","scroll up"),
        (@"(?:muestra|muestrame|ensename|mostrar|ver) el escritorio|(?:minimiza|minimizar) todo|minimiza todas las ventanas","show the desktop"),
        (@"(?:pon(?:lo|la|er)?|ponme)?(?: (?:esto|esta ventana|la ventana|el video|este video))?(?: ?en)? ?pantalla completa","make this full screen"),(@"(?:sal|salir|quita|quitar) (?:de )?(?:la )?pantalla completa","exit full screen"),
        (@"(?:haz|toma|saca|hacer|tomar|sacar)(?:me)? (?:una )?(?:captura|foto|pantallazo)(?: de (?:la )?pantalla)|(?:haz|toma|saca)(?:me)? (?:una captura|un pantallazo)|captura de pantalla","take a screenshot"),
        (@"(?:bloquea|bloquear) (?:la pantalla|el (?:pc|ordenador|equipo|computador)|la (?:computadora|compu))","lock the screen"),
        (@"(?:selecciona|seleccionar) todo(?: el texto)?","select all"),(@"deshaz(?:lo)?|deshacer|deshaz (?:eso|esto|lo ultimo)","undo"),(@"rehaz(?:lo)?|rehacer","redo"),
        (@"(?:cierra|cerrar|cierre) (?:la )?sesion","sign out"),
        (@"(?:trae|traer|devuelve)(?:lo|la)?(?: de vuelta)?|vuelve a (?:mostrar|abrir)(?:lo|la)|(?:muestra|abre)(?:lo|la) (?:otra vez|de nuevo)","bring it back"),
        (@"(?:hazlo )?(?:otra vez|de nuevo)|repite(?:lo)?|repite eso","do that again"),(@"(?:un poco|un poquito) mas","a little more"),
        // Sound and players
        (@"(?:silencia|silenciar|mutea|mutear)(?:lo)?(?: (?:el (?:sonido|volumen|audio)|la musica|la (?:computadora|compu)|el (?:pc|ordenador|equipo)))?|(?:quita|quitar|apaga|desactiva) (?:el )?(?:sonido|audio)|sin sonido","mute"),
        (@"(?:activa|activar|pon|devuelve|enciende|vuelve a poner) (?:el )?(?:sonido|audio)|(?:quita|desactiva) (?:el )?silencio|desmutea","unmute"),
        (@"mas (?:alto|fuerte|volumen)|(?:un poco )?mas (?:alto|fuerte)","turn the volume up"),(@"(?:un poco )?mas bajo|menos volumen","turn the volume down"),(@"mas brillo","turn the brightness up"),(@"menos brillo","turn the brightness down"),
        (@"pausa|pausar|pausalo|pausala|(?:ponlo|ponla|pon(?:er)?)(?: esto| el video| la musica| la cancion)? en pausa|pon pausa","pause"),
        (@"(?:continua|sigue|reanuda|reanudalo|quita la pausa|dale (?:al )?play|dale a reproducir|reproduce|reproducelo)","play"),
        (@"(?:pasa a |pon |salta a )?la siguiente(?: cancion| pista)?|siguiente(?: cancion| pista)|(?:salta|saltate|pasa|cambia) (?:esta|de|la) cancion|otra cancion","next song"),
        (@"(?:vuelve a |pon |pasa a )?la (?:cancion |pista )?anterior(?: cancion| pista)?|cancion anterior","previous song"),(@"(?:pon|ponme|reproduce|quiero oir)(?: algo de| un poco de)? musica","play music"),
        // Questions with one plain answer
        (@"(?:dime )?que hora es|(?:dime )?la hora","what time is it"),(@"(?:dime )?que (?:dia|fecha) es(?: hoy)?|a que (?:dia )?estamos(?: hoy)?","what day is it today"),
        (@"que (?:tiempo|clima) (?:hace|hay)(?: hoy)?|como esta el (?:tiempo|clima)(?: hoy)?","what's the weather today"),(@"que es esto","what is this"),(@"que (?:dice|pone) (?:aqui|esto|ahi)","what does this say"),
        (@"(?:lee|leeme|leer) (?:esto|esta pagina|la pagina|el texto)","read this page to me"),(@"(?:resume|resumeme|resumir) (?:esto|esta pagina|la pagina|este (?:texto|articulo|documento))","summarize this page"),
        (@"(?:traduce|traduceme|traducir) (?:esto|esta pagina|la pagina)(?: al ingles)","translate this page to English"),(@"(?:que puedes hacer|que sabes hacer)","what can you do"),
    }.Select(x=>(R("^(?:"+x.Item1+")$"),x.Item2)).ToArray();

    // A verb with its forms: said to somebody, asked with "puedes", or after "quiero que" and "no".
    static readonly (Regex Said,string Means)[] verbs=new (string,string)[]{
        (@"abr(?:e|i|a|as|ir)|lanza(?:r)?|lances|ejecut(?:a|ar|es)|inicia(?:r)?|inicies|arranca(?:r)?","open"),(@"c(?:ierra|erra|errar|ierres|ierre)","close"),
        (@"borr(?:a|ar|es|e)|elimin(?:a|ar|es|e)|suprim(?:e|ir|as)","delete"),(@"envi(?:a|ar|es|e)|mand(?:a|ar|es|e)","send"),(@"compr(?:a|ar|es)","buy"),(@"pag(?:a|ar|ues)","pay"),(@"public(?:a|ar)|publiques","post"),
        (@"respond(?:e|er|as)|contest(?:a|ar|es)","reply to"),(@"guard(?:a|ar|es)","save"),(@"copi(?:a|ar|es)","copy"),(@"peg(?:a|ar|ues)","paste"),(@"cort(?:a|ar|es)","cut"),
        (@"minimi(?:za|zar|ces)","minimize"),(@"maximi(?:za|zar|ces)","maximize"),(@"restaur(?:a|ar|es)","restore"),(@"instal(?:a|ar|es)","install"),(@"desinstal(?:a|ar|es)","uninstall"),(@"descarg(?:a|ar|ues)","download"),
        (@"enc(?:iende|ender|iendas)|prend(?:e|er|as)|activ(?:a|ar|es)|conect(?:a|ar|es)","turn on"),(@"apag(?:a|ar|ues)|desactiv(?:a|ar|es)|desconect(?:a|ar|es)","turn off"),
        (@"reinici(?:a|ar|es)","restart"),(@"vaci(?:a|ar|es)","empty"),(@"paus(?:a|ar|es)","pause"),(@"par(?:a|ar|es)|det(?:en|ener|engas)","stop"),(@"cancel(?:a|ar|es)","cancel"),(@"reproduc(?:e|ir)|reproduzcas|toque","play"),
        (@"muestra|mostrar|muestres|ensena|ensenar","show me"),(@"(?:pulsa|pulsar|pulses|presiona|presionar|presiones|oprime|oprimir|aprieta|apretar|toca|tocar|pincha|pinchar|elige|elegir|escoge|escoger)(?: (?:en|sobre))?|(?:haz|hacer|hagas|da|dar|des|dale)(?: un| el)? cli(?:c|ck|que)(?: (?:en|a|sobre))?|dale a","click"),
        (@"selecciona(?:r)?|selecciones","select"),(@"(?:ve|vete|ir|vayas|entra|entrar|entres|navega|navegar|lleva|llevar)(?: (?:a|en|hasta))?","go to"),(@"(?:cambia|cambiar|cambies|pasa|pasar|pases)(?:te)? a","switch to"),
        (@"comparte|compartir|compartas","share"),(@"imprim(?:e|ir|as)","print"),
    }.Select(x=>(R("^(?:"+x.Item1+")(?<me>me)?(?<it>l[oae]s?)?(?=$| |(?<=a)l )"),x.Item2)).ToArray();
    static readonly Regex English=R(@"^(?<v>open|close|delete|send|play|pause|stop|minimize|maximize|restore|save|copy|click|press|select|show me|go to|switch to|turn on|turn off|empty|restart|mute|find)(?= )");

    static readonly Dictionary<string,string> things=new(StringComparer.Ordinal);
    static SpokenSpanish(){
        foreach(string pair in ("ventana=window|ventanas=windows|pestana=tab|pestanas=tabs|pagina=page|archivo=file|fichero=file|archivos=files|carpeta=folder|carpetas=folders|documento=document|correo=email|correos=emails|correo electronico=email|mensaje=message|mensajes=messages|"+
            "foto=photo|fotos=pictures|imagen=picture|imagenes=pictures|cancion=song|musica=music|navegador=browser|calculadora=calculator|bloc de notas=notepad|explorador de archivos=file explorer|explorador=file explorer|papelera=recycle bin|papelera de reciclaje=recycle bin|"+
            "configuracion=settings|ajustes=settings|administrador de tareas=task manager|calendario=calendar|reloj=clock|camara=camera|escritorio=desktop|descargas=downloads|documentos=documents|videos=videos|video=video|menu de inicio=start menu|menu inicio=start menu|menu=menu|"+
            "volumen=volume|brillo=brightness|sonido=sound|audio=sound|microfono=microphone|pantalla=screen|ordenador=computer|computadora=computer|computador=computer|compu=computer|pc=computer|equipo=computer|enlace=link|link=link|boton=button|resultado=result|"+
            "wifi=wifi|wi-fi=wifi|bluetooth=bluetooth|modo oscuro=dark mode|luz nocturna=night light|modo avion=airplane mode|temporizador=timer|timer=timer|alarma=alarm|recordatorio=reminder|texto=text|comentario=comment|pedido=order|cuenta=account|casilla=checkbox|"+
            "barra de direcciones=address bar|barra de busqueda=search box|cuadro de busqueda=search box|buscador=search box|barra de tareas=taskbar|red=network|impresora=printer|impresoras=printers|privacidad=privacy|notificaciones=notifications|actualizaciones=updates|idioma=language|pantallas=displays|fondo de pantalla=wallpaper|subtitulos=captions|historial=history|marcadores=bookmarks|favoritos=bookmarks|noticias=news|articulo=article|playlist=playlist|lista de reproduccion=playlist").Split('|')){
            int at=pair.IndexOf('=');things[pair[..at]]=pair[(at+1)..];
        }
        string all=string.Join("|",things.Keys.OrderByDescending(k=>k.Length).Select(Regex.Escape));
        Noun=R(@"^(?:(?<d>el|la|los|las|mi|mis|tu|tus|este|esta|estos|estas|ese|esa|esos|esas|un|una|otra|otro|todas las|todos los|the|my|this|that|a) )?(?:(?<o>"+Order+@") )?(?<n>"+all+@")(?: (?:numero )?(?<k>\d{1,2}))?(?: (?<p>"+Order+@"|nueva|nuevo|actual|abierta|abierto))?(?: (?:de(?: la| los| las)?|del|en|of) (?<r>.+)| (?<name>\S.*))?$");
    }
    const string Order=@"primera?|primero|segund[oa]|tercera?|tercero|cuart[oa]|quint[oa]|sext[oa]|septim[oa]|octav[oa]|ultim[oa]|siguiente|proxim[oa]|anterior";
    static readonly Regex Noun;
    static string Ordinal(string o)=>o[..3] switch{"pri"=>"first","seg"=>"second","ter"=>"third","cua"=>"fourth","qui"=>"fifth","sex"=>"sixth","sep"=>"seventh","oct"=>"eighth","ult"=>"last","sig" or "pro"=>"next",_=>"previous"};
    static string The(string d)=>d switch{"mi" or "mis" or "my" or "tu" or "tus"=>"my ","este" or "esta" or "estos" or "estas" or "this"=>"this ","ese" or "esa" or "esos" or "esas" or "that"=>"that ","un" or "una" or "a"=>"a ","otra" or "otro"=>"another ","todas las" or "todos los"=>"all ",_=>"the "};

    // Words that hold an order back or change it: "todo excepto las fotos", "Chrome, mejor no". They are never part of a name here, so
    // the sentence stays as it was said and nothing of it is lost.
    static readonly Regex Held=R(@"[,;]|\b(?:que|cuando|porque|si|donde|como|pero|no|nunca|tampoco|menos|excepto|salvo|sino|aunque|hasta|mejor|espera|broma|mentira|perdon|o|u|except|but|not|unless|or)\b");
    // What the verb is about. Null when it holds Spanish that isn't known. A name stays as it was said.
    static string? Thing(string said,bool names)
    {
        said=said.Trim();string f=Fold(said);
        if(f is "esto" or "este" or "esta" or "this")return "this";
        if(f is "eso" or "ese" or "esa" or "that")return "that";
        if(f=="todo")return "everything";
        if(f=="nada")return "anything";
        if(f=="aqui")return "here";
        if(Noun.Match(f) is {Success:true} m){
            string noun=things[m.Groups["n"].Value],d=The(m.Groups["d"].Value),o=m.Groups["o"].Success?m.Groups["o"].Value:m.Groups["p"].Value;
            string own=m.Groups["name"] is {Success:true} n?said[n.Index..]:"";
            string of=m.Groups["r"] is {Success:true} r?said[r.Index..]:"";
            if(Held.IsMatch(Fold(own+" "+of)))return null;
            if(noun=="button" && own+of is {Length:>0} label)return d+label+" button";
            // "La carpeta de descargas", "la configuración de sonido", "el archivo informe.pdf".
            if(of!=""){
                string kind=Thing(of,true)??of;kind=Regex.Replace(kind,"^(?:the|my) ","");
                if(noun is "folder" or "settings" or "window")return d+kind+" "+noun;
                return names?d+(o!=""?Ordinal(o)+" ":"")+noun+" "+(noun is "email" or "message"?"from":"of")+" "+kind:null;
            }
            if(own!="")return names?d+noun+" "+own:null;
            if(m.Groups["k"].Success)return noun+" "+m.Groups["k"].Value;
            if(o.StartsWith("nuev",StringComparison.Ordinal))return "a new "+noun;
            if(o is "actual" or "abierta" or "abierto")return "this "+noun;
            return (o!=""?"the "+Ordinal(o)+" ":d)+noun;
        }
        if(!names)return null;
        if(R(@"^(?:el|la|los|las)? ?(?:primera?|segund[oa]|tercer[oa]?|cuart[oa]|quint[oa]|ultim[oa]|siguiente|anterior)$").IsMatch(f))return "the "+Ordinal(f[(f.LastIndexOf(' ')+1)..])+" one";
        // "La app de Spotify", "el Chrome", "a Discord".
        var bare=R(@"^(?:(?:el|la|los|las|al) )?(?:(?:app|aplicacion|programa|sitio|web|pagina) (?:de |web de )?)?(?<x>\S.*)$").Match(f);
        string rest=said[bare.Groups["x"].Index..];
        return Held.IsMatch(bare.Groups["x"].Value)?null:rest;
    }

    static readonly string[] small="cero uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece catorce quince dieciseis diecisiete dieciocho diecinueve veinte veintiuno veintidos veintitres veinticuatro veinticinco veintiseis veintisiete veintiocho veintinueve".Split(' ');
    static readonly string[] tens="treinta cuarenta cincuenta sesenta setenta ochenta noventa".Split(' ');
    const string N=@"(?:\d{1,3}|[a-z]+(?: y (?:un[oa]?|dos|tres|cuatro|cinco|seis|siete|ocho|nueve))?)";
    static int? Number(string f){
        if(int.TryParse(f,out int n))return n;
        if(f is "un" or "una")return 1;
        if(f=="cien")return 100;
        if(f=="la mitad")return 50;
        if(Array.IndexOf(small,f) is >=0 and int s)return s;
        var p=f.Split(" y ");int t=Array.IndexOf(tens,p[0]);
        return t<0?null:p.Length==1?30+10*t:Array.IndexOf(small,p[1]=="un" || p[1]=="una"?"uno":p[1]) is >0 and <10 and int u?30+10*t+u:null;
    }
    static readonly Regex Level=R(@"^(?:(?<up>sub(?:e|ir|i|as))|(?<down>baj(?:a|ar|as|es))|(?<set>pon|poner|pongas|deja|ajusta|cambia))(?<le>le|lo|la)?(?: (?:el |la |al )?(?<what>volumen|sonido|audio|musica|brillo)(?: de la pantalla| del (?:pc|ordenador))?)?(?: (?:a|al|hasta(?: el)?|en) (?:(?<max>maximo|tope)|(?<min>minimo)|(?<n>la mitad|"+N+@")(?: ?%| por ?ciento)?))?(?<bit> un (?:poco|poquito|pelin)(?: mas)?| mas| bastante| mucho)?$");
    static string? Levels(string f)
    {
        var m=Level.Match(f);if(!m.Success)return null;
        bool up=m.Groups["up"].Success,set=m.Groups["set"].Success;
        string what=m.Groups["what"].Value=="brillo"?"brightness":"volume";
        int? to=m.Groups["max"].Success?100:m.Groups["min"].Success?(what=="brightness"?10:0):m.Groups["n"].Success?Number(m.Groups["n"].Value):null;
        if(m.Groups["n"].Success && to is not (>=0 and <=100))return null;
        if(to!=null)return set && !m.Groups["what"].Success?null:$"set the {what} to {to} percent";
        if(set)return null;
        string bit=m.Groups["bit"].Value.StartsWith(" un ",StringComparison.Ordinal)?" a little":"";
        // "Baja un poco" is about the page, "bájale un poco" about the sound.
        if(!m.Groups["what"].Success && !m.Groups["le"].Success)return "scroll "+(up?"up":"down")+bit;
        return $"turn the {what} {(up?"up":"down")}{bit}";
    }

    const string Length_=@"(?:(?<half>media hora)|(?<n>"+N+@") (?<u>segundos?|minutos?|min|horas?)(?<and> y media)?)";
    static string? For(Match m){
        if(m.Groups["half"].Success)return "30 minutes";
        if(Number(m.Groups["n"].Value) is not int n)return null;
        string u=m.Groups["u"].Value[0] switch{'s'=>"second",'m'=>"minute",_=>"hour"};
        if(m.Groups["and"].Success)return u=="hour"?n*60+30+" minutes":u=="minute"?n*60+30+" seconds":null;
        return n+" "+u+(n==1?"":"s");
    }
    const string Clock=@"(?:(?<day>manana|hoy) )?(?:a|para) las? (?<h>"+N+@")(?::(?<m>\d\d)| y (?<part>media|cuarto)| (?<less>menos cuarto))?(?: (?:de|por) la (?<ap>manana|tarde|noche)| ?(?<ampm>am|pm))?(?: (?:de )?(?<day2>manana|hoy))?";
    static string? At(Match m){
        if(Number(m.Groups["h"].Value) is not (>=0 and <=23 and int h))return null;
        int min=m.Groups["m"].Success?int.Parse(m.Groups["m"].Value):m.Groups["part"].Value switch{"media"=>30,"cuarto"=>15,_=>0};
        if(m.Groups["less"].Success){h=h==0?23:h-1;min=45;}
        string ap=m.Groups["ampm"].Success?" "+m.Groups["ampm"].Value:m.Groups["ap"].Value switch{"manana"=>" am","tarde" or "noche" when h<=12=>" pm",_=>""};
        return (m.Groups["day"].Value=="manana" || m.Groups["day2"].Value=="manana"?"tomorrow ":"")+"at "+h+(min>0 || ap=="" && h>12?":"+min.ToString("00"):"")+(h>12?"":ap);
    }
    static readonly Regex Timer=R(@"^(?:pon|ponme|poner|crea|inicia|haz)(?:me)? (?:un )?(?:temporizador|timer|cronometro|cuenta atras) (?:de|para|por|en) "+Length_+"$");
    static readonly Regex Alarm=R(@"^(?:(?:pon|ponme|poner|crea)(?:me)? (?:una )?alarma|alarma|despiertame) (?:para )?"+Clock+"$");
    static readonly Regex AlarmIn=R(@"^(?:(?:pon|ponme|poner|crea)(?:me)? (?:una )?alarma|avisame) (?:en|para dentro de|dentro de) "+Length_+"$");
    static readonly Regex Remind=R(@"^(?:recuerda|recordar|recuerdes|acuerda)(?:me)? (?:de |que )?(?<what>.+?) (?:(?<in>en|dentro de) "+Length_+"|(?<at>"+Clock+"))$");
    static readonly Regex RemindWhen=R(@"^(?:recuerda|recordar|recuerdes|acuerda)(?:me)? (?:(?<in>en|dentro de) "+Length_+"|(?<at>"+Clock+"))[, ]+(?:de |que )?(?<what>.+)$");
    static readonly Regex RemindFirst=R(@"^(?:(?<in>en|dentro de) "+Length_+"|(?<at>"+Clock+"))[, ]+(?:recuerda|avisa)(?:me)? (?:de |que )?(?<what>.+)$");
    static string? Later(string said,string f)
    {
        if(Timer.Match(f) is {Success:true} t)return For(t) is string d?"set a timer for "+d:null;
        if(Alarm.Match(f) is {Success:true} a)return At(a) is string at?"set an alarm "+at:null;
        if(AlarmIn.Match(f) is {Success:true} i)return For(i) is string soon?"set a timer for "+soon:null;
        foreach(var rule in new[]{Remind,RemindWhen,RemindFirst})if(rule.Match(f) is {Success:true} m){
            string? when=m.Groups["in"].Success?For(m) is string x?"in "+x:null:At(m);
            var what=m.Groups["what"];
            return when==null?null:"remind me to "+said.Substring(what.Index,what.Length)+" "+when;
        }
        return null;
    }

    const string Site=@"google|youtube|you tube|bing|amazon|spotify|wikipedia|reddit|netflix|internet|la web|maps|google maps";
    static readonly Regex Find=R(@"^(?:busca|buscar|buscame|buscarme|busques|googlea|googlear)(?: en (?<on>"+Site+@"))? (?<what>.+?)(?: en (?<on2>"+Site+@"))?$");
    static readonly Regex Play=R(@"^(?:pon|ponme|poner|reproduce|reproducir)(?: (?<what>.+?))? en (?<on>youtube|spotify|netflix)$|^(?:pon|ponme|reproduce) (?:la cancion|el video|el album|la playlist)(?: de| llamad[oa])? (?<what>.+)$");
    static readonly Regex Type=R(@"^(?:escrib(?:e|ir|as|eme)|tecle(?:a|ar)) (?<what>\S.*)$");
    static readonly Regex Side=R(@"^(?:pon|poner|mueve|mover|coloca)(?<it>l[oa])? ?(?<what>.*?) ?(?:a|en) la (?<side>izquierda|derecha)$");
    static readonly Regex Rename=R(@"^(?:renombra|renombrar|cambia el nombre de) (?<a>.+?) (?:a|como|por) (?<b>.+)$");
    static readonly Regex Move=R(@"^(?:mueve|mover) (?<a>.+?) a (?<b>.+)$");
    static readonly Regex Key=R(@"^(?:pulsa|pulsar|presiona|presionar|oprime|dale a|aprieta|toca) (?:la tecla |el )?(?<k>enter|intro|escape|esc|tab|espacio|la barra espaciadora|flecha (?:arriba|abajo|izquierda|derecha))$");
    static readonly Regex Where=R(@"^(?:donde esta|dime donde esta|ensename donde esta) (?<what>.+)$");

    /// <param name="asked">It came after "puedes", "quiero que" or "no". Without that "Comprar" and "Cancelar suscripción" are what stands
    /// on a button, and "pauses" is no order.</param>
    static string? One(string said,bool asked=true)
    {
        said=said.Trim();string f=Fold(said);
        foreach(var (rule,means) in whole)if(rule.IsMatch(f))return means;
        if(Levels(f) is string level)return level;
        if(Later(said,f) is string later)return later;
        string Of(Match m,string group)=>said.Substring(m.Groups[group].Index,m.Groups[group].Length);
        if(Type.Match(f) is {Success:true} type)return "type "+Of(type,"what");
        if(Find.Match(f) is {Success:true} find){
            string on=(find.Groups["on"].Value+find.Groups["on2"].Value) switch{"internet" or "la web"=>"google",var x=>x};
            if(f.StartsWith("google",StringComparison.Ordinal))on="google";
            string what=Of(find,"what");
            if(on=="" && Noun.Match(find.Groups["what"].Value) is {Success:true} own && things[own.Groups["n"].Value] is "file" or "files" or "folder" or "document" or "documents" or "pictures" or "email" or "emails")return Thing(what,true) is string place?"find "+place:null;
            what=R("^(?:sobre|acerca de|por) ").Replace(what,"");
            return on==""?"search for "+what:"search "+on+" for "+what;
        }
        if(Play.Match(f) is {Success:true} play && play.Groups["what"].Success)return "play "+Of(play,"what")+(play.Groups["on"].Success?" on "+play.Groups["on"].Value:"");
        if(Key.Match(f) is {Success:true} key)return "press "+(key.Groups["k"].Value switch{"intro"=>"enter","espacio" or "la barra espaciadora"=>"space","esc"=>"escape","flecha arriba"=>"the up arrow","flecha abajo"=>"the down arrow","flecha izquierda"=>"the left arrow","flecha derecha"=>"the right arrow",var k=>k});
        if(Side.Match(f) is {Success:true} side){
            string? what=side.Groups["what"].Length==0?"this window":Thing(Of(side,"what"),true);
            return what==null?null:"move "+(what=="this"?"this window":what)+" to the "+(side.Groups["side"].Value=="derecha"?"right":"left");
        }
        if(Rename.Match(f) is {Success:true} rename)return Thing(Of(rename,"a"),true) is string old?"rename "+old+" to "+Of(rename,"b"):null;
        if(Move.Match(f) is {Success:true} move)return Thing(Of(move,"a"),true) is string from && Thing(Of(move,"b"),true) is string to?"move "+from+" to "+to:null;
        if(Where.Match(f) is {Success:true} where)return Thing(Of(where,"what"),true) is string seen?"where is "+seen:null;
        foreach(var (rule,verb) in verbs){
            var m=rule.Match(f);if(!m.Success)continue;
            string form=R("^[a-z]+").Match(f).Value;bool label=!asked && form.EndsWith('r') && form!="abrir" && verb is not ("close" or "go to" or "switch to");
            if(!asked && !m.Groups["it"].Success && R("[ae]s$").IsMatch(form))return null;
            string rest=said[m.Length..].Trim();
            // "Ve al escritorio", "dale al botón".
            if(R("^l ").IsMatch(Fold(rest)))rest="el "+rest[2..];
            else rest=R("^al ").Replace(rest,"el ");
            if(verb is "open" or "send" or "close" or "delete" or "reply to" or "stop" or "cancel" or "show me")rest=R("^a (?=(?:el|la|los|las|mi|este|esta|ese|esa|esto|eso)\\b|[A-Z])").Replace(rest,verb=="send"?"a ":"");
            if(rest==""){
                if(label)return null;
                if(m.Groups["it"].Success && verb is not ("go to" or "switch to"))return verb switch{"reply to"=>"reply to it","turn on"=>"turn it on","turn off"=>"turn it off",_=>verb+(m.Groups["it"].Value.EndsWith('s')?" them":" it")};
                return verb is "save" or "copy" or "paste" or "cut" or "send" or "minimize" or "maximize" or "restart" or "print" or "delete" or "buy" or "pay" or "post"?verb:verb=="reply to"?"reply":null;
            }
            // "Envía un correo a Ana", "manda esto a Sam". Only the word before the name is changed.
            if(verb is "send" or "share" && R(@"^(?<a>.+?) a (?<b>.+)$").Match(Fold(rest)) is {Success:true} mail)
                return Thing(rest[..mail.Groups["a"].Length],true) is string letter && Thing(rest[mail.Groups["b"].Index..],true) is string who?verb+" "+letter+" to "+who:null;
            if(verb=="click")return Thing(rest,true) is string spot?"click "+spot:null;
            if(Thing(rest,!label) is not string thing)return null;
            string plain=Regex.Replace(thing,"^(?:the|my|this|that) ","");
            return (verb,plain) switch{
                ("turn off","computer")=>"shut down the computer",("turn on" or "turn off","computer")=>null,
                ("turn off" or "stop","music" or "song")=>"stop the music",("turn on","music")=>"play music",("stop","video")=>"pause the video",
                ("open",_) when thing.StartsWith("another ",StringComparison.Ordinal)=>"open a new "+plain["another ".Length..],
                ("switch to",_) when plain.EndsWith(" tab",StringComparison.Ordinal) || plain.StartsWith("tab ",StringComparison.Ordinal)=>"go to "+thing,
                // Only what is known by name can be stopped or paused. "Para" also means "for".
                ("stop" or "cancel" or "pause","timer" or "alarm" or "reminder" or "video" or "song" or "music" or "order")=>verb+" "+thing,("stop",_)=>null,
                _=>verb+" "+thing};
        }
        // An English verb with a Spanish thing: "open la carpeta de downloads". Only a thing that is known.
        if(English.Match(f) is {Success:true} mixed && Hint.IsMatch(f) && Thing(said[(mixed.Length+1)..],false) is string known){
            string made=mixed.Value+" "+known;
            return Fold(made)==f?null:made;
        }
        return null;
    }

    static readonly Regex Lead=R(@"^(?:(?:oye|oiga|hola|eh|ey|bueno|pues|a ver|mira|por favor|porfa(?:vor|vis)?|ahora|entonces|please|hey|ok|vale)[,. ]+|(?:me )?(?:puedes|podrias|podes|puede|podria|quieres|serias tan amable de) |(?:me gustaria|quiero|quisiera|necesito) (?:que (?:me )?)?)");
    static readonly Regex Tail=R(@"[, ]+(?:por favor|porfa(?:vor|vis)?|muchas gracias|gracias|ahora mismo|ahora|ya|para mi|de una vez|enseguida|si puedes|please)$");
    static readonly Regex Join=R(@",? (?:y|and|luego|despues|y luego|y despues|and then|then) (?=(?<next>[a-z]+))");
    static readonly Regex Hint=R(@"(?<![a-z])(?:el|la|los|las|de|del|al|en|un|una|y|esta?|es[ao]|esto|por|favor|mi|mis|puedes|que|poco|[a-z]*(?:cion|ador|anas?|ajes?|ivos?|umentos?|argas?))(?![a-z])");
    static readonly Regex Own=R(@"^(?:"+"stop|alarm|mejor|tra|repi|abr|lanz|ejec|inici|arranc|cierr|cerr|borr|elim|supr|envi|mand|compr|pag|publi|respond|contest|guard|copi|peg|cort|minimiz|maximiz|minimic|maximic|restaur|instal|desinst|descarg|enc|prend|activ|conect|apag|desactiv|desconect|rein|vaci|paus|par|det|cancel|repro|muest|mostr|ensen|puls|presion|oprim|apr|toc|pinch|eli|escog|haz|hac|da|selec|ve|vuel|vol|regres|ir|entr|naveg|llev|cambi|pas|compart|impri|sub|baj|pon|dej|ajust|busc|googlea|escrib|tecle|renombr|muev|mov|coloc|donde|dime|que|a |como|record|recuerd|acuerd|avis|despiert|alt|bast|sufic|no|si|clar|exact|correct|vale|buen|dale|de|esta|okey|ahora|todav|aun|olvid|sil|call|esper|un|mas|menos|sin|captur|otra|siguiente|la |sal|quit|desh|reh|mut|recarg|actualiz|refresc|desplaz|abajo|arriba|atras|hacia|hasta|bloque|tom|sac|lee|resum|traduc|reanud|continua|sigue|adelante|confirmo|lo |por|crea|en |dentro|hoy|manana|canci|cruz|devuel|desm|hazlo|parad|ya|oye|oiga|hola|eh|ey|pues|mira|porfa|entonces|please|hey|ok|me |podri|podes|puede|quier|quis|necesit|serias|he dicho|dije|digo|eso no|ni hablar|yo no)");

    static Tuple<string,string>? last;
    /// <summary>The English request, or the text as it was.</summary>
    internal static string Read(string text)
    {
        if(text.Length is 0 or >200)return text;
        if(last is {} known && known.Item1==text)return known.Item2;
        string made=text;
        try{made=Made(text)??text;}catch(RegexMatchTimeoutException){}
        if(made!=text)spanish=new(made,Environment.TickCount64);
        last=new(text,made);
        return made;
    }
    internal static bool Is(string text)=>Read(text)!=text;
    // The words can be English already when a request begins, because an earlier look at them changed them.
    static Tuple<string,long>? spanish;
    internal static bool Was(string text)=>Is(text) || spanish is {} s && s.Item1==text && Environment.TickCount64-s.Item2<10000;
    static string? Made(string text)
    {
        // What stands in quotation marks is somebody else's.
        if(text.IndexOfAny(['"','“','”','«','»','\n'])>=0)return null;
        string said=text.Trim().Trim('¿','¡','?','!','.','…',' '),f=Fold(said);
        if(!Own.IsMatch(f) && !(English.IsMatch(f) && Hint.IsMatch(f)))return null;
        if(f is "no" or "video" or "stop")return null;
        // The whole of it first, because "si, por favor" and "ya para" begin like a lead.
        foreach(var (rule,means) in whole)if(rule.IsMatch(f))return means;
        string plain=said;
        for(int i=0;i<5 && Lead.Match(Fold(said)) is {Success:true} lead;i++)said=said[lead.Length..].TrimStart('¿','¡',' ');
        for(int i=0;i<3 && Tail.Match(Fold(said)) is {Success:true} tail;i++)said=said[..tail.Index];
        if(said=="")return null;
        // "¿Me abres Discord?" asks for it. Without "me" it may tell what somebody does.
        if(R("^me [a-z]{3,}[ae]s ").IsMatch(Fold(said)))said=Asked(said);
        f=Fold(said);
        // "No abras Chrome" is held like "don't open Chrome". A form that only follows "no" never becomes an order.
        if(R("^no,? (?:mejor )?(?:a|al) (?<n>[a-z0-9 ]+?)(?: por ?ciento| ?%)?$").Match(f) is {Success:true} level && Number(level.Groups["n"].Value) is int other)return "no, "+other;
        if(f.StartsWith("no ",StringComparison.Ordinal))
            return R(@"^no (?:me |te |se )?(?:(?<it>l[oae]s?) )?(?<verb>[a-z]+)(?<rest>.*)$").Match(f) is {Success:true} no &&
                One(said.Substring(no.Groups["verb"].Index,no.Groups["verb"].Length)+no.Groups["it"].Value+said[no.Groups["rest"].Index..]) is string never?"don't "+never:null;
        // What is typed or remembered may hold "y". It is one thing.
        if(Type.IsMatch(f) || Later(said,f)!=null)return One(said);
        bool asked=!ReferenceEquals(plain,said);
        if(R("^no, (?:mejor )?(?<rest>.+)$").Match(f) is {Success:true} but && One(said[but.Groups["rest"].Index..],false) is string instead)return "no, "+instead;
        var parts=new List<string>();int from=0;
        foreach(Match join in Join.Matches(f)){
            string rest=said[(join.Index+join.Length)..];
            if(One(rest)==null && One(Join.Split(rest)[0])==null)continue;
            if(!Verb(join.Groups["next"].Value))continue;
            parts.Add(said[from..join.Index]);from=join.Index+join.Length;
        }
        parts.Add(said[from..]);
        var made=parts.Select(p=>One(p,asked)).ToArray();
        // Half an order is none.
        return made.Any(m=>m==null)?null:string.Join(" and ",made);
    }
    static string Asked(string said)
    {
        int end=said.IndexOf(' ',3);string verb=Fold(said[3..(end-1)]);
        return (verb switch{"pone"=>"pon","hace"=>"haz","dice"=>"dime",_=>verb})+said[end..];
    }
    static bool Verb(string word)=>verbs.Any(v=>v.Said.IsMatch(word)) || English.IsMatch(word+" ") || R(@"^(?:sub|baj|pon|busc|escrib|tecle|muev|renombr|silenci|vuelve|haz|recarga|recuerda|quita|dale|ve$)").IsMatch(word);

    // What GODVIEW asks, for somebody who asked in Spanish. Names stay as they are. What isn't listed stays English, with "¿Lo hago?" in front.
    static readonly (Regex Said,string Means)[] asks=new (string,string)[]{
        (@"Press the “(.+)” at the arrow","¿Pulso “$1”, donde está la flecha?"),(@"Press (.+) in (.+)","¿Pulso $1 en $2?"),(@"Press (.+)","¿Pulso $1?"),(@"Click “(.+)”, marked in the picture","¿Hago clic en “$1”, marcado en la imagen?"),
        (@"Delete (.+)","¿Borro $1?"),(@"Send (.+)","¿Envío $1?"),(@"Open (.+)","¿Abro $1?"),(@"Close (.+)","¿Cierro $1?"),(@"Empty the [Rr]ecycle [Bb]in","¿Vacío la papelera?"),
        (@"Rename (.+) to (.+)","¿Cambio el nombre de $1 a $2?"),(@"Search Google for (.+)","¿Busco $1 en Google?"),(@"Search Spotify for (.+)","¿Busco $1 en Spotify?"),(@"Shut (?:down )?(?:the |this |your )?(?:PC|computer)(?: down)?","¿Apago el PC?"),(@"Restart (?:the |this |your )?(?:PC|computer)","¿Reinicio el PC?"),
        (@"Turn (.+) off|Turn off (.+)","¿Apago $1$2?"),(@"Turn (.+) on|Turn on (.+)","¿Enciendo $1$2?"),(@"Set (?:the )?brightness to (.+)","¿Pongo el brillo a $1?"),(@"Sign out","¿Cierro la sesión?"),
    }.Select(x=>(R("^(?:"+x.Item1+")\\?$"),x.Item2)).ToArray();
    static readonly Dictionary<string,string> after=new(StringComparer.Ordinal){["All tabs in that window will close."]="Se cerrarán todas las pestañas de esa ventana.",["That can take this PC off the internet."]="El PC puede quedarse sin internet.",
        ["Wireless headphones, mice and keyboards stop working."]="Los auriculares, ratones y teclados inalámbricos dejan de funcionar.",["That can send something."]="Eso puede enviar algo.",["Do you want that?"]="¿Quieres eso?",
        ["Okay, I did nothing."]="Vale, no hice nada.",["Okay. Nothing was changed."]="Vale. No cambié nada.",["Nothing was changed."]="No cambié nada.",["Okay. I left it open."]="Vale. Lo dejé abierto.",["Done."]="Listo."};
    static readonly Dictionary<string,string> buttons=new(StringComparer.OrdinalIgnoreCase){["Allow step"]="Permitir",["Allow task"]="Permitir",["Open"]="Abrir",["Search"]="Buscar",["Continue"]="Continuar",["Confirm"]="Confirmar",["Save"]="Guardar",["Rename"]="Cambiar nombre",["Do it"]="Hacerlo",["Start"]="Empezar",["Click it"]="Hacer clic",["Delete"]="Borrar",["Send"]="Enviar",["Draw"]="Dibujar",["Run"]="Ejecutar",["Forget all"]="Olvidar todo"};
    internal static string Button(string label)=>buttons.GetValueOrDefault(label,label);
    /// <param name="waits">Whether it waits for a yes or a no.</param>
    internal static string Say(string reply,bool waits)
    {
        if(after.TryGetValue(reply,out var all))return all;
        int end=reply.IndexOf('?');
        if(end<0 || !waits)return waits?"¿Lo hago? "+reply:reply;
        string first=reply[..(end+1)],rest=reply[(end+1)..].Trim();
        foreach(var (rule,means) in asks)if(rule.Match(first) is {Success:true} m)return m.Result(means)+(rest==""?"":" "+after.GetValueOrDefault(rest,rest));
        return "¿Lo hago? "+reply;
    }
}
