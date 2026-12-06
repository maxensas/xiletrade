using Xiletrade.Library.Models.Application.Configuration.DTO;

namespace Xiletrade.Library.Models.Poe.Domain;

/// <summary>
/// Entry of the preset list of the custom search : header, search preset, title or unidentified unique.
/// </summary>
public sealed class SearchPresetItem
{
    public string Name { get; init; }

    public string Image { get; init; }

    /// <summary>First entry of the list ("select preset") : its icon is shown instead of an image.</summary>
    public bool IsHeader { get; init; }

    /// <summary>Title of the unidentified uniques, after the search presets : not selectable.</summary>
    public bool IsTitle { get; init; }

    internal UniqueUnidentified Unid { get; init; }

    internal CustomSearchPreset Preset { get; init; }
}
