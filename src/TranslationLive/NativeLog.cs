using System.Runtime.InteropServices;

namespace TranslationLive;

/// <summary>
/// The speech library writes several lines to standard error for every phrase, between the subtitles. Sends
/// standard error to a file instead, started anew on each run.
/// </summary>
public static partial class NativeLog
{
    private const int StandardError = 2;

    public static void SendTo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using FileStream file = new(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        Duplicate((int)file.SafeFileHandle.DangerousGetHandle(), StandardError);
    }

    [LibraryImport("libc", EntryPoint = "dup2")]
    private static partial int Duplicate(int from, int to);
}
