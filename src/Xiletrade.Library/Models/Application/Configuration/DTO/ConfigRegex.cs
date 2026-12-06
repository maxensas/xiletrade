using System.Text.Json.Serialization;

namespace Xiletrade.Library.Models.Application.Configuration.DTO;

public sealed class ConfigRegex
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("regex")]
    public string Regex { get; set; }

    /// <summary>Regex of PoE2, false (or missing in an old configuration) : PoE1.</summary>
    [JsonPropertyName("poe2")]
    public bool Poe2 { get; set; }
}
