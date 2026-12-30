using System.Runtime.CompilerServices;
namespace DrewOrbit;
// Test only: the older Windows tests start without Popup.Main, so both switches are made as the program loads: there and back.
static class FromTheStart{[ModuleInitializer] internal static void Go(){QuickReading.For("SALFRAME");QuickReading.For("Notepad");}}
