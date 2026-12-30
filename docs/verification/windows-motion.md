# P0-18 • Windows animation preferences

At 9588045d451a780f6d56f60f5a151d7002e10a73, Appearance offers “Follow Windows animation settings,” enabled for existing profiles by default. When Windows client-area animations are disabled, the orb holds its phase and redraws when visual state changes. Fades, moving screen edges and animated labels use reduced motion. The separate Slow motion setting remains available when following Windows is disabled.

The application listens for changes to [SystemParameters.ClientAreaAnimation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.systemparameters.clientareaanimation?view=windowsdesktop-10.0) through [StaticPropertyChanged](https://learn.microsoft.com/en-us/dotnet/api/system.windows.systemparameters.staticpropertychanged?view=windowsdesktop-10.0). The handler is removed when the window closes.

`pwsh -NoProfile -File tests/Offline.ps1` passed 243 Windows offline checks, including policy and serialization cases. The published WPF `preferences-ui-acceptance` run passed the new checkbox, save and window-restart checks using isolated settings. No Windows system preference was changed.

Next, on a disposable Windows profile, toggle client-area animations while GODVIEW is visible. Confirm the orb, edges, labels and fades respond, including during listening and when switching appearance. Physical display rendering and OS notification delivery remain unverified.
