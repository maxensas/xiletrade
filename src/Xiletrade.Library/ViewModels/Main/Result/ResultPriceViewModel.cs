using CommunityToolkit.Mvvm.ComponentModel;

namespace Xiletrade.Library.ViewModels.Main.Result;

public sealed partial class ResultBarViewModel : ViewModelBase
{
    public ResultBarViewModel(string price, string total)
    {
        RightString = price;
        Total = total;
    }

    [ObservableProperty]
    private string rightString = string.Empty;

    [ObservableProperty]
    private string leftString = string.Empty;

    [ObservableProperty]
    private string total;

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
