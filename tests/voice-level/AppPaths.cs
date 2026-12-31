namespace DrewOrbit;static class AppPaths{internal static string LocalDataRoot=>Path.GetTempPath();internal static string Data(string file)=>Path.Combine(Path.GetTempPath(),file);}
