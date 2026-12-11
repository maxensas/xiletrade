using System;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

namespace Xiletrade.UI.WPF.Util.Extensions;

public class ImageAssetExtension : MarkupExtension
{
    private static readonly string pack = "pack://application:,,,/Xiletrade;component/Assets/";

    public string Path { get; set; }

    public ImageAssetExtension() { }

    public ImageAssetExtension(string path)
    {
        Path = path;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrEmpty(Path))
            return null;


        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri($"{pack}{Path}", UriKind.Absolute);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        if (bitmap.CanFreeze)
            bitmap.Freeze();

        return bitmap;
    }
}
