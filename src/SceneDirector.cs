using System;
using System.Collections.Generic;

namespace MacintoshWallpaper
{
    public enum RampDir
    {
        None = 0,
        Right = 1,
        Left = 2,
        Down = 3,
        Up = 4
    }

    public enum DesktopBehaviorMode
    {
        LiveContinuous = 0,     // 常驻 60fps 动态桌面壁纸 (Windows 推荐默认)
        MacOSDecelerate = 1,    // macOS 原生模式: 屏保空闲时漫游，唤醒/操作桌面时平滑减速停靠
        StaticDynamic = 2       // 静态高精壁纸 + 实时时钟 & 昼夜/光谱色彩渐变
    }

    public struct FrameRenderState
    {
        public float ScrollX;
        public float ScrollY;
        public float YawDeg;    // -22.5 or +22.5
        public float PitchDeg;  // 45.0
        public float ZoomScale; // 1.0 = exact macOS Sequoia default (112.33 Mac px width)
        public RampDir Ramp;
        public float ScaleProgress; // 0.0 = scaled out (empty), 1.0 = full 0.44 pixel tiles
        public bool TransitionIn;
        public int SceneSerial;
    }

    public class SubSceneClip
    {
        public string SceneName;
        public string SubName;
        public float YawDeg;
        public float PitchDeg = 45f;
        public float StartX, StartY;
        public float EndX, EndY;
        public float Duration;
        public RampDir Ramp;
        public Action<SceneDirector, MacCanvas, float> CustomOverlay;
    }

    public class SceneDirector
    {
        private readonly AssetBundle _assets;
        private readonly List<SubSceneClip> _playlist = new List<SubSceneClip>();
        private readonly Random _rng = new Random();

        private int _clipIndex = 0;
        private double _clipElapsed = 0.0;
        private int _sceneSerial = 0;
        private double _totalTime = 0.0;

        // Cached clock strings (updated 1x/sec -> 0 GC allocations per frame!)
        private int _cachedSec = -1;
        private string _cachedSys6Time12 = "";
        private string _cachedSys6Time24 = "";
        private string _cachedSys6Date = "";
        private string _cachedSys1DateTime = "";
        private string _cachedCalcTime = "";

        // For macOS Decelerate-to-Desktop mode
        private double _motionSpeedFactor = 1.0;

        public string LockedSceneName = null; // null or "All" = full playlist

        private void RefreshClockStringsIfNeeded()
        {
            DateTime now = DateTime.Now;
            int secKey = now.Hour * 3600 + now.Minute * 60 + now.Second;
            if (secKey == _cachedSec) return;
            _cachedSec = secKey;

            int h12 = now.Hour % 12;
            if (h12 == 0) h12 = 12;
            _cachedSys6Time12 = string.Format("{0}:{1:D2}:{2:D2} {3}", h12, now.Minute, now.Second, now.Hour >= 12 ? "PM" : "AM");
            _cachedSys6Time24 = now.ToString("HH:mm:ss");
            _cachedSys6Date = string.Format("{0}/{1}/{2:D2}", now.Month, now.Day, now.Year % 100);
            _cachedSys1DateTime = string.Format("{0:D2}/{1:D2}/{2:D2}  {3:D2}:{4:D2}:{5:D2}",
                now.Month, now.Day, now.Year % 100, now.Hour, now.Minute, now.Second);
            _cachedCalcTime = now.ToString("HH.mm");
        }

        public SceneDirector(AssetBundle assets, int seedOffset = 0)
        {
            _assets = assets;
            BuildAuthenticPrograms();
            _clipIndex = Math.Abs(Environment.TickCount + seedOffset * 7919) % _playlist.Count;
            _clipElapsed = 3.2f; // Start already scaled-in on launch so desktop looks crisp immediately!
            _sceneSerial = _clipIndex;
        }

        public IReadOnlyList<SubSceneClip> Clips { get { return _playlist; } }

