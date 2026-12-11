using System.Globalization;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.ViewModels.Main.Result;
using Xiletrade.Test.CI.Live;
using Resources = Xiletrade.Library.Resources.Resources;

namespace Xiletrade.Test.CI.Localization;

[Collection(GameContextCollection.Name)]
public class PriceSummaryLocalizationTests
{
    [Theory]
    [InlineData(1, "1 результат")]
    [InlineData(2, "2 результата")]
    [InlineData(5, "5 результатов")]
    [InlineData(11, "11 результатов")]
    [InlineData(21, "21 результат")]
    public void Price_summary_inflects_its_count_without_changing_the_results_heading(int count, string expected)
    {
        WithCulture("ru-RU", () =>
        {
            var vm = CreateSummary(count);
            Assert.Equal(Resources.Main011_PriceBase + " " + expected, vm.Quick.Total);
            Assert.StartsWith("Результаты : ", vm.Detail.LeftString);
        });
    }

    [Fact]
    public void English_price_summary_keeps_its_existing_text()
    {
        WithCulture("en-US", () => Assert.Equal("Price based on 21 results", CreateSummary(21).Quick.Total));
    }

    [Fact]
    public void Price_summary_stays_empty_without_results()
    {
        WithCulture("ru-RU", () => Assert.Empty(CreateSummary(0).Quick.Total));
    }

    private static ResultViewModel CreateSummary(int count)
    {
        // This path uses result data only; no services, UI, network or filesystem are needed.
        var vm = new ResultViewModel(null, null, null, null, null);
        vm.Data.StatDetail = new() { Total = count, Begin = count, ResultLoaded = count };
        vm.Data.ResultData = new() { Total = count };
        vm.RefreshResultBar(exchange: false, new ResultBar(emptyLine: true));
        return vm;
    }

    private static void WithCulture(string culture, Action assertion)
    {
        var previous = Resources.Culture;
        try
        {
            Resources.Culture = new CultureInfo(culture);
            assertion();
        }
        finally
        {
            Resources.Culture = previous;
        }
    }
}
