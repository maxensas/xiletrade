#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Xiletrade.Updater.Localization;

/// <summary>Standalone translations: no culture creation or reflection-based serialization (invariant/AOT builds).</summary>
internal sealed class UpdaterLocalization
{
    // Same persisted options.language indices as the main application.
    private static readonly string[] Cultures =
        ["en-US", "ko-KR", "fr-FR", "es-ES", "de-DE", "pt-BR", "ru-RU", "th-TH", "zh-TW", "zh-CN", "ja-JP"];
    private static readonly Dictionary<string, Dictionary<string, string>> Catalog = LoadCatalog();
    private readonly string _culture;

    internal static UpdaterLocalization Current { get; private set; } = new(0);

    private UpdaterLocalization(int language) => _culture = Cultures[language];

    internal static void Initialize(string installFolder) => Current = FromInstallFolder(installFolder);

    internal static UpdaterLocalization FromInstallFolder(string folder)
    {
        try
        {
            using var stream = File.OpenRead(Path.Combine(folder, "Data", "Config.json"));
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (root.ValueKind is JsonValueKind.Object
                && root.TryGetProperty("options", out var options) && options.ValueKind is JsonValueKind.Object
                && options.TryGetProperty("language", out var language) && language.ValueKind is JsonValueKind.Number
                && language.TryGetInt32(out var index) && index >= 0 && index < Cultures.Length)
            {
                return new(index);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return new(0);
    }

    internal string Get(string key)
    {
        if (Catalog.TryGetValue(_culture, out var translations) && translations.TryGetValue(key, out var text))
        {
            return text;
        }
        return Catalog["en-US"].TryGetValue(key, out var fallback) ? fallback : key;
    }

    internal string Format(string key, params object?[] values) => string.Format(CultureInfo.InvariantCulture, Get(key), values);

    private static Dictionary<string, Dictionary<string, string>> LoadCatalog()
    {
        using var stream = typeof(UpdaterLocalization).Assembly.GetManifestResourceStream("Xiletrade.Updater.Localization.Strings.json")
            ?? throw new InvalidOperationException("Updater localization catalog is missing.");
        using var document = JsonDocument.Parse(stream);
        var catalog = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var culture in document.RootElement.EnumerateObject())
        {
            var translations = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in culture.Value.EnumerateObject())
            {
                translations.Add(entry.Name, entry.Value.GetString()!);
            }
            catalog.Add(culture.Name, translations);
        }
        return catalog;
    }
}
