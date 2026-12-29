using System.Text.Json.Serialization;

namespace AutoIME.Fluent.Models
{
    public class TargetRule
    {
        [JsonPropertyName("id")]
        public long Id { get; set; } = DateTime.UtcNow.Ticks;

        [JsonPropertyName("name")]
        public string Name { get; set; } = "目标软件";

        [JsonPropertyName("exe")]
        public string Exe { get; set; } = "";

        [JsonPropertyName("targetLang")]
        public string TargetLang { get; set; } = "en"; // "en" or "zh"

        [JsonPropertyName("shield")]
        public bool Shield { get; set; } = true;

        [JsonPropertyName("desc")]
        public string Desc { get; set; } = "";

        [JsonIgnore]
        public bool IsEnglishMode => TargetLang.Equals("en", StringComparison.OrdinalIgnoreCase);
    }
}
