using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// Different words people and programs use for the same picture.
internal static partial class SmallIcon{
    static readonly string[][] SamePicture=[..
        """
        phone, smartphone, mobile, mobile phone, cell phone, handset
        tv, television
        circle, ellipse, oval
        repeat, loop
        refresh, reload
        film strip, filmstrip, film, movie, video, video file, video clip
        text, font, type
        paintbrush, paint brush, brush, paint roller
        people, person, user, users
        profile, user profile, avatar
        contact, contacts
        puzzle, puzzle piece, jigsaw
        shuffle, random, crossed arrows
        magnifying glass, magnifier, search, find, zoom, loupe
        picture, image, photo, photograph, landscape
        gear, gears, cog, cogwheel, settings, preferences, options
        house, home
        speaker, volume, sound, audio, loudspeaker, volume control
        globe, world, earth, world globe, planet
        lock, padlock, locked
        eyedropper, dropper, pipette, color picker, colour picker
        scissors, cut
        printer, print
        paint bucket, bucket, bucket fill, fill bucket
        stamp, rubber stamp, clone, clone stamp
        crop, crop tool, crop frame
        table, grid, spreadsheet
        clock, time, watch
        clipboard, paste
        music note, music, musical note
        three dots, more options, more, ellipsis, dots
        play, play button, triangle
        plus, add, plus sign, addition symbol
        headphones, headset, earphones
        gamepad, game controller, controller, joystick
        folder, open folder, file folder
        filter, funnel
        compass, navigator
        omega, special character, special characters, symbol
        question mark, help
        star, favorite, favourite
        next, skip forward, forward, skip to next, fast forward
        previous, skip back, skip backward, back, skip to previous, rewind
        undo, back arrow, curved left arrow, arrow left curved
        redo, forward arrow, curved right arrow
        fullscreen, full screen, expand, maximize
        bulleted list, bullet list, unordered list, bullet point
        numbered list, number list, ordered list
        sun, brightness
        cylinder, drum, barrel, can
        cube, box, 3d box
        link, chain, hyperlink
        calculator, calculate
        cloud, weather
        bookmark, ribbon
        pencil, edit
        feather, quill, feather pen, quill pen, ink and feather
        information, info
        warning, alert, exclamation mark
        snapshot, screenshot
        eye, visibility, visible
        bell, notification, notifications
        """.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(l=>l.Split(", ").Select(Core).Where(w=>w!="").ToArray())];
    // Easily taken for each other when small. Good enough for a question, not for a click.
    static readonly string[][] Alikes=[..
        """
        tv, television, monitor, screen, display, computer
        table, calendar, grid
        repeat, loop, refresh, reload, sync, circular arrows
        speaker, volume, sound, audio, mute
        heart, like, thumbs up
        text, letter, font
        camera, snapshot, screenshot
        people, person, user, users, user profile, profile, contact, contacts, avatar
        guitar, music note, music
        megaphone, speaker, horn
        feather, pen, quill
        book, document, notebook
        dog, cat, pig, animal
        shuffle, crossed scissors, crossed tools
        sun, star, flower, burst
        cube, square, box
        fullscreen, square, frame
        crop, frame, corner
        stamp, person, user
        """.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(l=>l.Split(", ").Select(Core).ToArray())];
    internal static bool Resembles(string named,string other){
        string a=Core(named),b=Core(other);
        // "The left moon", and it shows a moon without saying which way. Another direction would be another icon.
        string plain=Core(SmallIcon.NoDetail(named));
        if(plain!="" && plain!=a && SmallIcon.NoDetail(other)==other && b.Count(c=>c==' ')<=3 && Holds(b,plain))return true;
        return b!="" && b.Count(c=>c==' ')<=3 && Alikes.Any(g=>g.Contains(a) && g.Any(w=>Holds(b,w)));
    }
    // Only what the name is made of: "the Crop Tool icon" is crop.
    static string Core(string name)=>string.Join(" ",Regex.Matches(Regex.Replace(name.ToLowerInvariant(),@"\b(?:an?|the|icon|icons|symbol|button|sign|logo|tool|insert|toggle|show|select)\b"," "),@"[\p{L}\p{N}]+").Select(m=>m.Value.Length>4 && m.Value.EndsWith('s') && !m.Value.EndsWith("ss")?m.Value[..^1]:m.Value));
    static bool Holds(string text,string words)=>Regex.IsMatch(text,@"\b"+Regex.Escape(words)+@"\b");
    // Without the model: is this another word for the same picture?
    internal static bool Related(string named,string other){
        string a=Core(named),b=Core(other);
        if(a=="" || b=="")return false;
        // Here the whole name has to be in the same line, because "back" and "next" are each a part of many names.
        if(SamePicture.Any(g=>g.Contains(a) && g.Contains(b)))return true;
        if(!SameDetail(named,other))return false;
        if(a==b || Holds(b,a))return true;
        // A long line is an explanation, not a name.
        if(b.Count(c=>c==' ')>3)return false;
        // "User profile" is a name of its own and not just another user.
        return !SamePicture.Any(g=>g.Contains(b)) && SamePicture.Any(g=>g.Contains(a) && g.Any(w=>Holds(b,w)));
    }
    // Is the program's own text the name itself? "Add friend" holds "add" and does something else than a plus sign says.
    internal static bool Names(string named,string hint){
        string a=Core(named),b=Core(hint);
        return a!="" && (a==b && SameDetail(named,hint) || SamePicture.Any(g=>g.Contains(a) && g.Contains(b)));
    }
    // The first line up to the explanation or the keys: "Crop Tool" from "Crop Tool: Remove edge areas (Shift+C)".
    internal static string HintName(IReadOnlyList<(string Text,System.Drawing.RectangleF Box)> words){
        if(words.Count==0)return "";
        var first=words.MinBy(w=>w.Box.Top);
        string line=string.Join(" ",words.Where(w=>w.Box.Top<first.Box.Top+first.Box.Height*.7f).OrderBy(w=>w.Box.Left).Select(w=>w.Text.Trim()));
        line=Regex.Replace(Regex.Split(line,@": | \(|\s[-–—]\s|\s{3,}")[0],@"\s+(?:(?:ctrl|shift|alt|strg)\s?\+\s?)*(?:(?:ctrl|shift|alt|strg)\s?\+\s?\S+|F\d{1,2})$","",RegexOptions.IgnoreCase).Trim(' ','.',':','…');
        return line.Length is >1 and <=60 && line.Any(char.IsLetter)?line:"";
    }
}
