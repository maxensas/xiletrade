using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using Xiletrade.Library.Models.Poe.Domain.Parser;
using Xiletrade.Library.Services;
using Xiletrade.Test.CI.Live;
using Xiletrade.Test.Configuration;

namespace Xiletrade.Test.CI.Parsing;

[Collection(GameContextCollection.Name)]
public class ModDescriptionLocalizationTests(ModDescriptionLocalizationFixture fixture)
    : IClassFixture<ModDescriptionLocalizationFixture>
{
    [Theory]
    [InlineData("Оскверненный префикс", "IsPrefixDesecrated")]
    [InlineData("Осквернённый префикс", "IsPrefixDesecrated")]
    [InlineData("Очернённое Префикс", "IsPrefixDesecrated")]
    [InlineData("Очерненное Префикс", "IsPrefixDesecrated")]
    [InlineData("Оскверненный суффикс", "IsSuffixDesecrated")]
    [InlineData("Осквернённый суффикс", "IsSuffixDesecrated")]
    [InlineData("Очернённое Суффикс", "IsSuffixDesecrated")]
    [InlineData("Очерненное Суффикс", "IsSuffixDesecrated")]
    [InlineData("Ремесленный префикс", "IsPrefixCraft")]
    [InlineData("Ремесленное Префикс", "IsPrefixCraft")]
    [InlineData("Ремесленный суффикс", "IsSuffixCraft")]
    [InlineData("Ремесленное Суффикс", "IsSuffixCraft")]
    [InlineData("Расколотый ремесленный префикс", "IsPrefixFracturedCraft")]
    [InlineData("Расколотое Ремесленное Префикс", "IsPrefixFracturedCraft")]
    [InlineData("Расколотый ремесленный суффикс", "IsSuffixFracturedCraft")]
    [InlineData("Расколотое Ремесленное Суффикс", "IsSuffixFracturedCraft")]
    public void Russian_Poe2_Headers_Should_Classify_Only_Their_Affix(string header, string classification)
    {
        var description = fixture.Parse(header, language: 6, gameVersion: 1);

        AssertClassification(description, classification);
        description.IsCraft.Should().Be(classification.Contains("Craft", StringComparison.Ordinal));
        description.IsFractured.Should().Be(classification.Contains("Fractured", StringComparison.Ordinal));
        description.IsDesecrated.Should().Be(classification.Contains("Desecrated", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Ремесленный префикс", "IsPrefixCraft")]
    [InlineData("Ремесленное Свойство-префикс", "IsPrefixCraft")]
    [InlineData("Ремесленный суффикс", "IsSuffixCraft")]
    [InlineData("Ремесленное Свойство-суффикс", "IsSuffixCraft")]
    public void Russian_Poe1_Crafted_Headers_Should_Classify_Only_Their_Affix(string header, string classification)
    {
        var description = fixture.Parse(header, language: 6, gameVersion: 0);

        AssertClassification(description, classification);
        description.IsCraft.Should().BeTrue();
        description.IsFractured.Should().BeFalse();
        description.IsDesecrated.Should().BeFalse();
    }

    [Theory]
    [InlineData("Расколотый префикс", 0, "IsPrefixFractured")]
    [InlineData("Расколотое Свойство-префикс", 0, "IsPrefixFractured")]
    [InlineData("Расколотое Префикс", 0, "IsPrefixFractured")]
    [InlineData("Расколотый суффикс", 0, "IsSuffixFractured")]
    [InlineData("Расколотое Свойство-суффикс", 0, "IsSuffixFractured")]
    [InlineData("Расколотое Суффикс", 0, "IsSuffixFractured")]
    [InlineData("Расколотый префикс", 1, "IsPrefixFractured")]
    [InlineData("Расколотое Свойство-префикс", 1, "IsPrefixFractured")]
    [InlineData("Расколотое Префикс", 1, "IsPrefixFractured")]
    [InlineData("Расколотый суффикс", 1, "IsSuffixFractured")]
    [InlineData("Расколотое Свойство-суффикс", 1, "IsSuffixFractured")]
    [InlineData("Расколотое Суффикс", 1, "IsSuffixFractured")]
    public void Russian_Fractured_Headers_Should_Be_Fractured_Without_Crafting(
        string header, int gameVersion, string classification)
    {
        var description = fixture.Parse(header, language: 6, gameVersion);

        AssertClassification(description, classification);
        description.IsFractured.Should().BeTrue();
        description.IsCraft.Should().BeFalse();
        description.IsDesecrated.Should().BeFalse();
    }

    [Theory]
    [InlineData("Вырожденное собственное свойство", false)]
    [InlineData("Собственное свойство вояжа", true)]
    public void Russian_Poe1_Vestigial_Headers_Should_Remain_Implicit(string header, bool genericImplicit)
    {
        var description = fixture.Parse(header, language: 6, gameVersion: 0);

        if (genericImplicit)
            AssertClassification(description, "IsImplicit", "IsImplicitVestigial");
        else
            AssertClassification(description, "IsImplicitVestigial");
        description.IsImplicitAny.Should().BeTrue();
        description.IsCraft.Should().BeFalse();
        description.IsFractured.Should().BeFalse();
        description.IsDesecrated.Should().BeFalse();
    }

    [Theory]
    [InlineData("Desecrated Prefix Modifier", 1, "IsPrefixDesecrated")]
    [InlineData("Desecrated Suffix Modifier", 1, "IsSuffixDesecrated")]
    [InlineData("Crafted Prefix Modifier", 1, "IsPrefixCraft")]
    [InlineData("Crafted Suffix Modifier", 1, "IsSuffixCraft")]
    [InlineData("Fractured Crafted Prefix Modifier", 1, "IsPrefixFracturedCraft")]
    [InlineData("Fractured Crafted Suffix Modifier", 1, "IsSuffixFracturedCraft")]
    [InlineData("Vestigial Implicit Modifier", 0, "IsImplicitVestigial")]
    public void English_Advanced_Headers_Should_Keep_Their_Classification(
        string header, int gameVersion, string classification)
    {
        var description = fixture.Parse(header, language: 0, gameVersion);

        AssertClassification(description, classification);
    }

    [Theory]
    [InlineData("Вырожденное собственное свойство", 6, 1)]
    [InlineData("Оскверненный префикс", 6, 0)]
    [InlineData("Оскверненный суффикс", 6, 0)]
    [InlineData("Оскверненный префикс", 0, 1)]
    [InlineData("Ремесленный суффикс", 0, 1)]
    [InlineData("Вырожденное собственное свойство", 0, 0)]
    [InlineData("Unknown Prefix Modifier", 0, 1)]
    public void Advanced_Headers_Should_Require_Their_Game_And_Language(
        string header, int language, int gameVersion)
    {
        var description = fixture.Parse(header, language, gameVersion);

        description.IsParsed.Should().BeTrue();
        Classifications(description).Should().BeEmpty();
    }

    private static void AssertClassification(ModDescription description, params string[] classifications)
    {
        description.IsParsed.Should().BeTrue();
        Classifications(description).Should().Equal(classifications);
        description.Tier.Should().Be(2);
        description.Tags.Should().Be("Damage");
    }

    private static IEnumerable<string> Classifications(ModDescription description)
    {
        // Include neighboring categories so a prefix/suffix mix-up or a generic
        // implicit classification cannot satisfy a specialized header case.
        if (description.IsImplicit) yield return nameof(description.IsImplicit);
        if (description.IsImplicitVestigial) yield return nameof(description.IsImplicitVestigial);
        if (description.IsPrefix) yield return nameof(description.IsPrefix);
        if (description.IsSuffix) yield return nameof(description.IsSuffix);
        if (description.IsPrefixCraft) yield return nameof(description.IsPrefixCraft);
        if (description.IsSuffixCraft) yield return nameof(description.IsSuffixCraft);
        if (description.IsPrefixDesecrated) yield return nameof(description.IsPrefixDesecrated);
        if (description.IsSuffixDesecrated) yield return nameof(description.IsSuffixDesecrated);
        if (description.IsPrefixFractured) yield return nameof(description.IsPrefixFractured);
        if (description.IsSuffixFractured) yield return nameof(description.IsSuffixFractured);
        if (description.IsPrefixFracturedCraft) yield return nameof(description.IsPrefixFracturedCraft);
        if (description.IsSuffixFracturedCraft) yield return nameof(description.IsSuffixFracturedCraft);
    }
}

public sealed class ModDescriptionLocalizationFixture : LibServiceConfiguration, IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly DataManagerService _dm;

    public ModDescriptionLocalizationFixture()
    {
        // One data load for the class; these headers do not require affix-name lookup.
        _provider = BuildProvider();
        _dm = _provider.GetRequiredService<DataManagerService>();
    }

    internal ModDescription Parse(string header, int language, int gameVersion)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        var previousLanguage = _dm.Config.Options.Language;
        var previousGame = _dm.Config.Options.GameVersion;
        try
        {
            _dm.Config.Options.Language = language;
            _dm.Config.Options.GameVersion = gameVersion;
            _provider.GetRequiredService<LocalizationService>().RefreshCurrentCulture(language);
            var tier = language is 6 ? "Уровень:" : "Tier:";
            return new ModDescription(_dm, $"{{ {header} ({tier} 2) — Damage }}");
        }
        finally
        {
            _dm.Config.Options.Language = previousLanguage;
            _dm.Config.Options.GameVersion = previousGame;
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    public void Dispose() => _provider.Dispose();
}
