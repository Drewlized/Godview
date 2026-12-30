# P0-12 • Window placement

At [6280a14](https://github.com/Drewlized/Godview/commit/6280a14803fbc282302b8caedfbe62f4ca7a0302), moving a window between displays preserves its relative position within the usable desktop area. Its size is retained when possible and reduced when the destination is smaller. Off-screen positions are clamped. An unknown source area falls back to centering.

The calculation uses [Screen.WorkingArea](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.screen.workingarea?view=windowsdesktop-10.0), which excludes docked taskbars and toolbars except when the taskbar is set to auto-hide. The move checks the destination work area again before applying it.

The Release build succeeded with zero warnings. The window-placement harness passed 12 checks, including negative origins, unequal areas, oversized windows and changed display layouts.

Physical multi-display movement, application minimum sizes, DPI transitions and maximized windows still need real-device verification. Check those before closing P0-12.