        private static float EaseOutCubic(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Math.Max(0f, Math.Min(1f, t));
        }

        private void BuildAuthenticPrograms()
        {
            // =========================================================================
            // 1. IconGarden.program (Verbatim Apple Macintosh 40th Anniversary script!)
            // =========================================================================
            Action<SceneDirector, MacCanvas, float> iconGardenOverlay = (dir, canvas, t) =>
            {
                double gt = dir._totalTime;
                // Exact Apple IconGarden.program coordinates (inclusive bottom-left (X, Y) -> top-left (X, Y - H + 1))!
                canvas.DrawSprite(_assets.Sprites["Trash"],    (int)(gt * 0.6) % 2,  347, 208 - 31, false);
                canvas.DrawSprite(_assets.Sprites["Clarus"],   (int)(gt * 2.2) % 2,  279, 212 - 31, false);
                canvas.DrawSprite(_assets.Sprites["HappyMac"], (int)(gt * 2.5) % 14, 241, 186 - 31, false);
                canvas.DrawSprite(_assets.Sprites["Disks"],    (int)(gt * 0.8) % 2,  304, 159 - 31, false);
                canvas.DrawSprite(_assets.Sprites["ResEdit"],  (int)(gt * 4.0) % 19, 263, 128 - 31, false);
                canvas.DrawSprite(_assets.Sprites["CloseBox"], (int)(gt * 1.5) % 4,  141, 162 - 31, false);
                canvas.DrawSprite(_assets.Sprites["Bomb"],     (int)(gt * 6.0) % 4,  340, 135 - 31, false);
                // Blinking caret at 241, 128 size 1, 15
                if (((int)(gt * 2.0) % 2) == 0)
                    canvas.FillRect(241, 128 - 14, 1, 15, true);
                // Animated Watch cursor at 215, 151 & spinning Beachball at 171, 180
                canvas.DrawCursor(_assets.Cursors["Watch"], (int)(gt * 4.0), 215 + 6, 151 - 8);
                canvas.DrawCursor(_assets.Cursors["Ball"],  (int)(gt * 6.0), 171 + 7, 180 - 8);
            };

            _playlist.Add(new SubSceneClip { SceneName = "IconGarden", SubName = "hero",  YawDeg = -22.5f, StartX = 120, StartY = 171, EndX = 392, EndY = 171, Duration = 27f, Ramp = RampDir.Right, CustomOverlay = iconGardenOverlay });
            _playlist.Add(new SubSceneClip { SceneName = "IconGarden", SubName = "upper", YawDeg =  22.5f, StartX = 392, StartY = 121, EndX = 120, EndY = 121, Duration = 27f, Ramp = RampDir.Left,  CustomOverlay = iconGardenOverlay });
            _playlist.Add(new SubSceneClip { SceneName = "IconGarden", SubName = "lower", YawDeg = -22.5f, StartX = 392, StartY = 201, EndX = 120, EndY = 201, Duration = 27f, Ramp = RampDir.Left,  CustomOverlay = iconGardenOverlay });

            // =========================================================================
            // 2. System6ControlPanel.program (Verbatim Apple script + LIVE Geneva12 Clock & Date!)
            // =========================================================================
            Action<MacCanvas, int, float, bool> drawSys6Base = (canvas, caretMode, sliderY, use24h) =>
            {
                RefreshClockStringsIfNeeded();
                FontAsset geneva = _assets.Fonts["Geneva12"];

                // Exact 0-diff RadioButtons: inclusive bottom-left (333,122)->(333,107), (357,107), (381,107)
                canvas.DrawSprite(_assets.Sprites["RadioButton"], caretMode == 0 ? 2 : 0, 333, 107, false);
                canvas.DrawSprite(_assets.Sprites["RadioButton"], caretMode == 1 ? 2 : 0, 357, 107, false);
                canvas.DrawSprite(_assets.Sprites["RadioButton"], caretMode == 2 ? 2 : 0, 381, 107, false);

                // Blinking caret at (364, 104) size 1, 15 -> top-left (364, 90)
                double rate = caretMode == 0 ? 1.0 : (caretMode == 1 ? 2.2 : 4.8);
                if (((int)(_totalTime * rate) % 2) == 0)
                    canvas.FillRect(364, 90, 1, 15, true);

                // Exact 0-diff 12hr / 24hr RadioButtons: (266, 207)->(266, 192) and (311, 207)->(311, 192)
                canvas.DrawSprite(_assets.Sprites["RadioButton"], use24h ? 0 : 2, 266, 192, false);
                canvas.DrawSprite(_assets.Sprites["RadioButton"], use24h ? 2 : 0, 311, 192, false);

                // LIVE REAL-TIME CLOCK below clock icon at y=169..181, centered at x=292!
                string timeStr = use24h ? _cachedSys6Time24 : _cachedSys6Time12;
                canvas.FillRect(244, 168, 102, 14, false);
                canvas.DrawText(geneva, timeStr, 294 - canvas.MeasureText(geneva, timeStr) / 2, 169, false);

                // LIVE REAL-TIME DATE below calendar icon at y=242..254, centered at x=294!
                string dateStr = _cachedSys6Date;
                canvas.FillRect(248, 241, 92, 14, false);
                canvas.DrawText(geneva, dateStr, 294 - canvas.MeasureText(geneva, dateStr) / 2, 242, false);

                // Speaker Volume slider thumb centered on track (x=384..401, center=395)
                canvas.DrawSprite(_assets.Sprites["Slider"], 0, 384, (int)Math.Round(sliderY) - 5, false);
            };

            _playlist.Add(new SubSceneClip
            {
                SceneName = "System6ControlPanel", SubName = "categories",
                YawDeg = 22.5f, StartX = 142, StartY = 40, EndX = 142, EndY = 290, Duration = 25f, Ramp = RampDir.Down,
                CustomOverlay = (dir, c, t) => drawSys6Base(c, 1, 225f, false)
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "System6ControlPanel", SubName = "insertion_point",
                YawDeg = -22.5f, StartX = 302, StartY = 100, EndX = 416, EndY = 100, Duration = 19f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    // Exact mouse choreography from Apple's System6ControlPanel.program lines 73-93!
                    int mode = 1;
                    float mx = 290, my = 214;
                    if (t < 5f) { mx = 290; my = 214; }
                    else if (t < 6.5f) { float u = EaseOutCubic((t - 5f) / 1.5f); mx = Lerp(290, 333, u); my = Lerp(214, 122, u); }
                    else if (t < 7.0f) { mx = 333; my = 122; }
                    else if (t < 8.25f) { mx = 333; my = 122; mode = 0; }
                    else if (t < 8.75f) { mode = 0; float u = EaseOutCubic((t - 8.25f) / 0.5f); mx = Lerp(333, 357, u); my = 122; }
                    else if (t < 10.25f) { mx = 357; my = 122; mode = 1; }
                    else if (t < 10.75f) { mode = 1; float u = EaseOutCubic((t - 10.25f) / 0.5f); mx = Lerp(357, 381, u); my = 122; }
                    else if (t < 12.75f) { mx = 381; my = 122; mode = 2; }
                    else { mode = 2; float u = EaseOutCubic((t - 12.75f) / 1.0f); mx = Lerp(381, 428, u); my = Lerp(122, 123, u); }

                    drawSys6Base(c, mode, 225f, false);
                    c.DrawCursor(_assets.Cursors["Arrow"], 0, mx, my);
                }
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "System6ControlPanel", SubName = "volume",
                YawDeg = 22.5f, StartX = 395, StartY = 270, EndX = 395, EndY = 160, Duration = 15f, Ramp = RampDir.Up,
                CustomOverlay = (dir, c, t) =>
                {
                    // Exact volume slider drag from System6ControlPanel.program lines 117-134!
                    float sy = 225f, mx = 450f, my = 199f;
                    if (t < 3.5f) { mx = 450f; my = 199f; }
                    else if (t < 4.5f) { float u = EaseOutCubic((t - 3.5f) / 1f); mx = Lerp(450, 403, u); my = Lerp(199, 225, u); }
                    else if (t < 5.0f) { mx = 403; my = 225; }
                    else if (t < 6.0f) { float u = EaseOutCubic((t - 5.0f) / 1f); sy = Lerp(225, 201, u); mx = 403; my = sy; }
                    else if (t < 6.5f) { sy = 201; mx = 403; my = 201; }
                    else if (t < 7.5f) { float u = EaseOutCubic((t - 6.5f) / 1f); sy = Lerp(201, 177, u); mx = 403; my = sy; }
                    else { sy = 177; float u = EaseOutCubic((t - 7.5f) / 1f); mx = Lerp(403, 440, u); my = Lerp(177, 189, u); }

                    drawSys6Base(c, 1, sy, false);
                    c.DrawCursor(_assets.Cursors["Arrow"], 0, mx, my);
                }
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "System6ControlPanel", SubName = "time",
                YawDeg = 22.5f, StartX = 228, StartY = 170, EndX = 368, EndY = 170, Duration = 15f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) => drawSys6Base(c, 1, 188f, false)
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "System6ControlPanel", SubName = "date",
                YawDeg = -22.5f, StartX = 388, StartY = 244, EndX = 228, EndY = 244, Duration = 16f, Ramp = RampDir.Left,
                CustomOverlay = (dir, c, t) => drawSys6Base(c, 1, 188f, false)
            });

