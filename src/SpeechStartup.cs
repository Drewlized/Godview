using System;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    bool startupSpeechChecked;

    // First status refresh after Restore, on the dispatcher. Start the existing shared
    // decoder while the window finishes setup. Never open a device or await it in Start.
    async void WarmSpeechOnStartup()
    {
        if (!loaded || startupSpeechChecked || check || fieldMode) return;
        startupSpeechChecked = true;
        if (trayStartup || speechSetupNeeded || Follow.IsChecked != true || Dispatcher.HasShutdownStarted) return;
        try
        {
            if (Edition.MicrophoneTaken || EngineRest.FreeMemoryMiB() is not (>= 4096)) return;
            await StartRecognizer();
        }
        catch (Exception)
        {
            // Like GetReadyToHear, leave a failed speculative load retryable.
            // BeginLive reports the actual error if the requested load also fails.
        }
    }
}
