# Listening, corrections and reading fixes

| Problem | Now | Check |
|---|---|---|
| Real requests were dropped as an echo of GODVIEW's own voice | Words, digits and Chinese, Japanese or Korean character pairs are compared, so only real echoes are dropped | `tests/speech-turns` |
| A microphone lost for more than two seconds ended live voice | It tries again for about 15 seconds | `tests/speech-turns` |
| "Stop the music" only stopped GODVIEW | It is carried out as a request. A plain "stop" still stops at once | `tests/speech-turns` |
| "C#" and "5*3" were read aloud wrongly | The symbols are kept | `tests/speech-turns` |
| A requested word could be cut from a long page | Requested words and their neighbours are kept, and the missing amount is stated | `tests/ocr-match`, `tests/Offline.ps1` |
| New questions and pauses were taken as corrections | They stay separate requests | `tests/spoken-repair` |
| A command that only opened its dialog was reported as finished | It is finished only after the dialog is handled | `tests/Offline.ps1` |
| The last line of a fast reply was missing from the caption | The newest line is always drawn | `tests/caption-pace` |

Speech was synthetic or text. Real rooms, microphones and long live sessions were not tested.
