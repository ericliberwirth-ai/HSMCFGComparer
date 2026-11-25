using System.Text;
using System.Text.Json;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Reads and writes project files (JSON) and text files on the local file system.
/// </summary>
public sealed class FileService : IFileService
{
    private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public Project LoadProject(string path)
    {
        Project? project;
        try
        {
            project = JsonSerializer.Deserialize<Project>(ReadText(path), JsonOptions);
        }
        catch (JsonException)
        {
            throw new FormatException("Die Projektdatei hat kein gültiges Format.");
        }

        if (project is null)
        {
            throw new FormatException("Die Projektdatei ist leer.");
        }
        if (project.Version != 1)
        {
            throw new FormatException($"Die Projektversion {project.Version} wird nicht unterstützt.");
        }
        return project;
    }

    public void SaveProject(string path, Project project)
    {
        WriteText(path, JsonSerializer.Serialize(project, JsonOptions));
    }

    public string ReadText(string path) => File.ReadAllText(path, Encoding.UTF8);

    public void WriteText(string path, string text) => File.WriteAllText(path, text, Utf8WithoutBom);

    public bool Exists(string path) => File.Exists(path);

    public string WriteTempFile(string fileName, string text)
    {
        string folder = Path.Combine(Path.GetTempPath(), "HSMCFGComparer");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, fileName);
        WriteText(path, text);
        return path;
    }

    public IReadOnlyList<string> GetFiles(string folder, params string[] patterns)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }
        return patterns
            .SelectMany(pattern => Directory.GetFiles(folder, pattern))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => Path.GetFileName(path), StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
