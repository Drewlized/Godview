using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// Different words people and programs use for the same picture.
internal static partial class Spot{
    static readonly string[][] SamePicture=[..
        """
        phone, smartphone, mobile, mobile phone, cell phone, handset
        tv, television
        circle, ellipse, oval
        repeat, refresh, reload, loop, sync, circular arrows
        film strip, filmstrip, film, movie, video, video file, video clip
        text, letter, font, type
        paintbrush, paint brush, brush, paint roller
        people, person, user, users, user profile, profile, contact, contacts, avatar
        puzzle, puzzle piece, jigsaw
        shuffle, random, crossed arrows
        magnifying glass, magnifier, search, find, zoom, loupe
        picture, image, photo, photograph, landscape
        gear, gears, cog, cogwheel, settings, preferences, options
        house, home
        speaker, volume, sound, audio, loudspeaker, volume control, mute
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
        heart, like
        camera, snapshot, screenshot
        eye, visibility, visible
        bell, notification, notifications
        """.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(l=>l.Split(", ").Select(Core).Where(w=>w!="").ToArray())];
    // Easily taken for each other when small. Good enough for a question, not for a click.
    static readonly string[][] Alikes=[..
        """
        tv, television, monitor, screen, display, computer
        table, calendar, grid
        guitar, music note, music
        megaphone, speaker, horn
        feather, pen, quill
        book, document, notebook
        dog, cat, pig, animal
        shuffle, crossed scissors, crossed tools
        crop, frame, corner
        stamp, person, user
        """.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(l=>l.Split(", ").Select(Core).ToArray())];
    internal static bool Resembles(string named,string other){
        string a=Core(named),b=Core(other);
        return b!="" && b.Count(c=>c==' ')<=3 && Alikes.Any(g=>g.Contains(a) && g.Any(w=>Holds(b,w)));
    }
    // Only what the name is made of: "the Crop Tool icon" is crop.
    static string Core(string name)=>string.Join(" ",Regex.Matches(Regex.Replace(name.ToLowerInvariant(),@"\b(?:an?|the|icon|icons|symbol|button|sign|logo|tool|insert|toggle|show|open|take|select)\b"," "),@"[\p{L}\p{N}]+").Select(m=>m.Value.Length>4 && m.Value.EndsWith('s') && !m.Value.EndsWith("ss")?m.Value[..^1]:m.Value));
    static bool Holds(string text,string words)=>Regex.IsMatch(text,@"\b"+Regex.Escape(words)+@"\b");
    // Without the model: is this another word for the same picture?
    internal static bool Related(string named,string other){
        string a=Core(named),b=Core(other);
        if(a=="" || b=="" || !SameDetail(named,other))return false;
        if(a==b || Holds(b,a))return true;
        // A long line is an explanation, not a name.
        if(b.Count(c=>c==' ')>3)return false;
        return SamePicture.Any(g=>g.Contains(a) && g.Any(w=>Holds(b,w)));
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
