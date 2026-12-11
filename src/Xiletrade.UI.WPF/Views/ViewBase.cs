using System.Windows;
using System.Windows.Data;
using System.ComponentModel;
using Xiletrade.Library.Views;
using Xiletrade.UI.WPF.Util.Extensions;

namespace Xiletrade.UI.WPF.Views;

public class ViewBase : Window, IViewBase
{
    // Tooltip popups have their own visual tree. Their placement targets inherit
    // this value even when an item or a nested control supplies its own DataContext.
    public static readonly DependencyProperty ContentScaleProperty = DependencyProperty.RegisterAttached(
        "ContentScale", typeof(double), typeof(ViewBase),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.Inherits));

    public static double GetContentScale(DependencyObject target) => (double)target.GetValue(ContentScaleProperty);

    public static void SetContentScale(DependencyObject target, double value) => target.SetValue(ContentScaleProperty, value);

    public ViewBase() : base()
    {
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is not null && TypeDescriptor.GetProperties(args.NewValue)["ViewScale"] is not null)
        {
            SetBinding(ContentScaleProperty, new Binding("ViewScale")
            {
                Source = args.NewValue,
                Mode = BindingMode.OneWay,
                FallbackValue = 1d,
                TargetNullValue = 1d
            });
        }
        else
        {
            ClearValue(ContentScaleProperty);
        }
    }

    public void Center(double scale) => this.CenterView(scale);
}
