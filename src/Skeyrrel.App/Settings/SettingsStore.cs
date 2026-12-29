using System.Text.Json;

namespace Skeyrrel.App.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public string FilePath { get; }
    /// <summary>True until settings are saved for the first time.</summary>
    public bool IsNew => !File.Exists(FilePath);
    public string? LoadWarning { get; private set; }

    public SettingsStore(string? filePath = null) => FilePath = filePath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Skeyrrel", "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new();
            var saved = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new();
            var settings = saved.Normalize();
            Strings.Use(settings.Language); // So the warning below is in the right language.
            if (saved.HotkeyVirtualKey != settings.HotkeyVirtualKey || (saved.HotkeyVirtualKey != 0 && saved.HotkeyModifiers != settings.HotkeyModifiers))
                LoadWarning = Strings.Current.Fill(Strings.Current.SavedShortcutUnsafe, settings.HotkeyLabel);
            return settings;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            LoadWarning = Strings.Current.SettingsUnreadable;
            return new();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath))!);
        var temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, settings.Normalize(), Options);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, FilePath + ".bak");
            else File.Move(temp, FilePath);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
