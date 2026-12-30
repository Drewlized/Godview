# Echo canceller test

Plays GODVIEW's voice into simulated rooms (speaker distortion, reflections, room noise, 100 to 350 ms delay) and compares the current filter with the WebRTC canceller. It uses the app's own playback record, filter and live speech model.

    dotnet build tests/echo-canceller -c Release
    dotnet tests/echo-canceller/bin/Release/net10.0/echo-canceller.dll                  # about 1 second
    bash tests/echo-canceller/run.sh tests/echo-canceller/bin/Release/net10.0/echo-canceller.dll <models>   # about 1 minute

`<models>` holds the unpacked `kokoro-int8-multi-lang-v1_0` and `sherpa-onnx-streaming-zipformer-en-2023-06-26` folders. Simulated rooms don't replace a test with real speakers.
