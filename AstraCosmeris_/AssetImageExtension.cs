using System;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

namespace AstraCosmeris_
{
    [MarkupExtensionReturnType(typeof(BitmapImage))]
    public sealed class AssetImageExtension : MarkupExtension
    {
        public string AssetPath { get; set; } = "";
        public int DecodePixelWidth { get; set; } = 640;

        public AssetImageExtension()
        {
        }

        public AssetImageExtension(string assetPath)
        {
            AssetPath = assetPath;
        }

        public override object? ProvideValue(IServiceProvider serviceProvider)
        {
            return AssetPathHelper.LoadBitmap(AssetPath, DecodePixelWidth);
        }
    }
}
