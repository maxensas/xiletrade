using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using Xiletrade.Library.Models.Poe.Domain;

namespace Xiletrade.Library.ViewModels.Main.Result;

public sealed partial class ResultBarViewModel : ViewModelBase
{
    public ResultBarViewModel(string price, string total)
    {
        RightString = price;
        Total = total;
    }

    /// <summary>Bulk and shop before a search : "Select currencies" on the top line, "GET and PAY" on the line under it.</summary>
    internal static ResultBarViewModel CreateSelectCurrencies()
    {
        var bar = new ResultBarViewModel(string.Empty, string.Empty);
        bar.SetSelectCurrencies();
        return bar;
    }

    internal void SetSelectCurrencies()
    {
        var lines = Resources.Resources.Main001_PriceSelect.Split('\n');
        RightString = lines[0].TrimEnd(' ', ':', '：');
        LeftString = lines.Length > 1 ? lines[1].Trim() : string.Empty;
    }

    [ObservableProperty]
    private string rightString = string.Empty;

    [ObservableProperty]
    private string leftString = string.Empty;

    // line under the price (quick tab) : prices with the most sales, with their currency image
    [ObservableProperty]
    private IReadOnlyList<ResultBarPrice> prices = [];

    [ObservableProperty]
    private string total;

    // number of results the price is based on (pill at the top right of the result bar), Total in its tooltip
    [ObservableProperty]
    private string count = string.Empty;

    // new results fetched (detail tab) : spinner next to the count
    [ObservableProperty]
    private bool isFetchingMore;

    // waiting for the trade website : spinner, label and cancel button in the middle of the result bar (ResultFetching)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFetching))]
    private bool isFetching;

    // price check cancelled by the user : 'Search cancelled' in the middle of the result bar, until the next one
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFetching))]
    private bool isCancelled;

    // ResultFetching displayed instead of the result bar
    public bool ShowFetching => IsFetching || IsCancelled;
}
