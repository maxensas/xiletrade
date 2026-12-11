using System.Text;
using Xiletrade.Updater.Localization;

namespace Xiletrade.Test.CI.Localization;

public class UpdaterLocalizationTests
{
    [Theory]
    [InlineData(0, "Xiletrade updater")]
    [InlineData(1, "Xiletrade 업데이트 도구")]
    [InlineData(2, "Mise à jour de Xiletrade")]
    [InlineData(3, "Actualizador de Xiletrade")]
    [InlineData(4, "Xiletrade-Updater")]
    [InlineData(5, "Atualizador do Xiletrade")]
    [InlineData(6, "Обновление Xiletrade")]
    [InlineData(7, "ตัวอัปเดต Xiletrade")]
    [InlineData(8, "Xiletrade 更新程式")]
    [InlineData(9, "Xiletrade 更新程序")]
    [InlineData(10, "Xiletrade アップデーター")]
    public void Installed_language_selects_the_updater_translation(int language, string expected)
    {
        WithConfig("{\"options\":{\"language\":" + language + "}}", folder =>
            Assert.Equal(expected, UpdaterLocalization.FromInstallFolder(folder).Get("WindowTitle")));
    }

    [Theory]
    [InlineData("""{"Options":{"Language":6}}""")]
    [InlineData("""{"options":{"language":6,},}""")]
    public void Updater_accepts_the_same_config_syntax_as_the_main_app(string json)
    {
        WithConfig(json, folder =>
            Assert.Equal("Готово", UpdaterLocalization.FromInstallFolder(folder).Get("Finished")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"options\":null}")]
    [InlineData("{\"options\":[]}")]
    [InlineData("{\"options\":{\"language\":-1}}")]
    [InlineData("{\"options\":{\"language\":11}}")]
    [InlineData("{\"options\":{\"language\":999999999999}}")]
    [InlineData("{\"options\":{\"language\":1.5}}")]
    [InlineData("{\"options\":{\"language\":\"6\"}}")]
    public void Missing_or_invalid_installed_config_falls_back_to_English(string json)
    {
        WithConfig(json, folder =>
            Assert.Equal("Xiletrade updater", UpdaterLocalization.FromInstallFolder(folder).Get("WindowTitle")));
    }

    [Fact]
    public void Config_with_UTF8_BOM_loads_the_installed_language()
    {
        WithConfig("{\"options\":{\"language\":6}}", folder =>
            Assert.Equal("Готово", UpdaterLocalization.FromInstallFolder(folder).Get("Finished")), withBom: true);
    }

    [Fact]
    public void Extraction_status_formats_the_filename_without_changing_it()
    {
        WithConfig("{\"options\":{\"language\":6}}", folder =>
            Assert.Equal("Распаковка Data/предметы.json", UpdaterLocalization.FromInstallFolder(folder)
                .Format("ExtractingFile", "Data/предметы.json")));
    }

    private static void WithConfig(string json, Action<string> assertion, bool withBom = false)
    {
        var folder = Path.Combine(Path.GetTempPath(), "Xiletrade-UpdaterLocalization-" + Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        try
        {
            if (json is not null)
            {
                File.WriteAllText(Path.Combine(folder, "Data", "Config.json"), json, new UTF8Encoding(withBom));
            }
            assertion(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
