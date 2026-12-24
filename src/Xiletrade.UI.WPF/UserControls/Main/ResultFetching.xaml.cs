using System.Windows;
using System.Windows.Controls;
using Xiletrade.Library.ViewModels.Main.Result;

namespace Xiletrade.UI.WPF.UserControls.Main;

/// <summary>
/// Result bar while waiting for the trade website : spinner, label and cancel button.
/// </summary>
public partial class ResultFetching : UserControl
{
    /// <summary>Bar of the view (quick, bulk or shop) : waiting or cancelled state.</summary>
    public static readonly DependencyProperty BarProperty =
        DependencyProperty.Register(nameof(Bar), typeof(ResultBarViewModel), typeof(ResultFetching), new PropertyMetadata(null));

    public ResultBarViewModel Bar
    {
        get => (ResultBarViewModel)GetValue(BarProperty);
        set => SetValue(BarProperty, value);
    }

    public ResultFetching()
    {
        InitializeComponent();
    }
}
