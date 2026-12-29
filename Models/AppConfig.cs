using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AutoIME.Fluent.Models
{
    public class GeneralSettings
    {
        [JsonPropertyName("antiFreezeShield")]
        public bool AntiFreezeShield { get; set; } = true;

        [JsonPropertyName("eventHookEnabled")]
        public bool EventHookEnabled { get; set; } = true;

        [JsonPropertyName("restoreZhOnExit")]
        public bool RestoreZhOnExit { get; set; } = true;

        [JsonPropertyName("autostart")]
        public bool Autostart { get; set; } = true;

        [JsonPropertyName("closeToTray")]
        public bool CloseToTray { get; set; } = true;

        [JsonPropertyName("promptOnClose")]
        public bool PromptOnClose { get; set; } = true;
    }

    public class AppConfig
    {
        [JsonPropertyName("appName")]
        public string AppName { get; set; } = "赋予自动输入法";

        [JsonPropertyName("version")]
        public string Version { get; set; } = "4.1.0";

        [JsonPropertyName("theme")]
        public string Theme { get; set; } = "dark"; // "dark" or "light"

        [JsonPropertyName("settings")]
        public GeneralSettings Settings { get; set; } = new GeneralSettings();

        [JsonPropertyName("rules")]
        public List<TargetRule> Rules { get; set; } = new List<TargetRule>()
        {
            new TargetRule
            {
                Id = 1,
                Name = "Adobe Photoshop",
                Exe = "photoshop.exe",
                TargetLang = "en",
                Shield = true,
                Desc = "绘图/设计，快捷键免切拼音"
            },
            new TargetRule
            {
                Id = 2,
                Name = "Adobe Illustrator",
                Exe = "illustrator.exe",
                TargetLang = "en",
                Shield = true,
                Desc = "矢量设计工具"
            },
            new TargetRule
            {
                Id = 3,
                Name = "Blender 3D",
                Exe = "blender.exe",
                TargetLang = "en",
                Shield = false,
                Desc = "三维建模与雕刻快捷键"
            }
        };
    }
}
