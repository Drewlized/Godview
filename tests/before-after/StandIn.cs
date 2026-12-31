namespace DrewOrbit;
// These trials take back texts only. Files have their own test (tests/undo-job).
internal static class UndoFiles{
    internal static System.Threading.Tasks.Task<string?> MoveBack(UndoStep s,System.Threading.CancellationToken t)=>throw new System.NotSupportedException();
    internal static System.Threading.Tasks.Task<string?> RemoveCopy(UndoStep s,System.Threading.CancellationToken t)=>throw new System.NotSupportedException();
    internal static System.Threading.Tasks.Task<string?> RemoveFolder(UndoStep s,System.Threading.CancellationToken t)=>throw new System.NotSupportedException();
    internal static string? Stamp(string path)=>null;
}
