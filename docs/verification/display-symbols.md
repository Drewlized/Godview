# P0-07 · Signed and symbolic text on displays

At 38ef3e5e858b48e22ce539eb630597cf1ddaee5e, FindOnDisplays passes the
requested label through to the local display search. DisplayPhrase.Key
preserves signs, currency, percent, decimal and time separators, plus and
hash symbols. Previously VideoGoal.Clean reduced both “−42” and “42” to
the same text, and “C++” to one letter. A single exact digit is now
eligible for a guide. The display guide does not authorize a click.

DetailReader.ReadCore uses DisplayPhrase.MatchEnd only for ReadDisplay.
[Windows OCR line words](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrline.words)
remain indexed to their original boxes so a split sign or unit contributes
to the full crop and its freshness check. Existing action lookup retains
its previous matching path.

On Linux with .NET 10 after restore, run
`dotnet run --project tests/live-capture -c Release --no-restore`.
121 assertions passed including 19 new phrase checks. The initial
adjacent signed and unsigned case failed because a following signed
value was read as part of its neighbor. The corrected matcher accepts
the separate signed value. Tests include split symbols, Unicode minus,
decimal comma, duplicate labels and single digits.

This tests recognized word sequences. OCR may omit a sign, misread
a separator or split digits. The added Windows Verify case renders
425 and -425 on different rows and allows abstention while rejecting
a wrong row. Next run Windows Offline.ps1 and measure signed-label
recall and false matches across fonts, languages and display scales.

Windows Release cross-build passed with zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`.
