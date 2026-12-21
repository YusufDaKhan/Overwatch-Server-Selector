using OverwatchServerSelector.Models;
using System.IO;
using System.Text;
using System.Text.Json;

namespace OverwatchServerSelector.Services
{
    public sealed class SettingsService
    {
        private const string FolderName = "OverwatchServerSelector";
        private const string FileName = "settings.json";

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true
        };

        private readonly string _settingsFilePath;

        public SettingsService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _settingsFilePath = Path.Combine(appData, FolderName, FileName);
        }

        public string GetSettingsDirectory()
        {
            string? directoryPath = Path.GetDirectoryName(_settingsFilePath);

            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new InvalidOperationException("Unable to determine settings directory.");
            }

            Directory.CreateDirectory(directoryPath);
            return directoryPath;
        }

        public AppSettings LoadSettings()
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            try
            {
                string json = File.ReadAllText(_settingsFilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new AppSettings();
                }

                return JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
            }
            catch (Exception ex) when (ex is IOException
                                      or UnauthorizedAccessException
                                      or JsonException)
            {
                return new AppSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            string directory = GetSettingsDirectory();
            string tempFileName = $"{FileName}.{Guid.NewGuid():N}.tmp";
            string tempPath = Path.Combine(directory, tempFileName);
            string json = JsonSerializer.Serialize(settings, SerializerOptions);

            try
            {
                File.WriteAllText(tempPath, json, Encoding.UTF8);
                File.Move(tempPath, _settingsFilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (IOException)
                    {

                    }
                }
            }
        }
    }
}