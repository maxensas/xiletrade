using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Xiletrade.UI.WPF.Util.Converters;
using ViewBase = Xiletrade.UI.WPF.Views.ViewBase;

namespace Xiletrade.Test.CI.Service;

public class ToolTipScaleTests
{
    [WpfFact]
    public void Tooltip_templates_follow_the_owner_scale_and_default_to_normal_size_without_an_owner()
    {
        var application = CreateApplication();
        try
        {
            foreach (var resultItem in new[] { false, true })
            {
                var model = new ScaleModel { ViewScale = 1.5 };
                var target = new TextBlock { DataContext = new object() };
                var window = new ViewBase { DataContext = model, Content = new Grid { Children = { target } } };
                try
                {
                    FlushBindings();
                    var tooltip = CreateToolTip(target, resultItem);
                    var transform = GetScale(tooltip);
                    Assert.Equal(1.5, transform.ScaleX);
                    Assert.Equal(1.5, transform.ScaleY);

                    model.ViewScale = 2;
                    FlushBindings();
                    Assert.Equal(2, transform.ScaleX);
                    Assert.Equal(2, transform.ScaleY);

                    window.DataContext = new object();
                    FlushBindings();
                    Assert.Equal(1, transform.ScaleX);
                    Assert.Equal(1, transform.ScaleY);
                    var scaleBinding = BindingOperations.GetBindingExpression(window, ViewBase.ContentScaleProperty);
                    Assert.True(scaleBinding is null || scaleBinding.Status == BindingStatus.Active,
                        $"An unscaled owner has an invalid scale binding: {scaleBinding?.Status}");

                    model.ViewScale = 3;
                    FlushBindings();
                    Assert.Equal(1, transform.ScaleX);
                    window.DataContext = new ScaleModel { ViewScale = 1.25 };
                    FlushBindings();
                    Assert.Equal(1.25, transform.ScaleX);
                    Assert.Equal(1.25, transform.ScaleY);

                    tooltip.PlacementTarget = null;
                    FlushBindings();
                    Assert.Equal(1, transform.ScaleX);
                    Assert.Equal(1, transform.ScaleY);
                }
                finally
                {
                    window.Close();
                }

                var unscaled = GetScale(CreateToolTip(new TextBlock { DataContext = new object() }, resultItem));
                Assert.Equal(1, unscaled.ScaleX);
                Assert.Equal(1, unscaled.ScaleY);
            }
        }
        finally
        {
            application.Shutdown();
        }
    }

    private static Application CreateApplication()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // Isolate the production template from application assets and startup services.
        foreach (var key in new[] { "ForegroundBrush", "WindowBackgroundBrush", "DarkBackgroundBrush",
            "DarkBackgroundResultBrush", "TipDarkBackgroundBrush" })
        {
            application.Resources[key] = Brushes.Black;
        }
        foreach (var key in new[] { "ImgHelp", "ImgTier", "ImgMod", "Poe1", "Poe2", "ImgTag", "ImgCraft",
            "ImgInfo", "ImgStarViolet", "ImgStarGolden", "ImgStarSilver", "ImgStarBronze", "ImgNinjaLogo",
            "ImgEmojiHappyVery", "ImgEmojiHappy", "ImgEmojiNeutral", "ImgEmojiCrying", "ImgEmojiAngry" })
        {
            application.Resources[key] = new DrawingImage();
        }
        application.Resources["isUrlConverter"] = new IsUrlConverter();
        var assembly = typeof(ViewBase).Assembly.GetName().Name;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"/{assembly};component/Themes/ToolTip.xaml", UriKind.Relative)
        });
        return application;
    }

    private static ToolTip CreateToolTip(FrameworkElement target, bool resultItem)
    {
        var tooltip = new ToolTip { PlacementTarget = target, Content = "Test" };
        tooltip.Style = (Style)Application.Current.Resources[resultItem ? "resultItem" : typeof(ToolTip)];
        tooltip.ApplyTemplate();
        FlushBindings();
        return tooltip;
    }

    private static ScaleTransform GetScale(ToolTip tooltip)
    {
        var border = Assert.IsType<Border>(tooltip.Template.FindName("Bd", tooltip));
        return Assert.IsType<ScaleTransform>(Assert.IsType<TransformGroup>(border.LayoutTransform).Children[0]);
    }

    private static void FlushBindings() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    public sealed class ScaleModel : INotifyPropertyChanged
    {
        private double _scale;
        public event PropertyChangedEventHandler PropertyChanged;
        public double ViewScale
        {
            get => _scale;
            set
            {
                _scale = value;
                PropertyChanged?.Invoke(this, new(nameof(ViewScale)));
            }
        }
    }
}
