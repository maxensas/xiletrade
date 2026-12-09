using CommunityToolkit.Mvvm.ComponentModel;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.ViewModels.Main.Form.Panel;

public sealed partial class MinMaxViewModel : ViewModelBase
{
    [ObservableProperty]
    private StatPanel id = StatPanel.NoStat;

    [ObservableProperty]
    private string text = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValue))]
    private string min = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValue))]
    private string max = string.Empty;

    /// <summary>Min or max set (custom search : filter used).</summary>
    public bool HasValue => Min?.Length > 0 || Max?.Length > 0;

    [ObservableProperty]
    private double slideValue = ModFilter.EMPTYFIELD;

    [ObservableProperty]
    private double slideValueDefault = ModFilter.EMPTYFIELD;

    [ObservableProperty]
    private bool selected = false;

    [ObservableProperty]
    private bool showSlide;

    [ObservableProperty]
    private bool isReversed;

    public double ItemMin => 
        IsReversed ? Max.ToDoubleEmptyField()
        : SlideValue is not ModFilter.EMPTYFIELD ? SlideValue : Min.ToDoubleEmptyField();

    public double ItemMax =>
        !IsReversed ? Max.ToDoubleEmptyField()
        : SlideValue is not ModFilter.EMPTYFIELD ? SlideValue : Min.ToDoubleEmptyField();

    /*
    [ObservableProperty]
    private bool visible;
    */
    public MinMaxViewModel(StatPanel statId, MinMaxModel model)
    {
        id = statId;
        text = model.Text;
        min = model.Min;
        max = model.Max;
        slideValue = model.MinSlide;
        slideValueDefault = model.MinSlideDefault;
        selected = model.Selected;

        if (min.Length is 0 || max.Length > 0)
        {
            showSlide = false;
            return;
        }
        slideValue = slideValueDefault = min.ToDoubleEmptyField();
        showSlide = true;
        return;
    }
}
