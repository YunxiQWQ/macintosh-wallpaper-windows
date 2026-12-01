// Integration checks; compile with the application sources, not into the release EXE.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using MacintoshWallpaper;

internal static class VerifyLockScreen
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS: " + message);
    }
    private static void Pump(int milliseconds)
    {
        DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(10); }
    }
    private static bool MappingExists()
    {
        try { using (var map = MemoryMappedFile.OpenExisting(LockScreenFramePublisher.MappingName)) return true; }
        catch (FileNotFoundException) { return false; }
    }
    private static long ReadHeader(int offset)
    {
        using (var map = MemoryMappedFile.OpenExisting(LockScreenFramePublisher.MappingName, MemoryMappedFileRights.Read))
        using (var view = map.CreateViewAccessor(0, 64, MemoryMappedFileAccess.Read)) return view.ReadInt64(offset);
    }
    private static long WaitForFrame()
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            Pump(50);
            if (MappingExists()) { long frame = ReadHeader(40); if (frame > 0) return frame; }
        }
        throw new InvalidOperationException("No native frame published.");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Directory.CreateDirectory(args[0]);
        AssetBundle assets = AssetBundle.Load();
        var config = new AppConfig { PauseOnFullscreen = false };
        Check(!config.EnableLockScreen, "existing and new installs default to lock-screen output off");
        Check(!MappingExists(), "no other producer owns the test session mapping");
        IntPtr foreground = GetForegroundWindow();
        using (var manager = new DesktopWallpaperManager(assets, config))
        {
            Pump(1200);
            Check(!MappingExists(), "normal desktop rendering allocates no lock-screen mapping");
            config.EnableLockScreen = true;
            manager.ApplyLockScreenChanges();
            long first = WaitForFrame();
            Pump(300);
            Check(ReadHeader(40) > first, "opt-in publishes live frames from the desktop render loop");
            manager.IsPaused = true;
            Pump(200);
            long pausedFrame = ReadHeader(40), pausedTick = ReadHeader(32);
            Pump(5200);
            Check(ReadHeader(40) == pausedFrame && ReadHeader(32) > pausedTick,
                "pause preserves the frame while keeping the warm heartbeat fresh beyond five seconds");
            config.EnableLockScreen = false;
            manager.ApplyLockScreenChanges();
            Check(!MappingExists(), "disabling closes the mapping immediately");
            var surfaces = (System.Collections.IEnumerable)typeof(DesktopWallpaperManager)
                .GetField("_surfaces", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
            foreach (WallpaperSurfaceForm surface in surfaces)
                Check((IntPtr)typeof(D3D11Renderer).GetField("_lockTexture", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(surface.Renderer) == IntPtr.Zero, "disabling frees optional GPU capture resources");

            // A name collision must disable only this optional output, not the desktop.
            using (var collision = MemoryMappedFile.CreateNew(LockScreenFramePublisher.MappingName, 64))
            {
                config.EnableLockScreen = true;
                manager.ApplyLockScreenChanges();
                Pump(200);
                Check(manager.LockScreenError != null, "a mapping collision is reported without crashing the desktop");
            }
            manager.IsPaused = false;
            config.EnableLockScreen = false;
            manager.ApplyLockScreenChanges();
            config.EnableLockScreen = true;
            manager.ApplyLockScreenChanges();
            WaitForFrame();
            Check(manager.LockScreenError == null, "switching the feature off and on recovers from an IPC failure");
        }
        Check(!MappingExists(), "disposing the manager releases the producer");
        uint foregroundProcess;
        GetWindowThreadProcessId(GetForegroundWindow(), out foregroundProcess);
        Check(GetForegroundWindow() == foreground || foregroundProcess != (uint)System.Diagnostics.Process.GetCurrentProcess().Id,
            "wallpaper integration did not take keyboard focus (allowing external user activity)");

        var canvas = new MacCanvas();
        var director = new SceneDirector(assets);
        director.JumpToSceneByName("IconGarden");
        var state = director.UpdateAndCompose(canvas, 0.01, 0, 1, DesktopBehaviorMode.StaticDynamic, true);
        var colors = ColorPalettes.Evaluate(ColorTheme.RainbowLight, 0, 0);
        using (var publisher = new LockScreenFramePublisher(1280, 720))
        using (var renderer = new D3D11Renderer(IntPtr.Zero, 1280, 720))
        {
            renderer.PublishLockScreenFrame(publisher, canvas.Buffer, canvas.ContentHash, state, colors);
            for (int attempt = 0; attempt < 100 && !publisher.HasFrame; attempt++)
            {
                Thread.Sleep(5);
                renderer.PollLockScreenFrames(publisher);
            }
            Check(publisher.HasFrame, "nonblocking GPU readback completes without synchronous Map waits");
            string png = Path.Combine(args[0], "bridge-reference.png");
            renderer.RenderOffscreenPng(1280, 720, canvas.Buffer, state, colors, png);
            using (var map = MemoryMappedFile.OpenExisting(LockScreenFramePublisher.MappingName, MemoryMappedFileRights.Read))
            using (var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
            using (var bitmap = new Bitmap(png))
            {
                var expected = new byte[1280 * 720 * 4];
                var actual = new byte[expected.Length];
                var bits = bitmap.LockBits(new Rectangle(0, 0, 1280, 720), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(bits.Scan0, expected, 0, expected.Length); }
                finally { bitmap.UnlockBits(bits); }
                view.ReadArray(64, actual, 0, actual.Length);
                for (int i = 0; i < actual.Length; i++)
                    if (actual[i] != expected[i]) throw new InvalidOperationException("Published pixel mismatch at " + i);
                Check(true, "published BGRA pixels exactly match the original renderer's PNG output");
            }
            publisher.Resize(7680, 2160);
            Check(publisher.Width == 4096 && publisher.Height == 1152, "oversized displays preserve aspect ratio within bounds");
        }
        return 0;
    }
}
