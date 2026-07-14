using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using WpfPoint = System.Windows.Point;

namespace AstraCosmeris_
{
    internal static class MonitorWorkAreaHelper
    {
        private const uint MonitorDefaultToNearest = 0x00000002;

        public static Rect GetWorkArea(Window? anchor)
        {
            IntPtr handle = anchor == null ? IntPtr.Zero : new WindowInteropHelper(anchor).Handle;
            IntPtr monitor = handle != IntPtr.Zero
                ? MonitorFromWindow(handle, MonitorDefaultToNearest)
                : MonitorFromPoint(GetCursorPoint(), MonitorDefaultToNearest);

            if (monitor == IntPtr.Zero || !TryGetMonitorInfo(monitor, out MonitorInfo info))
                return SystemParameters.WorkArea;

            return ConvertMonitorRectToWpf(anchor, handle, info.WorkArea);
        }

        public static Rect GetCursorWorkArea(Window? coordinateAnchor = null)
        {
            NativePoint cursor = GetCursorPoint();
            IntPtr monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero || !TryGetMonitorInfo(monitor, out MonitorInfo info))
                return GetWorkArea(coordinateAnchor);

            IntPtr handle = coordinateAnchor == null ? IntPtr.Zero : new WindowInteropHelper(coordinateAnchor).Handle;
            return ConvertMonitorRectToWpf(coordinateAnchor, handle, info.WorkArea);
        }

        public static void ClampToCurrentMonitor(Window window)
        {
            Rect workArea = GetWorkArea(window);
            double width = GetWindowWidth(window);
            double height = GetWindowHeight(window);

            double maxLeft = Math.Max(workArea.Left, workArea.Right - width);
            double maxTop = Math.Max(workArea.Top, workArea.Bottom - height);
            window.Left = Math.Clamp(window.Left, workArea.Left, maxLeft);
            window.Top = Math.Clamp(window.Top, workArea.Top, maxTop);
        }

        public static WpfPoint ScreenPixelsToWpf(Window anchor, double screenX, double screenY)
        {
            IntPtr handle = new WindowInteropHelper(anchor).Handle;
            if (handle != IntPtr.Zero && GetWindowRect(handle, out NativeRect windowRect))
            {
                Matrix fromDevice = HwndSource.FromHwnd(handle)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                double scaleX = fromDevice.M11 == 0 ? 1 : fromDevice.M11;
                double scaleY = fromDevice.M22 == 0 ? 1 : fromDevice.M22;
                double anchorLeft = double.IsNaN(anchor.Left) ? windowRect.Left * scaleX : anchor.Left;
                double anchorTop = double.IsNaN(anchor.Top) ? windowRect.Top * scaleY : anchor.Top;
                return new WpfPoint(
                    anchorLeft + (screenX - windowRect.Left) * scaleX,
                    anchorTop + (screenY - windowRect.Top) * scaleY);
            }

            return new WpfPoint(screenX, screenY);
        }

        private static Rect ConvertMonitorRectToWpf(Window? anchor, IntPtr handle, NativeRect monitorRect)
        {
            if (anchor != null && handle != IntPtr.Zero && GetWindowRect(handle, out NativeRect windowRect))
            {
                Matrix fromDevice = HwndSource.FromHwnd(handle)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                double scaleX = fromDevice.M11 == 0 ? 1 : fromDevice.M11;
                double scaleY = fromDevice.M22 == 0 ? 1 : fromDevice.M22;
                double anchorLeft = double.IsNaN(anchor.Left) ? windowRect.Left * scaleX : anchor.Left;
                double anchorTop = double.IsNaN(anchor.Top) ? windowRect.Top * scaleY : anchor.Top;

                double left = anchorLeft + (monitorRect.Left - windowRect.Left) * scaleX;
                double top = anchorTop + (monitorRect.Top - windowRect.Top) * scaleY;
                double right = anchorLeft + (monitorRect.Right - windowRect.Left) * scaleX;
                double bottom = anchorTop + (monitorRect.Bottom - windowRect.Top) * scaleY;
                return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
            }

            double dpiScaleX = 1;
            double dpiScaleY = 1;
            if (System.Windows.Application.Current?.MainWindow is Visual visual)
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(visual);
                dpiScaleX = Math.Max(0.1, dpi.DpiScaleX);
                dpiScaleY = Math.Max(0.1, dpi.DpiScaleY);
            }

            return new Rect(
                monitorRect.Left / dpiScaleX,
                monitorRect.Top / dpiScaleY,
                Math.Max(0, monitorRect.Right - monitorRect.Left) / dpiScaleX,
                Math.Max(0, monitorRect.Bottom - monitorRect.Top) / dpiScaleY);
        }

        private static double GetWindowWidth(Window window)
        {
            double width = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            return double.IsNaN(width) || width <= 0 ? 1 : width;
        }

        private static double GetWindowHeight(Window window)
        {
            double height = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
            return double.IsNaN(height) || height <= 0 ? 1 : height;
        }

        private static NativePoint GetCursorPoint()
        {
            return GetCursorPos(out NativePoint point) ? point : new NativePoint();
        }

        private static bool TryGetMonitorInfo(IntPtr monitor, out MonitorInfo info)
        {
            info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(monitor, ref info);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr windowHandle, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect MonitorArea;
            public NativeRect WorkArea;
            public uint Flags;
        }
    }
}
