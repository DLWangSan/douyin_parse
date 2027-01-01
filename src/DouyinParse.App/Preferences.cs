using System.IO;
using System.Text.Json;

namespace DouyinParse.App;

internal sealed class Preferences
{
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Douyin Parse");

    private static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DouyinParse", "v3", "preferences.json");

    public string DirectoryPath { get; set; } = DefaultDirectory;
    public string Theme { get; set; } = "跟随系统";
    public string Quality { get; set; } = "最高码率";
    public int Pages { get; set; } = 1;

    public static Preferences Load()
    {
        try
        {
            if (File.Exists(FileName))
            {
                var settings = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
                if (settings != null && Path.IsPathFullyQualified(settings.DirectoryPath ?? ""))
                {
                    settings.Pages = Math.Clamp(settings.Pages, 1, 50);
                    return settings;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new Preferences();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        var tmp = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FileName, overwrite: true);
        }
        finally { File.Delete(tmp); }
    }
}
