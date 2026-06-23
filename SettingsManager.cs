using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DocConvertCourt
{
    public class SettingsManager
    {
        private const string ConfigFile = "settings.json";

        public string? TargetFolder { get; set; }
        public string? DefaultSourceFolder { get; set; }
        public string? LastSourceFolder { get; set; }
        public int BrightnessThreshold { get; set; } = 240;
        public List<string> DocumentTypes { get; set; } = new List<string> {
            "ИСК", "ЗАЯВЛЕНИЕ", "ХОДАТАЙСТВО", "ОТЗЫВ", "АПЕЛЛЯЦИЯ", "КАССАЦИЯ"
        };

        public void Save()
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(ConfigFile, json);
        }

        public void Load()
        {
            if (File.Exists(ConfigFile))
            {
                var json = File.ReadAllText(ConfigFile);
                var loaded = JsonSerializer.Deserialize<SettingsManager>(json);

                if (loaded != null)
                {
                    TargetFolder = loaded.TargetFolder;
                    DefaultSourceFolder = loaded.DefaultSourceFolder;
                    LastSourceFolder = loaded.LastSourceFolder;
                    BrightnessThreshold = loaded.BrightnessThreshold;
                    DocumentTypes = loaded.DocumentTypes ?? new List<string> {
                        "ИСК", "ЗАЯВЛЕНИЕ", "ХОДАТАЙСТВО", "ОТЗЫВ", "АПЕЛЛЯЦИЯ", "КАССАЦИЯ"
                    };
                }
            }
        }
    }
}