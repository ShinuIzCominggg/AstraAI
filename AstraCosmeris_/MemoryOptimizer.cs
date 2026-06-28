using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    internal static class MemoryOptimizer
    {
        private static bool trimQueued;

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr process, nint minimumWorkingSetSize, nint maximumWorkingSetSize);

        public static void TrimSoon()
        {
            if (trimQueued) return;
            trimQueued = true;

            Dispatcher dispatcher = System.Windows.Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
            var timer = new DispatcherTimer(DispatcherPriority.ContextIdle, dispatcher)
            {
                Interval = TimeSpan.FromSeconds(3)
            };

            timer.Tick += (_, _) =>
            {
                timer.Stop();
                trimQueued = false;
                TrimNow();
            };
            timer.Start();
        }

        public static void TrimNow()
        {
            try
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);

                using Process process = Process.GetCurrentProcess();
                SetProcessWorkingSetSize(process.Handle, -1, -1);
            }
            catch { }
        }
    }
}
