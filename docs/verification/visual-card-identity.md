# Card title verification

## Visual card identity

[74457ab6ea2efbf52f30f0952b0d7a79a64f0685](https://github.com/Drewlized/Godview/commit/74457ab6ea2efbf52f30f0952b0d7a79a64f0685) updates Desktop.ObserveCards, SameCardLayout and ResolveCard to use CardTitleKey and ResolveCardTitle. Use the same complete accessible label through observation, model selection and dispatch checks. Case and spacing differences are tolerated. Symbols and punctuation are retained. The index and unique title must agree. The comparison does not authorize model-supplied URLs or coordinates.

Popup.Verify covers matching and mismatched indices, repeated titles, an incomplete prefix, C++ versus C#, repeated JSON keys and an unpaired surrogate. [JsonElement.GetString](https://learn.microsoft.com/dotnet/api/system.text.json.jsonelement.getstring) and Context7 .NET Unicode guidance informed malformed-response handling. Invalid text must lead to clarification.

[5aed554dca5efacb19bb304014e2a553e5aafdad](https://github.com/Drewlized/Godview/commit/5aed554dca5efacb19bb304014e2a553e5aafdad) extends tests/CardDrift.cs with two acknowledged changes. The symbol case modifies only the accessible title of the target. The duplicate case changes a competitor to match the target's label. Both retain the original canvas pixels, geometry and destination. The Chrome harness uses duration-driven activation. It checks layout revalidation independently of model quality.

An accessible name can include channel or view metadata absent from the visible heading. Strict matching may ask for clarification in that case. Next measure abstentions on unfamiliar cards with extra accessibility metadata and adjacent advertisements. Use verified separate heading evidence before accepting abbreviated names.

[Windows integration 151](https://github.com/Drewlized/Godview/actions/runs/52746159814) passed all three jobs. [Card verification 21](https://github.com/Drewlized/Godview/actions/runs/52746159801) passed 227 offline checks and 60/60 duration decisions. The [Chrome log](https://github.com/Drewlized/Godview/actions/runs/52746159801/job/163251305625) shows exactly one click on /hit/videos/lake and verified /videos/lake for the stable page. Movement, late movement, rename, duration swap, peer movement, symbol change and duplicate title each produced zero clicks. There were no wrong or unverified actions in these eight cases. P0-08 remains open.

## Two-line linked titles

Before eec8862212865f1b215596c5221082e6989d3cd5, Desktop.WrappedHeading looked for link text in the UI Automation
control view. [Chromium leaves text inside a link out of that view](https://chromium.googlesource.com/chromium/src/+/refs/heads/main/ui/accessibility/platform/ax_platform_node_win.cc),
so a tall two-line title was taken for a second preview and the video was
refused. The check now reads the raw view and skips line breaks.

The hosted layout job had failed since it was added in c95627a. Its log named
caption-wrap and caption-shift at 6a7bce8a72aec8426557fd282504b4cec341eccd.
All six layout cases passed in [run 52764791243](https://github.com/Drewlized/Godview/actions/runs/52764791243), along with the
standard, scaled and offline jobs. These use generated local pages. Real video
sites and other browsers were not tested. CardLabels still reads link text from
the control view, so it can miss a duration written as text inside a link and
rely on OCR.
