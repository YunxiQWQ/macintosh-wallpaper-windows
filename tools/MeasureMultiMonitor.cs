using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MacintoshWallpaper;

internal static class MeasureMultiMonitor
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        int seconds = args.Length > 0 ? int.Parse(args[0]) : 10;
        var config = new AppConfig { EnableLockScreen = true, MultiMonitorCompatibility = true, PauseOnFullscreen = false, SelectedScene = "IconGarden" };
        var process = Process.GetCurrentProcess();
        double cpuStart = process.TotalProcessorTime.TotalSeconds;
        var elapsed = Stopwatch.StartNew();
        using (var manager = new DesktopWallpaperManager(AssetBundle.Load(), config))
        {
            while (elapsed.Elapsed.TotalSeconds < seconds) { Application.DoEvents(); Thread.Sleep(10); }
            var renderLock = typeof(DesktopWallpaperManager).GetField("_renderLock", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
            lock (renderLock)
            {
                var surfaces = (System.Collections.IEnumerable)typeof(DesktopWallpaperManager)
                    .GetField("_surfaces", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                foreach (WallpaperSurfaceForm surface in surfaces)
                {
                    var renderer = surface.Renderer;
                    Console.WriteLine("DISPLAY " + surface.TargetMonitorBounds + " GPU=" + renderer.DisplayAdapterName +
                        " submitted=" + renderer.SubmittedFrames + " fps=" + (renderer.SubmittedFrames / elapsed.Elapsed.TotalSeconds).ToString("F1") +
                        " busySkipped=" + renderer.SkippedBusyFrames + " maxPresentMs=" + renderer.WorstPresentMilliseconds.ToString("F3") +
                        " warmFrames=" + renderer.CompletedLockScreenFrames + " nonblockingMisses=" + renderer.ReadbackNotReady);
                }
            }
        }
        process.Refresh();
        Console.WriteLine("wallSeconds=" + elapsed.Elapsed.TotalSeconds.ToString("F2") + " cpuSeconds=" +
            (process.TotalProcessorTime.TotalSeconds - cpuStart).ToString("F3") + " workingSetMiB=" + (process.WorkingSet64 / 1048576.0).ToString("F1"));
        return 0;
    }
}
