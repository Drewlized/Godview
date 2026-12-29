# R35 verification and next work

This build retains the Godview design, separate Windows input and page-action paths, and local speech. An installed production copy requires separately provisioned runtime assets. No personal data is needed to run the offline suite.

## Verified in development

* The offline test script passed 121 checks. A separate speech harness passed 51 checks on how streaming and final transcripts are combined. Synthetic speech still misheard some names. Real microphone accuracy is unmeasured for this release.
* Disposable Chrome with a local video grid reproduced a request to play a pointed video while the address bar held focus. The original rejected the gap between the image and caption. The changed build opened the intended title, ignored a separate control, opened a card by view count, upload age or channel, and verified a menu. The speech input here was a supplied final transcript. The position was simulated.
* A scrolling fixture verified nine movements and checked changed pages, ambiguous panels and cancellation. A separate suite checked actual Chrome and WinForms window states. Tab reopening used a substituted shortcut in that suite. Verify real history restoration in a disposable account before relying on it.
* Local Qwen4 35B-A3B with mixed CPU and GPU inference opened the intended boat and green cards, matched a duration and declined a missing item on a small synthetic catalog. Cold model preparation took 16 seconds and the image requests took 8 to 14 seconds in this run. Qwen3-VL 8B remains faster on the reference machine. Direct CPU inference was slower on images. The graphics and speech subsystems have their own resource use.

## Next measurements

1. Collect consented live speech comparisons across room noise and short pauses. Track command accuracy and false actions separately from word accuracy.
2. Test card identification on unfamiliar layouts with subtitles, nested buttons, duplicate titles, smaller print, translated labels, and dynamic reordering. Check both the visible outcome and abstentions.
3. Verify active user takeover and independent pointer operation on multiple monitors under load. Chrome, WinForms and WPF can expose different control patterns.
4. Recheck the latency and memory impact of local inference under gaming load. Preserve cancellation, avoid acting on partial speech, and re-observe the current view before committing any input.

Use synthetic fixtures in reports. Do not commit browser profiles, tokens, recordings, raw transcripts, screenshots, personal preferences, downloaded model directories or operating system logs.
