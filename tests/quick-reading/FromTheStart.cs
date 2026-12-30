using System.Runtime.CompilerServices;
namespace DrewOrbit;
// Test only: the older Windows tests start without Popup.Main, so the switch is made as the program loads.
static class FromTheStart{[ModuleInitializer] internal static void Go(){_=QuickReading.Start();}}
