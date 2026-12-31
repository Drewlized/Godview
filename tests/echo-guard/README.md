# Echo guard

What the PC plays against a person who talks over it. Everything is simulated: rooms,
distances, a small distorting speaker, uneven packets and clocks that differ a little.
It does not play or record anything, and it does not test the Windows loopback itself.

    dotnet run -c Release                                  # signal checks, seconds
    dotnet run -c Release -- <models> <loudness> [kind]    # with speech, about a minute per kind

`models` holds `kokoro-int8-multi-lang-v1_0` and `sherpa-onnx-streaming-zipformer-en-2023-06-26`.
Voices are made once and kept in its `cache` folder; make that first with one run before
starting several at a time. Loudness is the strength of the played sound in the microphone:
.12 quiet, .35 normal, .9 very loud. Kinds: `own voice`, `video`, `music`, `stereo music`,
`video says stop`, and `nobody` (30 recordings in which nobody speaks, then 16 requests
that only begin like a stop).

"Before" is the filter for Godview's own voice alone. "Main" is what the usual listener
hears now, "ear" adds the listener that knows only "stop" (`StopEar.cs`).
