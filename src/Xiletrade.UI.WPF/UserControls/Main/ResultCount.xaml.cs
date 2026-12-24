using System.Windows;
using System.Windows.Controls;

namespace Xiletrade.UI.WPF.UserControls.Main;

/// <summary>
/// Number of results of the result bar (top right), with a spinner while new results are fetched.
/// </summary>
public partial class ResultCount : UserControl
{
    /// <summary>Result bar hovered : text in white, as the line under the price.</summary>
    public static readonly DependencyProperty IsHoverProperty =
        DependencyProperty.Register(nameof(IsHover), typeof(bool), typeof(ResultCount), new PropertyMetadata(false));

    public bool IsHover
    {
        get => (bool)GetValue(IsHoverProperty);
        set => SetValue(IsHoverProperty, value);
    }

    public ResultCount()
    {
        InitializeComponent();
    }
}
