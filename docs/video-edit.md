# Editing a video by request

GODVIEW makes a new video file beside the original. The original is only read. Nothing leaves the PC. Off by default: `ORBIT_VIDEO_EDIT=1` switches it on.

## What can be said

Choose the video in File Explorer, or say it while the last edited video is playing. Several wishes fit in one sentence: "cut the silences, add a title that says My build, and add captions".

With a player in front, its window title has to name the edited video. If the title names nothing, short wishes such as "make it shorter" count until the video could have been watched once and five minutes more. "Play music in the background" is a wish to hear it, unless a video and a song are both chosen.

| Wish | Examples |
|---|---|
| Pauses | "cut the silences", "put the pauses back" |
| Look | "make it punchier", "more energetic", "calmer", "easier to follow" |
| Title | "add a title that says …", also "for 5 seconds", "at 12 seconds", "at the end" |
| Captions | "add captions", "remove the captions" |
| Music | choose the video and a song together: "put this music under it", then "make the music quieter" |
| Zooms | "add zooms", "remove the zooms" |
| Next version | "make it shorter", "undo that" |

A look sets the pace, the zooms, how a title moves and how loud the music is. It also makes a title from words that are really said in the video; without good ones there is none. A look never brings its own music.

## How it works

- `VideoEdit` (`src/VideoEdit.cs`) is the edit list. Each wish changes one line of it, and the video is made again from the original, so no version loses quality. "Shorter" first cuts pauses closer, then speeds up a little, at most by a quarter.
- `VideoEditor` (`src/VideoEditor.cs`) finds pauses, writes captions with GODVIEW's own speech model, runs ffmpeg and checks length, size, sound and both ends of the result before it is saved.
- The graphics card's encoder comes first (NVIDIA, AMD, Intel), then Windows' own, then OpenH264. Each proves itself on a tiny video. If a job fails with the card, it is tried without it.
- `VideoEditTurn.cs` finds the video, asks before the one download, opens the result and puts "undo that" in place. Undo goes back to the version before and deletes nothing.

## Limits

Videos up to an hour. The first sound track only. HDR becomes normal colours. At most 800 pauses, the longest ones. The beat of the music is not detected, and GODVIEW doesn't look at the picture, so it can't choose the best scene or zoom on a thing. The versions are forgotten when GODVIEW closes; the files stay.

## FFmpeg and its license

GODVIEW uses [FFmpeg](https://ffmpeg.org) 9.1 as a separate, unchanged program, downloaded once from [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds/releases/tag/autobuild-2026-11-30-12-45) and checked against a fixed fingerprint. It is the LGPL build: without x264, x265 and other GPL parts. Its license (LGPL version 3 or later) is saved beside it, and its source is FFmpeg's own at commit `b19b76de55`, with the build scripts at the address above.

A sold GODVIEW may use it this way. It should then name FFmpeg and the LGPL in its about page or terms, and link to the source. H.264 and AAC are also covered by patents: before selling, ask a lawyer whether that needs a license. The encoder of the graphics card or of Windows is preferred partly for that reason.

Tests: `tests/video-edit`. `dotnet run` checks the rules, `-- render <ffmpeg folder>` makes real videos from a clip of its own, `-- pc` does all of it on a Windows PC and measures the speed.
