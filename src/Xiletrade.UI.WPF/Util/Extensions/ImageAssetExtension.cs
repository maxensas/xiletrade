using SkiaSharp;
using Svg.Skia;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Policy;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;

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


        if (Path.EndsWith(".svg"))
        {
            return LoadSvg($"{pack}{Path}");
        }
        else
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri($"{pack}{Path}", UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.None;
            bmp.EndInit();
            if (bmp.CanFreeze)
                bmp.Freeze();
            return bmp;
        }


        return null;
    }
    public static BitmapImage LoadSvg(string path, float scale = 1f)
    {
        using var svg = new SKSvg();
        var uri = new Uri(path, UriKind.Absolute);

        var resource = Application.GetResourceStream(uri)
            ?? throw new FileNotFoundException(path);

        using var svgStream = resource.Stream;

        svg.Load(svgStream);

        using var stream = new MemoryStream();

        svg.Picture!.ToImage(
            stream,
            SKColors.Transparent,
            SKEncodedImageFormat.Png,
            100,
            scale,
            scale,
            SKColorType.Rgba8888,
            SKAlphaType.Premul,
            SKColorSpace.CreateSrgb());

        stream.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();

        return image;
    }
}
