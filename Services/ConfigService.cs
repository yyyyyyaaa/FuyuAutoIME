using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using AutoIME.Fluent.Models;

namespace AutoIME.Fluent.Services
{
    public class ConfigService
    {
        private readonly string _configFilePath;
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public AppConfig CurrentConfig { get; private set; }

        public event Action<AppConfig>? ConfigChanged;

        public ConfigService()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            _configFilePath = Path.Combine(appDir, "config.json");
            CurrentConfig = LoadConfig();
        }

        public AppConfig LoadConfig()
        {
            try
            {
                if (File.Exists(_configFilePath))
                {
                    string json = File.ReadAllText(_configFilePath);
                    var config = JsonSerializer.Deserialize<AppConfig>(json);
                    if (config != null)
                    {
                        return config;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] Load error: {ex.Message}");
            }

            var defaultConfig = new AppConfig();
            SaveConfig(defaultConfig);
            return defaultConfig;
        }

        public void SaveConfig(AppConfig config)
        {
            try
            {
                CurrentConfig = config;
                string json = JsonSerializer.Serialize(config, _jsonOptions);
                File.WriteAllText(_configFilePath, json);
                ConfigChanged?.Invoke(CurrentConfig);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] Save error: {ex.Message}");
            }
        }
    }
}
