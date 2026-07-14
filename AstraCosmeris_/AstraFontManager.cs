using System;
using System.IO;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace AstraCosmeris_
{
    public static class AstraFontManager
    {
        public const string DisplayFontFamilyName = "Starborn Vietnamese";
        private static readonly Lazy<WpfFontFamily> DisplayFontLoader = new(LoadDisplayFont);

        public static WpfFontFamily DisplayFont => DisplayFontLoader.Value;

        private static WpfFontFamily LoadDisplayFont()
        {
            string fontPath = AssetPathHelper.GetAssetPath("Starborn.ttf");
            string familyName = DisplayFontFamilyName;

            if (!File.Exists(fontPath))
            {
                fontPath = AssetPathHelper.GetAssetPath("Starborn_old.ttf");
                familyName = "Starborn";
            }

            if (!File.Exists(fontPath))
                return new WpfFontFamily("Segoe UI");

            string directory = Path.GetDirectoryName(fontPath) ?? AppContext.BaseDirectory;
            if (!directory.EndsWith(Path.DirectorySeparatorChar))
                directory += Path.DirectorySeparatorChar;

            return new WpfFontFamily(new Uri(directory, UriKind.Absolute), $"./#{familyName}");
        }
    }
}
