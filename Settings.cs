using System.Text.Json;
using System.IO;
namespace InterpreterAudio;

public class AppSettings
{
    public string? MicId { get; set; }
    public string? OutId { get; set; }
    public bool Noise { get; set; } = true;
    public double Bass { get; set; }
    public double Clarity { get; set; }
    public double Volume { get; set; }

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InterpreterAudio", "settings.json");

    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}
