# Loudspeakers

Whether the app's own copy of the loudspeaker's sound (`src/RoomSound.cs`) works on this PC.
Plays a tone for 2.5 seconds that is too soft to hear. Close videos and music first. It never opens a microphone and keeps nothing.

    dotnet run -c Release             # the check, about ten seconds
    dotnet run -c Release -- tone     # the same with a tone that can be heard
    dotnet run -c Release -- watch    # a line a second for a minute: switch the output meanwhile

Without an output it checks only that the class says so and ends cleanly.
