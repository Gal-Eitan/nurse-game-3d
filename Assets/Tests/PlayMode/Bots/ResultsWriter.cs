using System.IO;
using UnityEngine;

/// <summary>Appends shift records to CSV files in the repository's PlaytestResults folder.</summary>
public static class ResultsWriter
{
    public const string FolderName = "PlaytestResults";

    public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", FolderName));

    /// <summary>Starts a fresh results file with the header row and returns its path.</summary>
    public static string Start(string fileName)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, fileName);
        File.WriteAllText(path, ShiftRecord.Header + "\n");
        return path;
    }

    public static void Append(string path, ShiftRecord record) => File.AppendAllText(path, record.ToCsv() + "\n");
}
