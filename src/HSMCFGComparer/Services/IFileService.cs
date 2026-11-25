using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// File access for project files, C files and flow chart files.
/// </summary>
public interface IFileService
{
    /// <summary>Reads a project file (*.proj). Throws on missing file or invalid content.</summary>
    Project LoadProject(string path);

    /// <summary>Writes a project file (*.proj) as UTF-8 JSON.</summary>
    void SaveProject(string path, Project project);

    /// <summary>Reads a UTF-8 text file.</summary>
    string ReadText(string path);

    /// <summary>Writes a UTF-8 text file (without byte order mark).</summary>
    void WriteText(string path, string text);

    bool Exists(string path);

    /// <summary>Writes a file into %TEMP%/HSMCFGComparer and returns its full path.</summary>
    string WriteTempFile(string fileName, string text);

    /// <summary>Returns the full paths of all files in a folder matching one of the patterns, sorted by name.</summary>
    IReadOnlyList<string> GetFiles(string folder, params string[] patterns);
}
