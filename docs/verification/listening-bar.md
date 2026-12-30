# The bar shows that it hears you

`src/BarStory.cs` decides the words (no Windows parts). `src/ListeningBar.cs` puts them on the bar.

| Moment | On the bar |
| --- | --- |
| Microphone starting | Getting ready |
| Listening | Listening, with four bars that follow the voice |
| Speaking | The words as they are heard. The newest stay in view |
| Working | Doing it: *your words*. Private words are left out |
| Finished | Done, only when the answer says so. "Opening Notepad" stays "Opening Notepad" |
| Nothing done | One plain reason for 6 seconds, with "I heard …" under it when there were words |
| No AI model | My AI model isn't set up yet, with one button. Simple commands keep working |
| Setup | Setting up my AI: 34%, with size, speed and time left. A click hides the line |

`NotHeard(HearReason reason,string? words=null)` is the one call for every place that drops speech.
Call it on the interface thread. It never covers a spoken reply or a question that waits.
Noise in the room shows for 2.5 seconds, at most every 15 seconds.

`MicrophoneTooLoud()` is for sound that keeps hitting its maximum. It waits for a quiet moment, shows for 6 seconds
and stays away for 5 minutes. The request itself still runs.

No sentence asks the person to repeat. The timer for the level exists only while the level is visible.

## Checks

- `dotnet run --project tests/listening-bar`: 214 checks.
- `tests/steering`, `tests/speech-completion` and `tests/voice-trust` now expect the new sentences.

## Still to run on Windows

1. Speak while the bar is small. The level moves, and the words appear within a moment.
2. Set the bar to its dock size and use the longest reason, "Another program is using the microphone". It fits, or ends in "…".
3. Let another program take the microphone for itself alone. The bar names it.
4. Turn off microphone access for desktop apps in Windows privacy settings. The bar says Windows is blocking it.
5. Start without a model. The card offers "Set it up", and "open Chrome" still works.
6. Compare the processor use while listening before and after this patch.
