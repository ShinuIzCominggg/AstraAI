using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace AstraCosmeris_
{
    public static class AssetPathHelper
    {
        private static readonly Regex SafeSegmentPattern = new("^[A-Za-z0-9_-]+$", RegexOptions.Compiled);
        private static readonly object BitmapCacheLock = new();
        private const long MaxBitmapCacheBytes = 32L * 1024 * 1024;
        private const int MaxBitmapCacheEntries = 64;
        private static readonly Dictionary<string, CacheEntry> BitmapCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> BitmapLru = new();
        private static long bitmapCacheBytes;

        private sealed class CacheEntry
        {
            public required BitmapImage Bitmap { get; init; }
            public required long EstimatedBytes { get; init; }
            public required LinkedListNode<string> Node { get; init; }
        }

        public static string AssetsRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "assets"));

        public static string NormalizeAssetRelativePath(string? relativePath)
        {
            string clean = (relativePath ?? "").Trim().Replace('\\', '/').TrimStart('/');
            if (clean.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
                clean = clean["assets/".Length..];

            return clean;
        }

        public static string GetAssetPath(string relativePath)
        {
            string clean = NormalizeAssetRelativePath(relativePath).Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(AssetsRoot, clean));
            return IsInsideAssets(fullPath) ? fullPath : "";
        }

        public static BitmapImage? LoadBitmap(string relativePath, int decodePixelWidth = 0)
        {
            string clean = NormalizeAssetRelativePath(relativePath);
            if (string.IsNullOrWhiteSpace(clean))
                return null;

            string cacheKey = $"{clean}|{Math.Max(0, decodePixelWidth)}";
            lock (BitmapCacheLock)
            {
                if (BitmapCache.TryGetValue(cacheKey, out CacheEntry? cached))
                {
                    BitmapLru.Remove(cached.Node);
                    BitmapLru.AddFirst(cached.Node);
                    return cached.Bitmap;
                }
            }

            string fullPath = GetAssetPath(clean);
            BitmapImage? fromDisk = LoadBitmapFile(fullPath, decodePixelWidth);

            if (fromDisk != null)
            {
                CacheBitmap(cacheKey, fromDisk);
                return fromDisk;
            }

            BitmapImage? embedded = TryLoadEmbeddedBitmap(clean, decodePixelWidth);
            if (embedded != null)
                CacheBitmap(cacheKey, embedded);

            return embedded;
        }

        public static BitmapImage? LoadBitmapFile(string? fullPath, int decodePixelWidth = 0)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                return null;

            try
            {
                using FileStream stream = new(
                    fullPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                return LoadBitmapFromStream(stream, decodePixelWidth);
            }
            catch
            {
                return null;
            }
        }

        private static BitmapImage? TryLoadEmbeddedBitmap(string clean, int decodePixelWidth)
        {
            try
            {
                Uri resourceUri = new($"/AstraCosmeris_;component/assets/{clean}", UriKind.Relative);
                System.Windows.Resources.StreamResourceInfo? resource = System.Windows.Application.GetResourceStream(resourceUri);
                if (resource?.Stream == null)
                    return null;

                using (resource.Stream)
                    return LoadBitmapFromStream(resource.Stream, decodePixelWidth);
            }
            catch
            {
                return null;
            }
        }

        private static BitmapImage LoadBitmapFromStream(Stream stream, int decodePixelWidth)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (decodePixelWidth > 0)
                bitmap.DecodePixelWidth = decodePixelWidth;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        private static void CacheBitmap(string key, BitmapImage bitmap)
        {
            lock (BitmapCacheLock)
            {
                if (BitmapCache.TryGetValue(key, out CacheEntry? existing))
                {
                    bitmapCacheBytes -= existing.EstimatedBytes;
                    BitmapLru.Remove(existing.Node);
                }

                var node = BitmapLru.AddFirst(key);
                long estimatedBytes = Math.Max(1L, (long)bitmap.PixelWidth * bitmap.PixelHeight * 4);
                BitmapCache[key] = new CacheEntry { Bitmap = bitmap, EstimatedBytes = estimatedBytes, Node = node };
                bitmapCacheBytes += estimatedBytes;
                TrimBitmapCacheLocked(MaxBitmapCacheBytes, MaxBitmapCacheEntries);
            }
        }

        public static void TrimBitmapCache(long targetBytes = 8L * 1024 * 1024)
        {
            lock (BitmapCacheLock)
                TrimBitmapCacheLocked(Math.Max(0, targetBytes), MaxBitmapCacheEntries);
        }

        private static void TrimBitmapCacheLocked(long targetBytes, int targetEntries)
        {
            while ((bitmapCacheBytes > targetBytes || BitmapCache.Count > targetEntries) && BitmapLru.Last != null)
            {
                string key = BitmapLru.Last.Value;
                BitmapLru.RemoveLast();
                if (BitmapCache.Remove(key, out CacheEntry? removed))
                    bitmapCacheBytes -= removed.EstimatedBytes;
            }
        }

        public static void ClearBitmapCache()
        {
            lock (BitmapCacheLock)
            {
                BitmapCache.Clear();
                BitmapLru.Clear();
                bitmapCacheBytes = 0;
            }
        }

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
