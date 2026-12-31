using System;
using System.IO;

namespace SPlusWorkbench;

/// <summary>
/// Stores the last browsed folder separately for each picker operation.
/// This is intentionally separate from settings.json, so closing an older editor
/// window cannot overwrite a newer picker's location.
/// </summary>
internal static class FilePickerHistory
{
    private static string HistoryFile(string purpose)
    {
        // Purpose is an operation identifier, never a file or folder path.
        if (string.IsNullOrWhiteSpace(purpose) || purpose == "." || purpose == ".." ||
            purpose.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Invalid file picker purpose.", nameof(purpose));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SPlusWorkbench", "picker-folders", purpose + ".txt");
    }

    /// <summary>Reads the latest location, including changes made by another editor instance.</summary>
    public static string? Load(string purpose)
    {
        try
        {
            using FileStream stream = new FileStream(HistoryFile(purpose), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream);
            string path = reader.ReadToEnd();
            return Path.IsPathFullyQualified(path) ? path : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>Replaces only this operation's history file after the picker closes.</summary>
    public static void Record(string purpose, string folder)
    {
        if (!Path.IsPathFullyQualified(folder)) return;
        string file = HistoryFile(purpose);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, folder);
            File.Move(temporary, file, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
