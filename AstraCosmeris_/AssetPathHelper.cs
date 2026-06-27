using System;
using System.IO;
using System.Text.RegularExpressions;

namespace AstraCosmeris_
{
    public static class AssetPathHelper
    {
        private static readonly Regex SafeSegmentPattern = new("^[A-Za-z0-9_-]+$", RegexOptions.Compiled);

        public static string AssetsRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "assets"));

        public static string NormalizeSegment(string? value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;

            string trimmed = value.Trim();
            if (trimmed.Length > 48) return fallback;
            if (!SafeSegmentPattern.IsMatch(trimmed)) return fallback;

            return trimmed;
        }

        public static string NormalizeOutfit(string? outfit)
        {
            return NormalizeSegment(outfit, "Default");
        }

        public static bool IsInsideAssets(string path)
        {
            string root = EnsureTrailingSeparator(AssetsRoot);
            string fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
        }
    }
}