            // =========================================================================
            // 3. MacWrite1984 ("On January 24th, Apple Computer will introduce Macintosh...")
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "MacWrite1984", SubName = "intro1984",
                YawDeg = -22.5f, StartX = 185, StartY = 128, EndX = 330, EndY = 156, Duration = 22f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    if (((int)(dir._totalTime * 2.0) % 2) == 0)
                        c.FillRect(298, 169, 1, 11, true);
                }
            });

            // =========================================================================
            // 4. MacPaint (FatBits Happy Mac pixel editor with Pencil cursor!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "MacPaint", SubName = "fatbits",
                YawDeg = 22.5f, StartX = 135, StartY = 195, EndX = 285, EndY = 155, Duration = 21f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    float u = EaseOutCubic((t - 3f) / 12f);
                    float px = Lerp(235f, 196f, u);
                    float py = Lerp(232f, 206f, u);
                    c.DrawCursor(_assets.Cursors["Pencil"], 0, px, py);
                }
            });

            // =========================================================================
            // 5. MacPaintHello (Progressive cursive "hello" brush calligraphy!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "MacPaintHello", SubName = "hello",
                YawDeg = -22.5f, StartX = 195, StartY = 155, EndX = 365, EndY = 155, Duration = 20f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    SpriteAsset hello = _assets.Sprites["HelloCalligraphy"];
                    int frame = (int)Math.Min(hello.Frames.Count - 1, Math.Max(0, (t - 1.5f) / 13.0f * hello.Frames.Count));
                    c.DrawSprite(hello, frame, 176, 78, false);
                }
            });

            // =========================================================================
            // 6. DeskAccessories (Live Calculator + Animated Sliding 15-Puzzle!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "DeskAccessories", SubName = "calc_puzzle",
                YawDeg = 22.5f, StartX = 200, StartY = 165, EndX = 345, EndY = 145, Duration = 22f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    RefreshClockStringsIfNeeded();
                    // Calculator display: show "1984" or live HHMM!
                    FontAsset geneva = _assets.Fonts["Geneva12"];
                    string calcVal = (t < 9f) ? "1984" : _cachedCalcTime;
                    c.DrawText(geneva, calcVal, 245 - c.MeasureText(geneva, calcVal), 107, false);

                    // 15-Puzzle 4x4 grid at (306, 114), each tile 20x20!
                    SpriteAsset tiles = _assets.Sprites["PuzzleTiles"];
                    int r0 = 1, r1 = 2, r2 = 3, r3 = 4;
                    int slideX = (int)Math.Round(Lerp(307 + 3 * 20, 307 + 2 * 20, EaseOutCubic(Math.Max(0f, Math.Min(1f, (t - 8f) / 1.5f)))));
                    for (int idx = 0; idx < 14; idx++)
                    {
                        c.DrawSprite(tiles, idx + 1, 307 + (idx & 3) * 20, 113 + (idx >> 2) * 20, false);
                    }
                    c.DrawSprite(tiles, 0, 307 + 3 * 20, 113 + 3 * 20, false);
                    c.DrawSprite(tiles, 15, slideX, 113 + 3 * 20, false);
                    int _unused = r0 + r1 + r2 + r3;
                }
            });

            // =========================================================================
            // 7. System1ControlPanel (Original 1984 Control Panel + Live Chicago12 Clock!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "System1ControlPanel", SubName = "sys1_clock",
                YawDeg = -22.5f, StartX = 185, StartY = 175, EndX = 335, EndY = 195, Duration = 20f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    RefreshClockStringsIfNeeded();
                    FontAsset chicago = _assets.Fonts["Chicago12"];
                    c.FillRect(191, 148, 124, 18, false);
                    c.DrawText(chicago, _cachedSys1DateTime, 253, 157, true);
                    c.DrawSprite(_assets.Sprites["Slider"], 0, 179, 206, true);
                }
            });

            // =========================================================================
            // 8. FinderWindow & FinderTrash (Dragging Folder into Trash!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "FinderWindow", SubName = "macpaint_folder",
                YawDeg = 22.5f, StartX = 390, StartY = 148, EndX = 280, EndY = 148, Duration = 18f, Ramp = RampDir.Left,
                CustomOverlay = (dir, c, t) =>
                {
                    float mx = Lerp(440f, 405f, EaseOutCubic((t - 2f) / 6f));
                    float my = Lerp(210f, 152f, EaseOutCubic((t - 2f) / 6f));
                    c.DrawCursor(_assets.Cursors["Arrow"], 0, mx, my);
                }
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "FinderTrash", SubName = "drag_to_trash",
                YawDeg = -22.5f, StartX = 370, StartY = 190, EndX = 435, EndY = 275, Duration = 18f, Ramp = RampDir.Down,
                CustomOverlay = (dir, c, t) =>
                {
                    bool dropped = t >= 10.5f;
                    // Cover static bottom-right trash with animated TrashIcon
                    c.DrawSprite(_assets.Sprites["TrashIcon"], dropped ? 2 : (t > 9.0f ? 1 : 0), 468, 306, true);
                    if (!dropped)
                    {
                        float u = EaseOutCubic((t - 3.0f) / 7.0f);
                        int fx = (int)Math.Round(Lerp(360f, 468f, u));
                        int fy = (int)Math.Round(Lerp(195f, 302f, u));
                        c.DrawSprite(_assets.Sprites["FolderIcon"], t > 3.0f ? 2 : 1, fx, fy, true);
                        c.DrawCursor(_assets.Cursors["Arrow"], 0, fx + 4, fy + 4);
                    }
                    else
                    {
                        c.DrawCursor(_assets.Cursors["Arrow"], 0, 442, 286);
                    }
                }
            });

            // =========================================================================
            // 9. AlertSounds (Clicking Simple Beep / Clink-Klank / Boing / Monkey!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "AlertSounds", SubName = "sounds",
                YawDeg = 22.5f, StartX = 145, StartY = 135, EndX = 275, EndY = 135, Duration = 18f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    c.DrawSprite(_assets.Sprites["Slider"], 0, 145, 132, true);
                    int row = ((int)(t / 3.5f)) % 4;
                    c.InvertRect(166, 98 + row * 12, 92, 11);
                    c.DrawCursor(_assets.Cursors["Arrow"], 0, 208, 103 + row * 12);
                }
            });

            // =========================================================================
            // 10. MacWriteCrazyOnes & MacWriteEmpty (with Style Pull-down Menu!)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "MacWriteCrazyOnes", SubName = "crazy_ones",
                YawDeg = -22.5f, StartX = 140, StartY = 138, EndX = 360, EndY = 156, Duration = 23f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    if (((int)(dir._totalTime * 2.0) % 2) == 0)
                        c.FillRect(228, 174, 1, 10, true);
                }
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "MacWriteEmpty", SubName = "style_menu",
                YawDeg = 22.5f, StartX = 255, StartY = 65, EndX = 295, EndY = 165, Duration = 18f, Ramp = RampDir.Down,
                CustomOverlay = (dir, c, t) =>
                {
                    if (t > 2.2f)
                    {
                        c.DrawSprite(_assets.Sprites["MacWriteStyleMenu"], 0, 250, 1, false);
                        int sel = ((int)((t - 3f) / 2.2f)) % 5;
                        c.InvertRect(252, 37 + sel * 16, 114, 15);
                        c.DrawCursor(_assets.Cursors["Arrow"], 0, 296, 44 + sel * 16);
                    }
                }
            });

            // =========================================================================
            // 11. QuitDialog ("Save changes before quitting?" + Cancel button click)
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "QuitDialog", SubName = "save_dialog",
                YawDeg = -22.5f, StartX = 225, StartY = 175, EndX = 325, EndY = 195, Duration = 16f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    bool pressed = (t > 8.5f && t < 10.2f);
                    c.DrawSprite(_assets.Sprites["CancelButton"], pressed ? 1 : 0, 326, 211, true);
                    float u = EaseOutCubic((t - 3.5f) / 4.5f);
                    c.DrawCursor(_assets.Cursors["Arrow"], 0, Lerp(260, 326, u), Lerp(230, 211, u));
                }
            });

            // =========================================================================
            // 12. StartupDesktop & StartupWelcome ("Welcome to Macintosh.")
            // =========================================================================
            _playlist.Add(new SubSceneClip
            {
                SceneName = "StartupDesktop", SubName = "boot_happy_mac",
                YawDeg = 22.5f, StartX = 215, StartY = 165, EndX = 295, EndY = 165, Duration = 14f, Ramp = RampDir.Right,
                CustomOverlay = (dir, c, t) =>
                {
                    int iconIdx = t < 3.5f ? 1 : 2; // Blinking '?' disk -> Happy Mac!
                    c.DrawSprite(_assets.Sprites["StartupIcons"], iconIdx, 256, 166, true);
                }
            });

            _playlist.Add(new SubSceneClip
            {
                SceneName = "StartupWelcome", SubName = "welcome",
                YawDeg = -22.5f, StartX = 165, StartY = 152, EndX = 335, EndY = 152, Duration = 18f, Ramp = RampDir.Right,
                CustomOverlay = null
            });
        }

        public void SkipToNextScene()
        {
            AdvanceClip();
            _clipElapsed = 0f;
        }

        public void JumpToSceneByName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || sceneName == "All")
            {
                LockedSceneName = null;
                return;
            }
            LockedSceneName = sceneName;
            for (int i = 0; i < _playlist.Count; i++)
            {
                if (string.Equals(_playlist[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    _clipIndex = i;
                    _clipElapsed = 3.05f;
                    _sceneSerial++;
                    return;
                }
            }
        }

        private void AdvanceClip()
        {
            if (string.IsNullOrEmpty(LockedSceneName))
            {
                _clipIndex = (_clipIndex + 1) % _playlist.Count;
            }
            else
            {
                for (int step = 1; step <= _playlist.Count; step++)
                {
                    int cand = (_clipIndex + step) % _playlist.Count;
                    if (string.Equals(_playlist[cand].SceneName, LockedSceneName, StringComparison.OrdinalIgnoreCase))
                    {
                        _clipIndex = cand;
                        break;
                    }
                }
            }
            _sceneSerial++;
        }

        public FrameRenderState UpdateAndCompose(
            MacCanvas canvas,
            double dt,
            double userSpeedMultiplier,
            float userZoomScale,
            DesktopBehaviorMode behaviorMode,
            bool isScreenSaverOrIdleActive)
        {
            double targetFactor = 1.0;
            if (behaviorMode == DesktopBehaviorMode.StaticDynamic)
            {
                targetFactor = 0.0;
            }
            else if (behaviorMode == DesktopBehaviorMode.MacOSDecelerate && !isScreenSaverOrIdleActive)
            {
                targetFactor = 0.0;
            }

            // Smooth exponential damping (~2.4s slide-to-stop just like macOS Sequoia!)
            double dampRate = targetFactor < _motionSpeedFactor ? 1.6 : 3.0;
            _motionSpeedFactor += (targetFactor - _motionSpeedFactor) * Math.Min(1.0, dt * dampRate);
            if (_motionSpeedFactor < 0.0005 && targetFactor == 0.0)
                _motionSpeedFactor = 0.0;

            // Keep live clock/caret ticking even when camera slides to a stop!
            _totalTime += dt;

            SubSceneClip clip = _playlist[_clipIndex];

            // Never freeze mid-transition when sliding to a stop: if near start (<2.8s) or near end (>Duration-3.2s), keep gently finishing transition!
            bool inTransitionZone = (_clipElapsed < 2.9) || (_clipElapsed > clip.Duration - 3.1);
            double effectiveMotion = inTransitionZone ? Math.Max(_motionSpeedFactor, 0.65) : _motionSpeedFactor;

            _clipElapsed += dt * userSpeedMultiplier * effectiveMotion;
            if (_clipElapsed >= clip.Duration)
            {
                _clipElapsed = 0.0;
                AdvanceClip();
                clip = _playlist[_clipIndex];
            }

            // Compose 512x342 1-bit Macintosh screen for current frame & compute dirty hash
            SceneAsset baseScene = _assets.SceneByName[clip.SceneName];
            canvas.CopyScene(baseScene);
            if (clip.CustomOverlay != null)
                clip.CustomOverlay(this, canvas, (float)_clipElapsed);
            canvas.RecomputeHash();

            // Compute double-precision scroll position -> sub-pixel smooth even at 170Hz/240Hz!
            double uScroll = Math.Max(0.0, Math.Min(1.0, _clipElapsed / clip.Duration));
            double sx = clip.StartX + (clip.EndX - clip.StartX) * uScroll;
            double sy = clip.StartY + (clip.EndY - clip.StartY) * uScroll;

            // Scale-in over first 3.0s, Scale-out over final 3.0s (matching Apple's .program "scale in/out over 3 seconds"!)
            const double fadeSecs = 3.0;
            float scaleProg = 1.0f;
            bool transIn = true;
            if (behaviorMode == DesktopBehaviorMode.StaticDynamic)
            {
                scaleProg = 1.0f;
            }
            else if (_clipElapsed < fadeSecs)
            {
                scaleProg = (float)(_clipElapsed / fadeSecs);
                transIn = true;
            }
            else if (_clipElapsed > clip.Duration - fadeSecs)
            {
                scaleProg = (float)Math.Max(0.0, (clip.Duration - _clipElapsed) / fadeSecs);
                transIn = false;
            }

            return new FrameRenderState
            {
                ScrollX = (float)sx,
                ScrollY = (float)sy,
                YawDeg = clip.YawDeg,
                PitchDeg = clip.PitchDeg,
                ZoomScale = userZoomScale,
                Ramp = clip.Ramp,
                ScaleProgress = scaleProg,
                TransitionIn = transIn,
                SceneSerial = _sceneSerial
            };
        }
    }
}
