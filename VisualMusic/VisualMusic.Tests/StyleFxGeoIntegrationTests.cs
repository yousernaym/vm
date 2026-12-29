using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Midi;
using VisualMusic.MonoGameInterop;
using Xunit;

namespace VisualMusic.Tests
{
    /// <summary>
    /// Successful FX load + geo bake with real MonoGame Content and a GraphicsDevice.
    /// Unit tests only prove the retry path via ContentLoadException on a missing root.
    /// </summary>
    public class StyleFxGeoIntegrationTests
    {
        const string WindowClassName = "VMStyleFxGeoTestHost";

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName,
            uint style, int x, int y, int width, int height,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WndClassEx
        {
            public uint cbSize;
            public uint style;
            public WndProc lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        // Keep the delegate alive for the process (RegisterClassEx requirement).
        static WndProc s_wndProc;
        static bool s_classRegistered;

        static string EnsureContentRoot()
        {
            string beside = Path.Combine(AppContext.BaseDirectory, "Content");
            if (File.Exists(Path.Combine(beside, "Bar.xnb")) &&
                File.Exists(Path.Combine(beside, "Line.xnb")))
                return beside;

            throw new FileNotFoundException(
                "MonoGame Content (Bar.xnb / Line.xnb) not found beside the test assembly under Content\\. " +
                "Build VisualMusic (mgcb) so Content\\bin\\Windows exists; VisualMusic.Tests copies *.xnb into output.");
        }

        static IntPtr CreateHostWindow()
        {
            if (!s_classRegistered)
            {
                s_wndProc = DefWindowProc;
                var wc = new WndClassEx
                {
                    cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
                    lpfnWndProc = s_wndProc,
                    hInstance = GetModuleHandle(null),
                    lpszClassName = WindowClassName,
                };
                ushort atom = RegisterClassEx(ref wc);
                if (atom == 0)
                {
                    const int ERROR_CLASS_ALREADY_EXISTS = 1410;
                    int err = Marshal.GetLastWin32Error();
                    if (err != ERROR_CLASS_ALREADY_EXISTS)
                        throw new InvalidOperationException($"RegisterClassEx failed: {err}");
                }
                s_classRegistered = true;
            }

            const uint WS_POPUP = 0x80000000;
            IntPtr hwnd = CreateWindowEx(0, WindowClassName, "",
                WS_POPUP, 0, 0, 64, 64,
                IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
                throw new InvalidOperationException($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
            return hwnd;
        }

        static Project BuildProjectWithNoteOnTrack1()
        {
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 6000 },
                    new Track
                    {
                        Length = 6000,
                        Notes = new List<Note>
                        {
                            new Note { start = 1920, stop = 3360, channel = 0, pitch = 70, velocity = 100 },
                            new Note { start = 3360, stop = 3600, channel = 0, pitch = 70, velocity = 100 },
                            new Note { start = 3600, stop = 3840, channel = 0, pitch = 69, velocity = 100 },
                            new Note { start = 3600, stop = 3840, channel = 0, pitch = 69, velocity = 100 },
                            new Note { start = 4320, stop = 5279, channel = 0, pitch = 67, velocity = 100 },
                            new Note { start = 5280, stop = 5520, channel = 0, pitch = 65, velocity = 100 },
                        },
                    },
                },
                SongLengthT = 6000,
            };
            var project = new Project();
            project.Notes = song;
            // Synthetic Song does not run the MIDI parser that populates Song.MinPitch/MaxPitch.
            project.Props.MinPitch = 65;
            project.Props.MaxPitch = 70;
            return project;
        }

        static Project BuildSharpPeakProject()
        {
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 10000 },
                    new Track
                    {
                        Length = 10000,
                        Notes = new List<Note>
                        {
                            new Note { start = 5520, stop = 5760, channel = 0, pitch = 72, velocity = 100 },
                            new Note { start = 6000, stop = 6720, channel = 0, pitch = 72, velocity = 100 },
                            new Note { start = 6480, stop = 6960, channel = 0, pitch = 82, velocity = 100 },
                            new Note { start = 7200, stop = 9120, channel = 0, pitch = 69, velocity = 100 },
                            new Note { start = 8160, stop = 8640, channel = 0, pitch = 67, velocity = 100 },
                        },
                    },
                },
                SongLengthT = 10000,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = 67;
            project.Props.MaxPitch = 82;
            return project;
        }

        static Project BuildGentleSeamsProject()
        {
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 7000 },
                    new Track
                    {
                        Length = 7000,
                        Notes = new List<Note>
                        {
                            new Note { start = 480, stop = 1439, channel = 0, pitch = 65, velocity = 50 },
                            new Note { start = 1440, stop = 1680, channel = 0, pitch = 65, velocity = 50 },
                            new Note { start = 1680, stop = 3359, channel = 0, pitch = 67, velocity = 37 },
                            new Note { start = 2400, stop = 3480, channel = 0, pitch = 67, velocity = 50 },
                            new Note { start = 3360, stop = 3600, channel = 0, pitch = 67, velocity = 50 },
                            new Note { start = 3600, stop = 4320, channel = 0, pitch = 69, velocity = 46 },
                            new Note { start = 4320, stop = 5040, channel = 0, pitch = 67, velocity = 50 },
                            new Note { start = 5280, stop = 5520, channel = 0, pitch = 67, velocity = 50 },
                            new Note { start = 5520, stop = 6240, channel = 0, pitch = 69, velocity = 43 },
                        },
                    },
                },
                SongLengthT = 7000,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = 56;
            project.Props.MaxPitch = 78;
            return project;
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SetContent_then_SetGraphicsDevice_then_SetProject_bakes_geo()
        {
            // Content installed before Project (Initialize vs Open race). SInitAllStyles must run with
            // a GraphicsDevice before geo bake (same as SongRenderer.Initialize).
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);
                Assert.Null(project.TrackViews[1].Geo);
                Assert.False(NoteStyle.HasContent);
                Assert.False(NoteStyle.CanCreateGeo);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetContent(cm);
                Assert.True(NoteStyle.HasContent);
                Assert.False(NoteStyle.CanCreateGeo);
                Assert.Null(project.TrackViews[1].Geo);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                Assert.False(NoteStyle.HasStylesInited);
                Assert.False(NoteStyle.CanCreateGeo);
                NoteStyle.SInitAllStyles();
                Assert.True(NoteStyle.CanCreateGeo);
                Assert.Null(project.TrackViews[1].Geo); // Project not set yet — no deferred bake

                NoteStyle.SetProject(project);
                Assert.NotNull(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SetGraphicsDevice_first_then_SetContent_with_project_bakes_geo()
        {
            // Reverse order: GD + SInit first; SetContent with a current Project finishes the bake.
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);
                Assert.Null(project.TrackViews[1].Geo);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetProject(project);
                Assert.Null(project.TrackViews[1].Geo); // still no Content

                NoteStyle.SetContent(cm);
                Assert.True(NoteStyle.CanCreateGeo);
                Assert.NotNull(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Zero_line_width_bakes_geometry_reused_by_width_keyframes()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                track.TrackProps.StyleProps.GetLineStyle().LineWidth = 0;
                project.InitPropertyAccessors();

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.True(NoteStyle_Line.HardwareTessellationAvailable);
                NoteStyle_Line.SetHardwareTessellation(true);
                Assert.True(NoteStyle_Line.ToggleHardwareTessellation());
                Assert.False(NoteStyle_Line.UseHardwareTessellation);
                Assert.True(NoteStyle_Line.ToggleHardwareTessellation());
                Assert.True(NoteStyle_Line.UseHardwareTessellation);
                Assert.NotEmpty(bakedGeo.patchVb);
                Assert.All(bakedGeo.patchVb,
                    vb => Assert.Equal(0, vb.VertexCount % 4));
                Assert.NotEmpty(bakedGeo.lineVb);

                // t.vmp contains two identical notes at tick 3600. The zero-duration interval
                // between those curve keys must not break the edge carried between valid patches.
                Assert.Equal(4, bakedGeo.seamlessPatchJoinCount);
                Assert.Equal(1, bakedGeo.hardwareStartCapCount);
                Assert.Equal(1, bakedGeo.hardwareEndCapCount);

                project.PropertyKeyframes.Add("track/1/LineWidth", 0,
                    Keyframes.KfInterpolation.Linear, new Keyframes.ScalarKfValue(0));
                project.PropertyKeyframes.Add("track/1/LineWidth", 6000,
                    Keyframes.KfInterpolation.Linear, new Keyframes.ScalarKfValue(20));
                project.NormSongPos = 0.5;
                project.InterpolatePropertyKeyframes();

                Assert.Equal(10f, track.TrackProps.StyleProps.GetLineStyle().LineWidth!.Value, 3);
                Assert.Same(bakedGeo, track.Geo);

                // Exercise both resident representations without replacing the geometry.
                track.TrackProps.StyleProps.GetLineStyle().LineWidth = 50;
                track.TrackProps.SpatialProps.ViewWidthQn = 1;
                Assert.Same(bakedGeo, track.Geo);
                track.TrackProps.SpatialProps.ViewWidthQn = 16;
                Assert.Same(bakedGeo, track.Geo);
                // At the UI maximum, the centers collapse into an almost vertical line.
                // Hardware tessellation must still account for the rotating, wide outer edges.
                track.TrackProps.SpatialProps.ViewWidthQn = 1024;
                Assert.Same(bakedGeo, track.Geo);
                project.NormSongPos = 0.96; // puts tick 1920 at the left edge; playback is after the last note

                const int captureWidth = 768;
                const int captureHeight = 456;
                var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);

                Microsoft.Xna.Framework.Color[] RenderLine(bool hardware)
                {
                    NoteStyle_Line.SetHardwareTessellation(hardware);
                    Assert.Equal(hardware, NoteStyle_Line.UseHardwareTessellation);
                    using var target = new RenderTarget2D(gds.GraphicsDevice,
                        captureWidth, captureHeight, false,
                        SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                    gds.GraphicsDevice.SetRenderTarget(target);
                    gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                    gds.GraphicsDevice.Clear(clearColor);
                    try
                    {
                        track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                    }
                    finally
                    {
                        gds.GraphicsDevice.SetRenderTarget(null);
                    }

                    var pixels = new Microsoft.Xna.Framework.Color[captureWidth * captureHeight];
                    target.GetData(pixels);
                    Assert.Contains(pixels, pixel => pixel != clearColor);
                    return pixels;
                }

                List<(int MinX, int MaxX)> GetTopProfile(
                    Microsoft.Xna.Framework.Color[] pixels, int rowCount)
                {
                    var profile = new List<(int MinX, int MaxX)>();
                    for (int y = 0; y < captureHeight && profile.Count < rowCount; y++)
                    {
                        int minX = captureWidth;
                        int maxX = -1;
                        for (int x = 0; x < captureWidth; x++)
                        {
                            if (pixels[y * captureWidth + x] == clearColor)
                                continue;
                            minX = Math.Min(minX, x);
                            maxX = Math.Max(maxX, x);
                        }
                        if (maxX >= 0)
                            profile.Add((minX, maxX));
                    }
                    return profile;
                }

                var hardwarePixels = RenderLine(hardware: true); // VS/HS/DS/PS patch path
                Assert.Same(bakedGeo, track.Geo);
                var legacyPixels = RenderLine(hardware: false);  // legacy triangle-strip path
                Assert.Same(bakedGeo, track.Geo);

                // The top of the max-width vertical line is the compressed first bend. Compare
                // its silhouette to the dense legacy mesh; centerline-only tessellation rendered
                // this as a visibly sharp corner.
                var hardwareProfile = GetTopProfile(hardwarePixels, rowCount: captureHeight);
                var legacyProfile = GetTopProfile(legacyPixels, rowCount: captureHeight);
                Assert.True(hardwareProfile.Count >= 24);
                Assert.True(legacyProfile.Count >= 24);
                for (int row = 0; row < 24; row++)
                {
                    Assert.InRange(Math.Abs(hardwareProfile[row].MinX - legacyProfile[row].MinX), 0, 2);
                    Assert.InRange(Math.Abs(hardwareProfile[row].MaxX - legacyProfile[row].MaxX), 0, 2);
                }

                // The legacy end is flat. The hardware-only semicircle extends by roughly one
                // radius and converges to a narrow final row instead of another full-width edge.
                Assert.True(hardwareProfile.Count >= legacyProfile.Count + 8);
                int widestHardwareRow = 0;
                foreach (var row in hardwareProfile)
                    widestHardwareRow = Math.Max(widestHardwareRow, row.MaxX - row.MinX + 1);
                int lastHardwareRowWidth = hardwareProfile[^1].MaxX - hardwareProfile[^1].MinX + 1;
                Assert.True(lastHardwareRowWidth < widestHardwareRow / 2);
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
            Assert.False(NoteStyle.HasProject);
            Assert.False(NoteStyle_Line.HardwareTessellationAvailable);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_line_rounds_local_extremum()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildSharpPeakProject();
                project.Props.MaxPitch = 85;
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;
                track.TrackProps.SpatialProps.ViewWidthQn = 12.771335f;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.72;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareRoundJoinCount);

                const int width = 768;
                const int height = 456;
                Microsoft.Xna.Framework.Color[] Render(bool hardware)
                {
                    NoteStyle_Line.SetHardwareTessellation(hardware);
                    using var target = new RenderTarget2D(gds.GraphicsDevice, width, height,
                        false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                    using var depthStencil = new DepthStencilState
                    {
                        StencilEnable = true,
                        StencilFunction = CompareFunction.Greater,
                        StencilPass = StencilOperation.Replace,
                        ReferenceStencil = 1,
                    };
                    var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                    gds.GraphicsDevice.SetRenderTarget(target);
                    gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                    var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
                    gds.GraphicsDevice.DepthStencilState = depthStencil;
                    gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                        | ClearOptions.Stencil, clearColor, 1, 0);
                    try
                    {
                        track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                    }
                    finally
                    {
                        gds.GraphicsDevice.SetRenderTarget(null);
                        gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                    }

                    var pixels = new Microsoft.Xna.Framework.Color[width * height];
                    target.GetData(pixels);
                    Assert.Contains(pixels, pixel => pixel != clearColor);
                    return pixels;
                }

                (int Row, int Width) FirstInteriorGap(
                    Microsoft.Xna.Framework.Color[] pixels)
                {
                    for (int y = 0; y < height; y++)
                    {
                        int firstSolid = -1;
                        int lastSolid = -1;
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[y * width + x].R < 100)
                                continue;
                            if (firstSolid < 0)
                                firstSolid = x;
                            lastSolid = x;
                        }

                        int longestGap = 0;
                        int currentGap = 0;
                        for (int x = firstSolid + 1; x < lastSolid; x++)
                        {
                            if (pixels[y * width + x].R < 100)
                            {
                                currentGap++;
                                longestGap = Math.Max(longestGap, currentGap);
                            }
                            else
                                currentGap = 0;
                        }
                        if (longestGap > 0)
                            return (y, longestGap);
                    }
                    return (-1, 0);
                }

                var hardwarePixels = Render(hardware: true);
                var legacyPixels = Render(hardware: false);
                var hardwareGap = FirstInteriorGap(hardwarePixels);
                var legacyGap = FirstInteriorGap(legacyPixels);

                Assert.True(legacyGap.Row >= 0);
                // A stretched inner disk used to push this 20+ pixels past legacy (the
                // hanging blob). Matching the offset curve's inner corner is enough to
                // hide the clamped needle without a semicircle under the arch.
                Assert.InRange(hardwareGap.Row - legacyGap.Row, -2, 8);
                Assert.InRange(hardwareGap.Width, 1, 8);

                int FirstSolidRow(Microsoft.Xna.Framework.Color[] pixels)
                {
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[y * width + x].R >= 100)
                                return y;
                        }
                    }
                    return -1;
                }

                (int Top, int FullWidthRow, int StraightWidth, int PinchPx, int TipWidth) OuterCap(
                    Microsoft.Xna.Framework.Color[] pixels)
                {
                    var topRows = new List<(int Row, int Width)>();
                    for (int y = 0; y < height; y++)
                    {
                        int minX = width;
                        int maxX = -1;
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[y * width + x].R < 100)
                                continue;
                            minX = Math.Min(minX, x);
                            maxX = Math.Max(maxX, x);
                        }
                        if (maxX >= 0)
                            topRows.Add((y, maxX - minX + 1));
                    }

                    Assert.NotEmpty(topRows);
                    int topRow = topRows[0].Row;
                    // Cap geometry lives in the first ~one-diameter. Further down, a
                    // still-opening V can keep widening and is not the stem under the cap.
                    int capProbeEnd = Math.Min(topRow + 30, height - 1);
                    int straightWidth = 0;
                    foreach (var row in topRows)
                    {
                        if (row.Row > capProbeEnd)
                            break;
                        straightWidth = Math.Max(straightWidth, row.Width);
                    }
                    int fullWidthRow = topRow;
                    foreach (var row in topRows)
                    {
                        if (row.Row > capProbeEnd)
                            break;
                        if (row.Width >= straightWidth)
                        {
                            fullWidthRow = row.Row;
                            break;
                        }
                    }
                    // A mushroom is a grow-then-pinch: the silhouette widens, then
                    // narrows again before the stem. A round cap only ever widens.
                    int runningMax = 0;
                    int pinchPx = 0;
                    foreach (var row in topRows)
                    {
                        if (row.Row > capProbeEnd)
                            break;
                        runningMax = Math.Max(runningMax, row.Width);
                        pinchPx = Math.Max(pinchPx, runningMax - row.Width);
                    }
                    return (topRow, fullWidthRow, straightWidth, pinchPx, topRows[0].Width);
                }

                void AssertStackedCap(float viewWidth, int maxMushroomPx)
                {
                    track.TrackProps.SpatialProps.ViewWidthQn = viewWidth;
                    var cap = OuterCap(Render(hardware: true));
                    Assert.True(cap.StraightWidth >= 30, $"stem too thin at width {viewWidth}");
                    int outwardCapRadius = cap.FullWidthRow - cap.Top;
                    Assert.InRange(outwardCapRadius,
                        cap.StraightWidth / 2 - 5, cap.StraightWidth / 2 + 1);
                    Assert.True(cap.TipWidth * 3 <= cap.StraightWidth,
                        $"Flat top at viewport width {viewWidth}: tip {cap.TipWidth}px, "
                        + $"stem {cap.StraightWidth}px.");
                    Assert.True(cap.PinchPx <= maxMushroomPx,
                        $"Mushroom cap at viewport width {viewWidth}: silhouette pinched "
                        + $"{cap.PinchPx}px after widening.");
                }

                // Squeezed vertical stroke: round cap sized to the stem, no mushroom overhang,
                // and the cap must still be present at the UI maximum (1024 QN).
                AssertStackedCap(64f, 2);
                AssertStackedCap(128f, 2);
                AssertStackedCap(256f, 2);
                AssertStackedCap(512f, 2);
                AssertStackedCap(1024f, 2);

                // Width 6 used to hang a stretched inner disk under the arch. Width 14 used to
                // inflate the outer cap of a still-open bend. Compare both silhouettes to legacy.
                foreach (var (viewWidth, maxExtraInner, maxExtraOuter) in new[]
                {
                    (6f, 8, 3),
                    (8f, 8, 3),
                    (10f, 8, 3),
                    (12f, 8, 3),
                    (14f, 8, 3),
                })
                {
                    track.TrackProps.SpatialProps.ViewWidthQn = viewWidth;
                    var viewportHardware = Render(hardware: true);
                    var viewportLegacy = Render(hardware: false);
                    var viewportHardwareGap = FirstInteriorGap(viewportHardware);
                    var viewportLegacyGap = FirstInteriorGap(viewportLegacy);
                    Assert.True(viewportHardwareGap.Row >= 0);
                    Assert.True(viewportLegacyGap.Row >= 0);
                    Assert.InRange(viewportHardwareGap.Row - viewportLegacyGap.Row,
                        0, maxExtraInner);

                    int hardwareTop = FirstSolidRow(viewportHardware);
                    int legacyTop = FirstSolidRow(viewportLegacy);
                    Assert.True(hardwareTop >= 0 && legacyTop >= 0);
                    Assert.InRange(legacyTop - hardwareTop, -2, maxExtraOuter);
                }
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_line_does_not_add_blobs_at_gentle_note_seams()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildGentleSeamsProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 7.6f;
                lineStyle.HlSize = 0;
                track.TrackProps.SpatialProps.ViewWidthQn = 16;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareRoundJoinCount);

                const int width = 896;
                const int height = 504;
                Microsoft.Xna.Framework.Color[] Render(bool hardware)
                {
                    NoteStyle_Line.SetHardwareTessellation(hardware);
                    using var target = new RenderTarget2D(gds.GraphicsDevice, width, height,
                        false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                    using var depthStencil = new DepthStencilState
                    {
                        StencilEnable = true,
                        StencilFunction = CompareFunction.Greater,
                        StencilPass = StencilOperation.Replace,
                        ReferenceStencil = 1,
                    };
                    var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                    gds.GraphicsDevice.SetRenderTarget(target);
                    gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                    var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
                    gds.GraphicsDevice.DepthStencilState = depthStencil;
                    gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                        | ClearOptions.Stencil, clearColor, 1, 0);
                    try
                    {
                        track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                    }
                    finally
                    {
                        gds.GraphicsDevice.SetRenderTarget(null);
                        gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                    }

                    var pixels = new Microsoft.Xna.Framework.Color[width * height];
                    target.GetData(pixels);
                    Assert.Contains(pixels, pixel => pixel != clearColor);
                    return pixels;
                }

                var hardwarePixels = Render(hardware: true);
                var legacyPixels = Render(hardware: false);

                int StrongBottom(Microsoft.Xna.Framework.Color[] pixels, int x)
                {
                    int bottom = -1;
                    for (int y = 190; y < 230; y++)
                    {
                        if (pixels[y * width + x].R >= 100)
                            bottom = y;
                    }
                    return bottom;
                }

                // The strict peak is centered near x=460. The old unconditional 2.5x join
                // produced a five-pixel downward blob here; a gentle turn should track the
                // legacy silhouette to rasterization tolerance.
                for (int x = 450; x <= 470; x++)
                {
                    int legacyBottom = StrongBottom(legacyPixels, x);
                    int hardwareBottom = StrongBottom(hardwarePixels, x);
                    Assert.True(legacyBottom >= 0 && hardwareBottom >= 0);
                    Assert.True(hardwareBottom <= legacyBottom + 1,
                        $"Hardware line protruded at x={x}: legacy bottom {legacyBottom}, "
                        + $"hardware bottom {hardwareBottom}.");
                }
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_line_stays_seamless_across_duplicate_note_starts()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;
                track.TrackProps.SpatialProps.ViewWidthQn = 16;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.55;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(4, bakedGeo.seamlessPatchJoinCount);

                const int width = 768;
                const int height = 456;
                Microsoft.Xna.Framework.Color[] Render(bool hardware)
                {
                    NoteStyle_Line.SetHardwareTessellation(hardware);
                    using var target = new RenderTarget2D(gds.GraphicsDevice, width, height,
                        false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                    using var depthStencil = new DepthStencilState
                    {
                        StencilEnable = true,
                        StencilFunction = CompareFunction.Greater,
                        StencilPass = StencilOperation.Replace,
                        ReferenceStencil = 1,
                    };
                    var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                    gds.GraphicsDevice.SetRenderTarget(target);
                    gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                    var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
                    gds.GraphicsDevice.DepthStencilState = depthStencil;
                    gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                        | ClearOptions.Stencil, clearColor, 1, 0);
                    try
                    {
                        track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                    }
                    finally
                    {
                        gds.GraphicsDevice.SetRenderTarget(null);
                        gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                    }

                    var pixels = new Microsoft.Xna.Framework.Color[width * height];
                    target.GetData(pixels);
                    Assert.Contains(pixels, pixel => pixel != clearColor);
                    return pixels;
                }

                List<(int MinX, int MaxX)> Profile(Microsoft.Xna.Framework.Color[] pixels)
                {
                    var rows = new List<(int MinX, int MaxX)>();
                    for (int y = 0; y < height; y++)
                    {
                        int minX = width;
                        int maxX = -1;
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[y * width + x].R < 100)
                                continue;
                            minX = Math.Min(minX, x);
                            maxX = Math.Max(maxX, x);
                        }
                        rows.Add(maxX >= 0 ? (minX, maxX) : (-1, -1));
                    }
                    return rows;
                }

                var hardwareProfile = Profile(Render(hardware: true));
                var legacyProfile = Profile(Render(hardware: false));

                int maxLeftSpike = 0;
                int maxRightSpike = 0;
                int comparedRows = 0;
                for (int y = 1; y < height; y++)
                {
                    if (hardwareProfile[y].MaxX < 0 || hardwareProfile[y - 1].MaxX < 0
                        || legacyProfile[y].MaxX < 0 || legacyProfile[y - 1].MaxX < 0)
                        continue;
                    int hardwareWidth = hardwareProfile[y].MaxX - hardwareProfile[y].MinX + 1;
                    int legacyWidth = legacyProfile[y].MaxX - legacyProfile[y].MinX + 1;
                    // The start/end capsules and the first on-screen row of a new
                    // component are not the duplicate-note join.
                    if (hardwareWidth < 30 || hardwareWidth > 80
                        || legacyWidth < 30 || legacyWidth > 80
                        || Math.Abs(hardwareWidth - legacyWidth) > 6)
                        continue;
                    int hardwareLeftJump = hardwareProfile[y].MinX - hardwareProfile[y - 1].MinX;
                    int legacyLeftJump = legacyProfile[y].MinX - legacyProfile[y - 1].MinX;
                    int hardwareRightJump = hardwareProfile[y].MaxX - hardwareProfile[y - 1].MaxX;
                    int legacyRightJump = legacyProfile[y].MaxX - legacyProfile[y - 1].MaxX;
                    if (Math.Abs(legacyLeftJump) > 8 || Math.Abs(legacyRightJump) > 8)
                        continue;
                    comparedRows++;
                    maxLeftSpike = Math.Max(maxLeftSpike,
                        Math.Abs(hardwareLeftJump - legacyLeftJump));
                    maxRightSpike = Math.Max(maxRightSpike,
                        Math.Abs(hardwareRightJump - legacyRightJump));
                }

                Assert.True(comparedRows >= 20, $"Too few diagonal rows compared: {comparedRows}");
                Assert.True(maxLeftSpike <= 3,
                    $"Hardware left edge jumped {maxLeftSpike}px more than legacy "
                    + "across a duplicate-note join.");
                Assert.True(maxRightSpike <= 3,
                    $"Hardware right edge jumped {maxRightSpike}px more than legacy "
                    + "across a duplicate-note join.");
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Initialize_order_SetContent_before_SInit_soft_skips_geo_then_SInit_bakes()
        {
            // SongRenderer.Initialize now calls SInit before SetContent, but Open/Import can
            // SetProject first and force a first-time host build — SetContent must not bake geo
            // with null vertex decls; SInitAllStyles finishes the deferred bake.
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);
                Assert.Null(project.TrackViews[1].Geo);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetProject(project);
                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                // Deliberately SetContent before SInit (pre-fix Initialize order).
                NoteStyle.SetContent(cm);
                Assert.True(NoteStyle.HasContent);
                Assert.False(NoteStyle.HasStylesInited);
                Assert.False(NoteStyle.CanCreateGeo);
                Assert.Null(project.TrackViews[1].Geo);

                NoteStyle.SInitAllStyles();
                Assert.True(NoteStyle.CanCreateGeo);
                Assert.NotNull(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
            Assert.False(NoteStyle.HasStylesInited);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Undo_LoadStyleFxAndCreateGeos_resetVertScale_rebakes_at_restored_ViewWidthQn()
        {
            // ApplyUndoItem: CopyPropsFrom keeps live Geo (stale RefWidthQn) while restoring SpatialProps.
            // CreateGeos(false) would re-bake at Geo.RefWidthQn; undo must pass resetVertScale: true.
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                Assert.NotNull(project.TrackViews[1].Geo);
                Assert.Equal(ProjProps.DefaultViewWidthQn, project.TrackViews[1].Geo.RefWidthQn);

                var undo = new UndoItems();
                undo.Add("before width", project);

                const float widenedQn = 32f;
                project.TrackViews[1].TrackProps.SpatialProps.ViewWidthQn = widenedQn;
                project.CreateGeos(); // UI commit path: resetVertScale true
                Assert.Equal(widenedQn, project.TrackViews[1].Geo.RefWidthQn);

                undo.Add("after width", project);
                undo--;
                project.CopyPropsFrom(undo.Current.Project);
                Assert.Equal(ProjProps.DefaultViewWidthQn,
                    project.EffectiveViewWidthQn(project.TrackViews[1].TrackProps));
                // Live Geo still reflects the widened bake until LoadStyleFxAndCreateGeos.
                Assert.Equal(widenedQn, project.TrackViews[1].Geo.RefWidthQn);

                project.LoadStyleFxAndCreateGeos(resetVertScale: false);
                Assert.Equal(widenedQn, project.TrackViews[1].Geo.RefWidthQn); // stale path

                project.LoadStyleFxAndCreateGeos(resetVertScale: true);
                Assert.Equal(ProjProps.DefaultViewWidthQn, project.TrackViews[1].Geo.RefWidthQn);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
            Assert.False(NoteStyle.HasProject);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void CloneFrom_material_loads_gpu_texture()
        {
            // Loading a .tp file clones MaterialProps (Path only). Notes sample TexProps.Texture
            // at draw time; the material-tab preview reads Path via WPF — so Path-only left notes
            // untextured. CloneFrom must reload the GPU texture.
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            SpriteBatch sb = null;
            using var bmp = TestFiles.TempPath.File("vm_tex_", ".bmp");
            TestFiles.Write1x1Bmp(bmp.Path);
            try
            {
                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                sb = new SpriteBatch(gds.GraphicsDevice);
                var host = new GpuSongDrawHost(gds.GraphicsDevice, sb);
                Project.SetDrawHost(host);

                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                var dest = project.TrackViews[1].TrackProps;
                var source = dest.Clone(host);
                source.MaterialProps.TexProps.Path = bmp.Path;
                dest.CloneFrom(source, (int)TrackPropsType.TPT_Material, host);

                Assert.Equal(bmp.Path, dest.MaterialProps.TexProps.Path);
                Assert.NotNull(dest.MaterialProps.TexProps.Texture);
                Assert.True(dest.MaterialProps.HasLocalTextureForRender(false));
            }
            finally
            {
                sb?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void CopyPropsFrom_redo_reloads_gpu_texture()
        {
            // Undo snapshots serialize Path only. Redo of "Load texture" restored Path (preview)
            // but not Texture (notes). CopyPropsFrom must reload from Path.
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            SpriteBatch sb = null;
            using var bmp = TestFiles.TempPath.File("vm_tex_", ".bmp");
            TestFiles.Write1x1Bmp(bmp.Path);
            try
            {
                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                sb = new SpriteBatch(gds.GraphicsDevice);
                var host = new GpuSongDrawHost(gds.GraphicsDevice, sb);
                Project.SetDrawHost(host);

                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                var texProps = project.TrackViews[1].TrackProps.MaterialProps.TexProps;
                var undo = new UndoItems();
                undo.Add("before texture", project);

                Assert.True(texProps.LoadTexture(bmp.Path, host));
                Assert.NotNull(texProps.Texture);
                undo.Add("load texture", project);

                undo--;
                project.CopyPropsFrom(undo.Current.Project);
                texProps = project.TrackViews[1].TrackProps.MaterialProps.TexProps;
                Assert.True(string.IsNullOrEmpty(texProps.Path));
                Assert.Null(texProps.Texture);

                undo++;
                project.CopyPropsFrom(undo.Current.Project);
                texProps = project.TrackViews[1].TrackProps.MaterialProps.TexProps;
                Assert.Equal(bmp.Path, texProps.Path);
                Assert.NotNull(texProps.Texture);
            }
            finally
            {
                sb?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SetContent_failure_rebakes_fx_and_geo_with_previous_content()
        {
            // After a successful bake, a failed SetContent must restore the previous Content and
            // re-bake so HasContent is not left true with empty FX / null Geo.
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager goodCm = null;
            ContentManager badCm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                goodCm = new ContentManager(svc, contentRoot);
                badCm = new ContentManager(new ServiceContainer(), "Content-missing-for-rebake-test");

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(goodCm);
                NoteStyle.SetProject(project);
                Assert.True(project.TrackViews[1].TrackProps.StyleProps.GetBarStyle().HasFx);
                Assert.NotNull(project.TrackViews[1].Geo);

                Assert.Throws<ContentLoadException>(() => NoteStyle.SetContent(badCm));
                Assert.True(NoteStyle.HasContent);
                Assert.True(project.TrackViews[1].TrackProps.StyleProps.GetBarStyle().HasFx);
                Assert.NotNull(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                goodCm?.Dispose();
                badCm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SInitAllStyles_failure_clears_partial_fx_and_keeps_styles_inited()
        {
            // Content-before-SInit: bake runs inside SInitAllStyles. On LoadFx failure, decls stay
            // (HasStylesInited) but partial FX/geo must be cleared.
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager badCm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                badCm = new ContentManager(new ServiceContainer(), "Content-missing-for-sinit-test");

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SetContent(badCm);
                var holder = new Project
                {
                    Notes = project.Notes,
                    TrackViews = new List<TrackView>(),
                };
                NoteStyle.SetProject(holder);
                holder.TrackViews = project.TrackViews;

                Assert.Throws<ContentLoadException>(() => NoteStyle.SInitAllStyles());
                Assert.True(NoteStyle.HasStylesInited);
                Assert.True(NoteStyle.HasContent);
                Assert.False(project.TrackViews[1].TrackProps.StyleProps.GetBarStyle().HasFx);
                Assert.Null(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                badCm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
            Assert.False(NoteStyle.HasStylesInited);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SetGraphicsDevice_failure_restores_previous_device()
        {
            // SetGraphicsDevice triggers deferred FX bake; on failure it must roll back the device
            // override (and HasStylesInited) so HasGraphicsDevice is not left true with empty FX.
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager badCm = null;
            try
            {
                var project = BuildProjectWithNoteOnTrack1();
                project.CreateTrackViews(2, eraseCurrent: true);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                badCm = new ContentManager(new ServiceContainer(), "Content-missing-for-gd-rollback");

                // First Content install with a Project that has styles — bake fails, cm stays installed.
                NoteStyle.SetProject(project);
                Assert.Throws<ContentLoadException>(() => NoteStyle.SetContent(badCm));
                Assert.True(NoteStyle.HasContent);
                Assert.False(NoteStyle.HasGraphicsDevice);

                // Installing GD retries bake and fails — must restore previous GD (null).
                Assert.Throws<ContentLoadException>(() =>
                    NoteStyle.SetGraphicsDevice(gds.GraphicsDevice));
                Assert.False(NoteStyle.HasGraphicsDevice);
                Assert.False(NoteStyle.HasStylesInited);
                Assert.False(project.TrackViews[1].TrackProps.StyleProps.GetBarStyle().HasFx);
                Assert.Null(project.TrackViews[1].Geo);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                badCm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }

            Assert.False(NoteStyle.HasContent);
            Assert.False(NoteStyle.HasGraphicsDevice);
        }

        static Project BuildAsymmetricValleyProject()
        {
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 3360 },
                    new Track
                    {
                        Length = 3360,
                        Notes = new List<Note>
                        {
                            new Note { start = 0, stop = 479, channel = 0, pitch = 58, velocity = 50 },
                            new Note { start = 960, stop = 1680, channel = 0, pitch = 53, velocity = 28 },
                            new Note { start = 1200, stop = 3360, channel = 0, pitch = 58, velocity = 50 },
                        },
                    },
                },
                SongLengthT = 3360,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = 53;
            project.Props.MaxPitch = 58;
            return project;
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_line_join_is_centered_on_an_asymmetric_extremum()
        {
            // The valley note sits four times closer to the following note than to the
            // preceding one, so the two arms leaving the turn have very different
            // horizontal reach. Sizing the round join from that reach while leaving it
            // centered on the turn itself hung a rectangular shelf off the short side.
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildAsymmetricValleyProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 960.0 / 3360.0;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareRoundJoinCount);

                const int width = 1536;
                const int height = 912;
                Microsoft.Xna.Framework.Color[] Render(bool hardware)
                {
                    NoteStyle_Line.SetHardwareTessellation(hardware);
                    using var target = new RenderTarget2D(gds.GraphicsDevice, width, height,
                        false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                    using var depthStencil = new DepthStencilState
                    {
                        StencilEnable = true,
                        StencilFunction = CompareFunction.Greater,
                        StencilPass = StencilOperation.Replace,
                        ReferenceStencil = 1,
                    };
                    var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                    gds.GraphicsDevice.SetRenderTarget(target);
                    gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                    var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
                    gds.GraphicsDevice.DepthStencilState = depthStencil;
                    gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                        | ClearOptions.Stencil, clearColor, 1, 0);
                    try
                    {
                        track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                    }
                    finally
                    {
                        gds.GraphicsDevice.SetRenderTarget(null);
                        gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                    }

                    var pixels = new Microsoft.Xna.Framework.Color[width * height];
                    target.GetData(pixels);
                    Assert.Contains(pixels, pixel => pixel != clearColor);
                    return pixels;
                }

                // Largest single-row outward jump of either silhouette edge. The turn is
                // the lowest point of the track, so the join and its approach live in the
                // bottom rows; above them the arms converge and both edges move inward.
                // A shelf is exactly an outward jump there, and the cap itself only ever
                // curves inward, so a smooth join scores zero.
                (int Step, int Row, char Side) WidestOutwardStep(
                    Microsoft.Xna.Framework.Color[] pixels)
                {
                    var edges = new Dictionary<int, (int Left, int Right)>();
                    for (int y = 0; y < height; y++)
                    {
                        int minX = width;
                        int maxX = -1;
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[y * width + x].R < 100)
                                continue;
                            minX = Math.Min(minX, x);
                            maxX = Math.Max(maxX, x);
                        }
                        if (maxX >= 0)
                            edges[y] = (minX, maxX);
                    }

                    Assert.NotEmpty(edges);
                    int bottom = edges.Keys.Max();
                    var widest = (Step: 0, Row: -1, Side: '-');
                    for (int y = bottom - 250; y <= bottom; y++)
                    {
                        if (!edges.TryGetValue(y, out var row)
                            || !edges.TryGetValue(y - 1, out var above))
                            continue;
                        if (row.Right - above.Right > widest.Step)
                            widest = (row.Right - above.Right, y, 'R');
                        if (above.Left - row.Left > widest.Step)
                            widest = (above.Left - row.Left, y, 'L');
                    }
                    return widest;
                }

                // The shelf appears once the arms stack into a single stroke, which is a
                // function of horizontal squeeze; 44.09 is the reported project's viewport.
                foreach (float viewWidth in new[] { 30f, 44.090126f, 60f, 88f, 200f })
                {
                    track.TrackProps.SpatialProps.ViewWidthQn = viewWidth;
                    var hardwareStep = WidestOutwardStep(Render(hardware: true));
                    var legacyStep = WidestOutwardStep(Render(hardware: false));
                    Assert.InRange(legacyStep.Step, 0, 1);
                    Assert.True(hardwareStep.Step <= legacyStep.Step + 1,
                        $"Shelf at viewport width {viewWidth}: silhouette jumps "
                        + $"{hardwareStep.Step}px outward on the {hardwareStep.Side} side at "
                        + $"row {hardwareStep.Row}; legacy jumps {legacyStep.Step}px.");
                }
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        static Project BuildFlatNoteProject()
        {
            // One sustained note: a horizontal capsule with a round cap at each end and no
            // joins, so the caps are exactly the first and last radius worth of columns.
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 7680 },
                    new Track
                    {
                        Length = 7680,
                        Notes = new List<Note>
                        {
                            new Note { start = 1920, stop = 5760, channel = 0, pitch = 70, velocity = 100 },
                        },
                    },
                },
                SongLengthT = 7680,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = 65;
            project.Props.MaxPitch = 75;
            return project;
        }

        // Half a period is ~5px on a 768px capture while the line radius is ~19px, so a cap or a
        // join disk spans several stripes - a frozen coordinate shows up as one flat colour.
        const int StripeTextureWidth = 24;

        static Texture2D CreateStripeTexture(GraphicsDevice device)
        {
            var texture = new Texture2D(device, StripeTextureWidth, 1);
            var texels = new Microsoft.Xna.Framework.Color[StripeTextureWidth];
            for (int i = 0; i < StripeTextureWidth; i++)
            {
                texels[i] = i < StripeTextureWidth / 2
                    ? new Microsoft.Xna.Framework.Color(255, 0, 0)
                    : new Microsoft.Xna.Framework.Color(0, 255, 0);
            }
            texture.SetData(texels);
            return texture;
        }

        /// <summary>
        /// A white stroke multiplied by a red/green stripe texture tiled along the note. The edge
        /// blur and the lighting are both uniform scales, so which of R and G wins survives them
        /// and reads back the u coordinate a pixel was actually drawn with.
        /// </summary>
        static void ApplyStripeMaterial(Project project, TrackView track, Texture2D stripes)
        {
            var material = track.TrackProps.MaterialProps;
            material.TexProps.Texture = stripes;
            material.TexProps.TexColBlend = true;   // colour * texel instead of an HSL shift
            material.TexProps.PointSmp = true;
            material.TexProps.UAnchor = TexAnchorEnum.Note;
            material.TexProps.VAnchor = TexAnchorEnum.Note;
            material.TexProps.UTile = true;
            material.TexProps.VTile = false;
            material.TexProps.KeepAspect = false;
            material.Normal.Sat = 0;                // white: the texel colour survives unchanged
            material.Normal.Lum = 2;
            var global = project.GlobalTrackProps.MaterialProps;
            global.Hue = 0;
            global.Transp = 1;
            global.Normal.Sat = 1;
            global.Normal.Lum = 1;
        }

        static int StripeSign(Microsoft.Xna.Framework.Color pixel)
        {
            if (pixel.R > pixel.G + 40 && pixel.R > 60)
                return 1;
            if (pixel.G > pixel.R + 40 && pixel.G > 60)
                return -1;
            return 0;
        }

        static (int Red, int Green) CountStripes(Microsoft.Xna.Framework.Color[] pixels, int width,
            int firstRow, int lastRow, int firstColumn, int lastColumn)
        {
            int red = 0;
            int green = 0;
            for (int y = firstRow; y <= lastRow; y++)
            {
                for (int x = firstColumn; x <= lastColumn; x++)
                {
                    int sign = StripeSign(pixels[y * width + x]);
                    if (sign > 0)
                        red++;
                    else if (sign < 0)
                        green++;
                }
            }
            return (red, green);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_line_caps_carry_the_texture_past_the_note()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            Texture2D stripes = null;
            try
            {
                var project = BuildFlatNoteProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                stripes = CreateStripeTexture(gds.GraphicsDevice);
                ApplyStripeMaterial(project, track, stripes);   // before the bake: geo carries texcoords
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;                      // note centred on screen

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareStartCapCount);
                Assert.Equal(1, bakedGeo.hardwareEndCapCount);

                const int width = 768;
                const int height = 456;
                var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                NoteStyle_Line.SetHardwareTessellation(true);
                using var target = new RenderTarget2D(gds.GraphicsDevice, width, height, false,
                    SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                gds.GraphicsDevice.SetRenderTarget(target);
                gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                gds.GraphicsDevice.Clear(clearColor);
                try
                {
                    track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                }
                finally
                {
                    gds.GraphicsDevice.SetRenderTarget(null);
                }
                var pixels = new Microsoft.Xna.Framework.Color[width * height];
                target.GetData(pixels);

                int minX = width, maxX = -1, minY = height, maxY = -1;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (StripeSign(pixels[y * width + x]) == 0)
                            continue;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }
                }
                Assert.True(maxX > minX, "no textured stroke was rendered");
                // A horizontal capsule is exactly one diameter tall, so its caps are the first
                // and the last radius worth of columns.
                int radius = (maxY - minY + 1) / 2;
                Assert.InRange(radius, 12, 30);

                var startCap = CountStripes(pixels, width, minY, maxY, minX + 1, minX + radius);
                var endCap = CountStripes(pixels, width, minY, maxY, maxX - radius, maxX - 1);

                // A cap is a rectangle pushed one radius past the end of the curve, where the
                // domain's curve parameter is pinned. Pinning the texture coordinate with it
                // smeared the endpoint's single texel column over the whole semicircle, so each
                // cap came out one flat colour instead of continuing the stripes.
                Assert.True(startCap.Red > 20 && startCap.Green > 20,
                    $"start cap is not striped: {startCap.Red} red / {startCap.Green} green px.");
                Assert.True(endCap.Red > 20 && endCap.Green > 20,
                    $"end cap is not striped: {endCap.Red} red / {endCap.Green} green px.");
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                stripes?.Dispose();
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        static Microsoft.Xna.Framework.Color[] RenderTrack(GraphicsDeviceService gds,
            Project project, TrackView track, out int width, out int height)
        {
            width = 768;
            height = 456;
            var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
            NoteStyle_Line.SetHardwareTessellation(true);
            using var target = new RenderTarget2D(gds.GraphicsDevice, width, height, false,
                SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            using var depthStencil = new DepthStencilState
            {
                StencilEnable = true,
                StencilFunction = CompareFunction.Greater,
                StencilPass = StencilOperation.Replace,
                ReferenceStencil = 1,
            };
            gds.GraphicsDevice.SetRenderTarget(target);
            gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
            gds.GraphicsDevice.DepthStencilState = depthStencil;
            gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                | ClearOptions.Stencil, clearColor, 1, 0);
            try
            {
                track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
            }
            finally
            {
                gds.GraphicsDevice.SetRenderTarget(null);
                gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
            }
            var pixels = new Microsoft.Xna.Framework.Color[width * height];
            target.GetData(pixels);
            Assert.Contains(pixels, pixel => pixel != clearColor);
            return pixels;
        }

        /// <summary>
        /// Largest number of red/green stripe alternations along any single row of a box, and
        /// the widest run of textured pixels a row of that box has. Their ratio is how densely
        /// the texture repeats across the stroke there.
        /// </summary>
        static (int Transitions, int Width) StripeDensity(Microsoft.Xna.Framework.Color[] pixels,
            int width, int firstRow, int lastRow, int firstColumn, int lastColumn)
        {
            int worstTransitions = 0;
            int widestRun = 0;
            for (int y = firstRow; y <= lastRow; y++)
            {
                int transitions = 0;
                int run = 0;
                int previous = 0;
                for (int x = firstColumn; x <= lastColumn; x++)
                {
                    int sign = StripeSign(pixels[y * width + x]);
                    if (sign == 0)
                        continue;
                    run++;
                    if (previous != 0 && sign != previous)
                        transitions++;
                    previous = sign;
                }
                worstTransitions = Math.Max(worstTransitions, transitions);
                widestRun = Math.Max(widestRun, run);
            }
            return (worstTransitions, widestRun);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Squeezed_track_view_keeps_the_cap_texture_off_the_note_scale()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            Texture2D stripes = null;
            try
            {
                var project = BuildFlatNoteProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                stripes = CreateStripeTexture(gds.GraphicsDevice);
                ApplyStripeMaterial(project, track, stripes);
                // One texture across the whole note, so a repeat count reads directly off the
                // number of red/green alternations.
                track.TrackProps.MaterialProps.TexProps.UTile = false;
                NoteStyle.SetProject(project);
                // Baked at the global 16 QN, drawn through a far wider track view. The
                // note collapses to well under one line diameter while the cap keeps its full
                // radius, which is what made the cap out-repeat the note it caps.
                track.TrackProps.SpatialProps.ViewWidthQn = 1024;
                project.NormSongPos = 0.5;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareStartCapCount);
                Assert.Equal(1, bakedGeo.hardwareEndCapCount);
                Assert.Equal(0.015625f, project.TrackViewWidthQnScale(track.TrackProps), 6);

                var pixels = RenderTrack(gds, project, track, out int width, out int height);

                int minX = width, maxX = -1, minY = height, maxY = -1;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (StripeSign(pixels[y * width + x]) == 0)
                            continue;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }
                }
                Assert.True(maxX > minX, "no textured stroke was rendered");
                int radius = (maxY - minY + 1) / 2;
                Assert.InRange(radius, 12, 30);
                // The squeeze is real: the note is now narrower than a single cap.
                int noteWidth = maxX - minX + 1 - 2 * radius;
                Assert.InRange(noteWidth, 1, radius);

                var startCap = StripeDensity(pixels, width, minY, maxY, minX + 1, minX + radius);
                var endCap = StripeDensity(pixels, width, minY, maxY, maxX - radius, maxX - 1);

                // Each cap may show at most about one pass over the texture. Advancing at the
                // curve parameter one radius of screen space is worth ran through the note's
                // whole coordinate range several times over, tiling the texture across a cap
                // far more finely than anywhere on the stroke it belongs to.
                // Each cap may show at most about one pass over the texture. Advancing at the
                // curve parameter one radius of screen space is worth ran through the note's
                // whole coordinate range three times over here, tiling the texture across a cap
                // far more finely than anywhere on the stroke the cap belongs to. A cap with no
                // alternation at all would mean the coordinate is pinned again.
                Assert.InRange(startCap.Transitions, 1, 3);
                Assert.InRange(endCap.Transitions, 1, 3);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                stripes?.Dispose();
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_round_join_carries_the_texture_through_the_bend()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            Texture2D stripes = null;
            try
            {
                var project = BuildSharpPeakProject();
                project.Props.MaxPitch = 85;
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;
                track.TrackProps.SpatialProps.ViewWidthQn = 12.771335f;

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                stripes = CreateStripeTexture(gds.GraphicsDevice);
                ApplyStripeMaterial(project, track, stripes);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.72;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(1, bakedGeo.hardwareRoundJoinCount);

                const int width = 768;
                const int height = 456;
                var clearColor = new Microsoft.Xna.Framework.Color(1, 2, 3, 4);
                NoteStyle_Line.SetHardwareTessellation(true);
                using var target = new RenderTarget2D(gds.GraphicsDevice, width, height, false,
                    SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                using var depthStencil = new DepthStencilState
                {
                    StencilEnable = true,
                    StencilFunction = CompareFunction.Greater,
                    StencilPass = StencilOperation.Replace,
                    ReferenceStencil = 1,
                };
                gds.GraphicsDevice.SetRenderTarget(target);
                gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
                var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
                gds.GraphicsDevice.DepthStencilState = depthStencil;
                gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                    | ClearOptions.Stencil, clearColor, 1, 0);
                try
                {
                    track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
                }
                finally
                {
                    gds.GraphicsDevice.SetRenderTarget(null);
                    gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                }
                var pixels = new Microsoft.Xna.Framework.Color[width * height];
                target.GetData(pixels);

                int topRow = -1;
                for (int y = 0; y < height && topRow < 0; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (StripeSign(pixels[y * width + x]) != 0)
                        {
                            topRow = y;
                            break;
                        }
                    }
                }
                Assert.True(topRow >= 0, "no textured stroke was rendered");

                // The peak's round join is the topmost geometry and is drawn before the arms, so
                // the rows just under the top of the stroke are the join disk. Its texture used
                // to be a lerp of the packed pair over the domain quad, which pinned u to the
                // note end - the whole disk came out one flat colour and laid v across the
                // disk's vertical axis instead of along the arm's normal.
                // The disk's apex is the only thing in the stroke's topmost row, so its run
                // centres on the join. Probe well inside the disk (a ~19px radius here) to stay
                // clear of the two arms, which pass around it and are striped either way.
                int apexLeft = width, apexRight = -1;
                for (int x = 0; x < width; x++)
                {
                    if (StripeSign(pixels[topRow * width + x]) == 0)
                        continue;
                    apexLeft = Math.Min(apexLeft, x);
                    apexRight = Math.Max(apexRight, x);
                }
                int joinX = (apexLeft + apexRight) / 2;
                var joinDisk = CountStripes(pixels, width, topRow + 4, topRow + 12,
                    joinX - 9, joinX + 9);
                Assert.True(joinDisk.Red > 20 && joinDisk.Green > 20,
                    $"round join is not textured: {joinDisk.Red} red / {joinDisk.Green} green px.");

                // The arms leave this peak steeply, so the texture has to run along them: a row
                // across the disk stays nearly one colour. Reading the disk in the curve's own
                // frame instead laid the texture out as though the line were horizontal - the
                // tangent at an extremum is flattened - and tiled it finely across these rows.
                var acrossStroke = StripeDensity(pixels, width, topRow + 4, topRow + 12,
                    joinX - 9, joinX + 9);
                Assert.InRange(acrossStroke.Transitions, 0, 4);
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                stripes?.Dispose();
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        static Project BuildSingleNoteProject(int durationTicks, int pitchHalfSpan)
        {
            const int centerTick = 3840;
            const int pitch = 70;
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 7680 },
                    new Track
                    {
                        Length = 7680,
                        Notes = new List<Note>
                        {
                            new Note
                            {
                                start = centerTick - durationTicks / 2,
                                stop = centerTick + durationTicks / 2,
                                channel = 0,
                                pitch = pitch,
                                velocity = 100,
                            },
                        },
                    },
                },
                SongLengthT = 7680,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = pitch - pitchHalfSpan;
            project.Props.MaxPitch = pitch + pitchHalfSpan;
            return project;
        }

        static void ApplyFlatWhiteMaterialAndLight(Project project, TrackView track)
        {
            var globalMat = project.GlobalTrackProps.MaterialProps;
            globalMat.Hue = 0;
            globalMat.Transp = 1;
            globalMat.Normal.Sat = 0;
            globalMat.Normal.Lum = 1;
            globalMat.Hilited.Sat = 0;
            globalMat.Hilited.Lum = 1;
            globalMat.TexProps.DisableTexture = true;

            var trackMat = track.TrackProps.MaterialProps;
            trackMat.Transp = 1;
            trackMat.Normal.Sat = 0;
            trackMat.Normal.Lum = 2;
            trackMat.Hilited.Sat = 0;
            trackMat.Hilited.Lum = 2;
            trackMat.TexProps.DisableTexture = true;

            var light = project.GlobalTrackProps.LightProps;
            light.AmbientAmount = 1;
            light.AmbientColor = Microsoft.Xna.Framework.Color.White;
            light.DiffuseAmount = 0;
            light.SpecAmount = 0;
            light.MasterAmount = 1;
            light.MasterColor = Microsoft.Xna.Framework.Color.White;
            track.TrackProps.LightProps.UseGlobalLight = true;
        }

        static Microsoft.Xna.Framework.Color[] RenderSquareAspectTrack(
            GraphicsDeviceService gds, Project project, TrackView track,
            bool hardwareTessellation, out int width, out int height)
        {
            // Exact 16:9 matches Camera's default XYRatio so world X and Y map 1:1 to pixels.
            width = 800;
            height = 450;
            NoteStyle_Line.SetHardwareTessellation(hardwareTessellation);
            using var target = new RenderTarget2D(gds.GraphicsDevice, width, height, false,
                SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            using var depthStencil = new DepthStencilState
            {
                StencilEnable = true,
                StencilFunction = CompareFunction.Greater,
                StencilPass = StencilOperation.Replace,
                ReferenceStencil = 1,
            };
            var oldDepthStencil = gds.GraphicsDevice.DepthStencilState;
            var oldBlendState = gds.GraphicsDevice.BlendState;
            gds.GraphicsDevice.SetRenderTarget(target);
            gds.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            gds.GraphicsDevice.BlendState = BlendState.AlphaBlend;
            gds.GraphicsDevice.DepthStencilState = depthStencil;
            gds.GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer
                | ClearOptions.Stencil, Microsoft.Xna.Framework.Color.Transparent, 1, 0);
            try
            {
                track.DrawTrack(project.GlobalTrackProps, defaultStyle: false);
            }
            finally
            {
                gds.GraphicsDevice.SetRenderTarget(null);
                gds.GraphicsDevice.DepthStencilState = oldDepthStencil;
                gds.GraphicsDevice.BlendState = oldBlendState;
            }
            var pixels = new Microsoft.Xna.Framework.Color[width * height];
            target.GetData(pixels);
            return pixels;
        }

        static (int MinX, int MaxX, int MinY, int MaxY) LitBounds(
            Microsoft.Xna.Framework.Color[] pixels, int width, int height, byte threshold = 16)
        {
            int minX = width, maxX = -1, minY = height, maxY = -1;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var p = pixels[y * width + x];
                    if (p.R < threshold && p.G < threshold && p.B < threshold)
                        continue;
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
            }
            return (minX, maxX, minY, maxY);
        }

        static (int First, int Last) RowLitSpan(
            Microsoft.Xna.Framework.Color[] pixels, int width, int row, byte threshold = 16)
        {
            int first = width, last = -1;
            for (int x = 0; x < width; x++)
            {
                var p = pixels[row * width + x];
                if (p.R < threshold && p.G < threshold && p.B < threshold)
                    continue;
                first = Math.Min(first, x);
                last = Math.Max(last, x);
            }
            return (first, last);
        }

        static (int First, int Last) ColLitSpan(
            Microsoft.Xna.Framework.Color[] pixels, int width, int height, int col, byte threshold = 16)
        {
            int first = height, last = -1;
            for (int y = 0; y < height; y++)
            {
                var p = pixels[y * width + col];
                if (p.R < threshold && p.G < threshold && p.B < threshold)
                    continue;
                first = Math.Min(first, y);
                last = Math.Max(last, y);
            }
            return (first, last);
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SquareAspect_wide_bar_forms_half_circle_ends_and_tracks_width_scale()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildSingleNoteProject(durationTicks: 2400, pitchHalfSpan: 2);
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Bar;
                var barStyle = track.TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(selectItem: true, "Round");
                var mod = barStyle.SelectedModEntry;
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = true;
                mod.YOriginEnable = true;
                mod.CombineXY = 1; // x^2 + y^2
                mod.SquareAspect = true;
                mod.ColorDestEnable = true;
                mod.ColorDest = Microsoft.Xna.Framework.Color.White;
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 0;
                mod.FadeOut = 0;
                mod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                // Test both default ViewWidthQn (VertWidthScale == 1) and per-track ViewWidthQn
                // (VertWidthScale == 1.6): Bar.fx must scale worldSize.x by VertWidthScale and keep
                // worldSize.y unscaled so the end-caps stay circular at any width scale.
                foreach (float viewWidthQn in new[] { 16f, 10f })
                {
                    track.TrackProps.SpatialProps.ViewWidthQn = viewWidthQn;
                    var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                    var b = LitBounds(pixels, w, h);
                    int noteW = b.MaxX - b.MinX + 1;
                    int noteH = b.MaxY - b.MinY + 1;
                    Assert.True(noteW > noteH * 2, $"expected wide bar, got {noteW}x{noteH}");

                    double r = (b.MaxY - b.MinY) * 0.5;
                    double cy = (b.MinY + b.MaxY) * 0.5;
                    for (int y = b.MinY + 4; y <= b.MaxY - 4; y++)
                    {
                        var (firstX, lastX) = RowLitSpan(pixels, w, y);
                        double dy = y - cy;
                        double expectedInset = r - Math.Sqrt(Math.Max(0, r * r - dy * dy));
                        double leftInset = firstX - b.MinX;
                        double rightInset = b.MaxX - lastX;
                        Assert.True(Math.Abs(leftInset - expectedInset) <= 2.5,
                            $"viewWidth={viewWidthQn}, y={y}: left inset {leftInset:F1} != circle {expectedInset:F1} (R={r:F1}, W={noteW})");
                        Assert.True(Math.Abs(rightInset - expectedInset) <= 2.5,
                            $"viewWidth={viewWidthQn}, y={y}: right inset {rightInset:F1} != circle {expectedInset:F1} (R={r:F1}, W={noteW})");
                    }

                    // Middle columns (farther than R from both x edges) span the full height.
                    int midX = (b.MinX + b.MaxX) / 2;
                    var (midTop, midBot) = ColLitSpan(pixels, w, h, midX);
                    Assert.Equal(b.MinY, midTop);
                    Assert.Equal(b.MaxY, midBot);
                }

                // Sanity check: turning SquareAspect off stretches the same bar into an ellipse
                // whose horizontal inset near the top/bottom is much larger than a circle's.
                track.TrackProps.SpatialProps.ViewWidthQn = 16f;
                mod.SquareAspect = false;
                var ellipsePixels = RenderSquareAspectTrack(gds, project, track, true, out int ew, out int eh);
                var eb = LitBounds(ellipsePixels, ew, eh);
                double er = (eb.MaxY - eb.MinY) * 0.5;
                int probeY = eb.MinY + (int)(er * 0.35);
                var (eFirst, _) = RowLitSpan(ellipsePixels, ew, probeY);
                double eDy = probeY - (eb.MinY + eb.MaxY) * 0.5;
                double circleInset = er - Math.Sqrt(Math.Max(0, er * er - eDy * eDy));
                Assert.True((eFirst - eb.MinX) > circleInset * 2.0,
                    $"without SquareAspect, inset {eFirst - eb.MinX} should be an elongated ellipse (> 2x circle inset {circleInset:F1})");
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SquareAspect_tall_bar_adapts_y_to_shorter_x_axis()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                // Short duration + tiny pitch range => bar is taller than it is wide.
                var project = BuildSingleNoteProject(durationTicks: 480, pitchHalfSpan: 1);
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Bar;
                var barStyle = track.TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(selectItem: true, "Round");
                var mod = barStyle.SelectedModEntry;
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = true;
                mod.YOriginEnable = true;
                mod.CombineXY = 1; // x^2 + y^2
                mod.SquareAspect = true;
                mod.ColorDestEnable = true;
                mod.ColorDest = Microsoft.Xna.Framework.Color.White;
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 0;
                mod.FadeOut = 0;
                mod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                var b = LitBounds(pixels, w, h);
                int noteW = b.MaxX - b.MinX + 1;
                int noteH = b.MaxY - b.MinY + 1;
                Assert.True(noteH > noteW * 1.8, $"expected tall bar, got {noteW}x{noteH}");

                double r = (b.MaxX - b.MinX) * 0.5;
                double cx = (b.MinX + b.MaxX) * 0.5;
                for (int x = b.MinX + 4; x <= b.MaxX - 4; x++)
                {
                    var (firstY, lastY) = ColLitSpan(pixels, w, h, x);
                    double dx = x - cx;
                    double expectedInset = r - Math.Sqrt(Math.Max(0, r * r - dx * dx));
                    double topInset = firstY - b.MinY;
                    double botInset = b.MaxY - lastY;
                    Assert.True(Math.Abs(topInset - expectedInset) <= 2.5,
                        $"x={x}: top inset {topInset:F1} != circle {expectedInset:F1} (R={r:F1}, H={noteH})");
                    Assert.True(Math.Abs(botInset - expectedInset) <= 2.5,
                        $"x={x}: bottom inset {botInset:F1} != circle {expectedInset:F1} (R={r:F1}, H={noteH})");
                }

                // Middle row spans the full width.
                int midY = (b.MinY + b.MaxY) / 2;
                var (midLeft, midRight) = RowLitSpan(pixels, w, midY);
                Assert.Equal(b.MinX, midLeft);
                Assert.Equal(b.MaxX, midRight);
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SquareAspect_edge_origins_stay_symmetric_and_nan_free()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildSingleNoteProject(durationTicks: 2400, pitchHalfSpan: 2);
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Bar;
                var barStyle = track.TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(selectItem: true, "HalfRound");
                var mod = barStyle.SelectedModEntry;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = true;
                mod.YOriginEnable = true;
                mod.CombineXY = 1; // x^2 + y^2
                mod.SquareAspect = true;
                mod.ColorDestEnable = true;
                mod.ColorDest = Microsoft.Xna.Framework.Color.White;
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 0;
                mod.FadeOut = 0;
                mod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                // Origin.x = 0: flat left edge, circular right end symmetric top-to-bottom.
                // Previously, missing .x/.y swizzles on distToEdgeFromOrigin broke top/bottom
                // symmetry whenever Origin != (0.5, 0.5).
                mod.XOrigin = 0f;
                var leftFlat = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                var b0 = LitBounds(leftFlat, w, h);
                double r0 = (b0.MaxY - b0.MinY) * 0.5;
                double cy0 = (b0.MinY + b0.MaxY) * 0.5;
                for (int y = b0.MinY + 4; y <= b0.MaxY - 4; y++)
                {
                    var (firstX, lastX) = RowLitSpan(leftFlat, w, y);
                    double dy = y - cy0;
                    double expectedInset = r0 - Math.Sqrt(Math.Max(0, r0 * r0 - dy * dy));
                    Assert.True(Math.Abs(firstX - b0.MinX) <= 1,
                        $"Origin.x=0, y={y}: left edge should be flat, got {firstX} vs {b0.MinX}");
                    Assert.True(Math.Abs((b0.MaxX - lastX) - expectedInset) <= 2.5,
                        $"Origin.x=0, y={y}: right inset {b0.MaxX - lastX} != circle {expectedInset:F1}");
                }

                // Origin.x = 1: circular left end symmetric top-to-bottom, flat right edge (no 0/0 NaN).
                mod.XOrigin = 1f;
                var rightFlat = RenderSquareAspectTrack(gds, project, track, true, out w, out h);
                var b1 = LitBounds(rightFlat, w, h);
                double r1 = (b1.MaxY - b1.MinY) * 0.5;
                double cy1 = (b1.MinY + b1.MaxY) * 0.5;
                for (int y = b1.MinY + 4; y <= b1.MaxY - 4; y++)
                {
                    var (firstX, lastX) = RowLitSpan(rightFlat, w, y);
                    double dy = y - cy1;
                    double expectedInset = r1 - Math.Sqrt(Math.Max(0, r1 * r1 - dy * dy));
                    Assert.True(Math.Abs((firstX - b1.MinX) - expectedInset) <= 2.5,
                        $"Origin.x=1, y={y}: left inset {firstX - b1.MinX} != circle {expectedInset:F1}");
                    Assert.True(Math.Abs(b1.MaxX - lastX) <= 1,
                        $"Origin.x=1, y={y}: right edge should be flat, got {lastX} vs {b1.MaxX}");
                }
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SquareAspect_bar_gradient_clamps_long_axis_and_matches_short_axis_rate()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildSingleNoteProject(durationTicks: 2400, pitchHalfSpan: 2);
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Bar;
                var barStyle = track.TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(selectItem: true, "Grad");
                var mod = barStyle.SelectedModEntry;
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = true;
                mod.YOriginEnable = true;
                mod.CombineXY = 0; // x + y
                mod.SquareAspect = true;
                mod.ColorDestEnable = true;
                // Base color is white (1,1,1), ColorDest is red (1,0,0), FadeOut=1 makes
                // getInterpolant return (1 - dist), so G channel equals dist directly (0 at
                // origin/plateau, 255 at edge).
                mod.ColorDest = Microsoft.Xna.Framework.Color.Red;
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 0;
                mod.FadeOut = 1;
                mod.Power = 1;
                mod.DiscardAfterStop = false;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                var b = LitBounds(pixels, w, h);
                int r = (b.MaxY - b.MinY) / 2;
                int midY = (b.MinY + b.MaxY) / 2;
                int midX = (b.MinX + b.MaxX) / 2;
                Assert.True(b.MaxX - b.MinX > r * 4, "bar should have a wide middle plateau");

                // Anywhere >= R pixels from the left/right edges along the vertical center,
                // normalized distance from origin is 0 (i.e. normDistFromEdge == 1) -> G == 0.
                for (int x = b.MinX + r + 2; x <= b.MaxX - r - 2; x++)
                {
                    byte g = pixels[midY * w + x].G;
                    Assert.True(g <= 4, $"plateau pixel at x={x} should have G≈0, got {g}");
                }

                // At equal pixel distances d < R from the left, right, top, and bottom edges along
                // the centerlines, the gradient value must match (same rate of change on both axes).
                for (int d = 4; d <= r - 4; d += 4)
                {
                    byte gLeft = pixels[midY * w + (b.MinX + d)].G;
                    byte gRight = pixels[midY * w + (b.MaxX - d)].G;
                    byte gTop = pixels[(b.MinY + d) * w + midX].G;
                    byte gBot = pixels[(b.MaxY - d) * w + midX].G;
                    Assert.True(Math.Abs(gLeft - gTop) <= 12,
                        $"d={d}: left G={gLeft} != top G={gTop}");
                    Assert.True(Math.Abs(gRight - gBot) <= 12,
                        $"d={d}: right G={gRight} != bottom G={gBot}");
                }
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [Trait("Category", "Integration")]
        public void SquareAspect_line_forms_half_circle_ends_for_wide_and_short_notes(bool hardwareTessellation)
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                // 1) Wide line note (length > line width): circular left/right caps.
                var wideProject = BuildSingleNoteProject(durationTicks: 2400, pitchHalfSpan: 5);
                wideProject.CreateTrackViews(2, eraseCurrent: true);
                var wideTrack = wideProject.TrackViews[1];
                wideTrack.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var wideLine = wideTrack.TrackProps.StyleProps.GetLineStyle();
                wideLine.LineWidth = 60;
                wideLine.HlSize = 0;
                wideLine.AddModEntry(selectItem: true, "Round");
                var wideMod = wideLine.SelectedModEntry;
                wideMod.XOrigin = 0.5f;
                wideMod.YOrigin = 0.5f;
                wideMod.XOriginEnable = true;
                wideMod.YOriginEnable = true;
                wideMod.CombineXY = 1; // x^2 + y^2
                wideMod.SquareAspect = true;
                wideMod.ColorDestEnable = true;
                wideMod.ColorDest = Microsoft.Xna.Framework.Color.White;
                wideMod.Start = 0;
                wideMod.Stop = 1;
                wideMod.FadeIn = 0;
                wideMod.FadeOut = 0;
                wideMod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(wideProject, wideTrack);

                // 2) Short/tall line note (length < line width): circular top/bottom caps.
                var shortProject = BuildSingleNoteProject(durationTicks: 480, pitchHalfSpan: 5);
                shortProject.CreateTrackViews(2, eraseCurrent: true);
                var shortTrack = shortProject.TrackViews[1];
                shortTrack.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var shortLine = shortTrack.TrackProps.StyleProps.GetLineStyle();
                shortLine.LineWidth = 140;
                shortLine.HlSize = 0;
                shortLine.AddModEntry(selectItem: true, "Round");
                var shortMod = shortLine.SelectedModEntry;
                shortMod.XOrigin = 0.5f;
                shortMod.YOrigin = 0.5f;
                shortMod.XOriginEnable = true;
                shortMod.YOriginEnable = true;
                shortMod.CombineXY = 1; // x^2 + y^2
                shortMod.SquareAspect = true;
                shortMod.ColorDestEnable = true;
                shortMod.ColorDest = Microsoft.Xna.Framework.Color.White;
                shortMod.Start = 0;
                shortMod.Stop = 1;
                shortMod.FadeIn = 0;
                shortMod.FadeOut = 0;
                shortMod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(shortProject, shortTrack);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);

                NoteStyle.SetProject(wideProject);
                wideProject.NormSongPos = 0.5;

                var widePixels = RenderSquareAspectTrack(
                    gds, wideProject, wideTrack, hardwareTessellation, out int w, out int h);
                var wb = LitBounds(widePixels, w, h);
                int wideW = wb.MaxX - wb.MinX + 1;
                int wideH = wb.MaxY - wb.MinY + 1;
                Assert.True(wideW > wideH * 2,
                    $"hw={hardwareTessellation}: expected wide line, got {wideW}x{wideH}");
                double wr = (wb.MaxY - wb.MinY) * 0.5;
                double wcy = (wb.MinY + wb.MaxY) * 0.5;
                for (int y = wb.MinY + 4; y <= wb.MaxY - 4; y++)
                {
                    var (firstX, lastX) = RowLitSpan(widePixels, w, y);
                    double dy = y - wcy;
                    double expectedInset = wr - Math.Sqrt(Math.Max(0, wr * wr - dy * dy));
                    Assert.True(Math.Abs((firstX - wb.MinX) - expectedInset) <= 3.0,
                        $"hw={hardwareTessellation}, y={y}: wide line left inset {firstX - wb.MinX} != circle {expectedInset:F1}");
                    Assert.True(Math.Abs((wb.MaxX - lastX) - expectedInset) <= 3.0,
                        $"hw={hardwareTessellation}, y={y}: wide line right inset {wb.MaxX - lastX} != circle {expectedInset:F1}");
                }

                NoteStyle.SetProject(shortProject);
                shortProject.NormSongPos = 0.5;

                var shortPixels = RenderSquareAspectTrack(
                    gds, shortProject, shortTrack, hardwareTessellation, out w, out h);
                var sb = LitBounds(shortPixels, w, h);
                int shortW = sb.MaxX - sb.MinX + 1;
                int shortH = sb.MaxY - sb.MinY + 1;
                Assert.True(shortH > shortW * 1.5,
                    $"hw={hardwareTessellation}: expected tall/short line, got {shortW}x{shortH}");
                double sr = (sb.MaxX - sb.MinX) * 0.5;
                double scx = (sb.MinX + sb.MaxX) * 0.5;
                for (int x = sb.MinX + 4; x <= sb.MaxX - 4; x++)
                {
                    var (firstY, lastY) = ColLitSpan(shortPixels, w, h, x);
                    double dx = x - scx;
                    double expectedInset = sr - Math.Sqrt(Math.Max(0, sr * sr - dx * dx));
                    Assert.True(Math.Abs((firstY - sb.MinY) - expectedInset) <= 3.0,
                        $"hw={hardwareTessellation}, x={x}: short line top inset {firstY - sb.MinY} != circle {expectedInset:F1}");
                    Assert.True(Math.Abs((sb.MaxY - lastY) - expectedInset) <= 3.0,
                        $"hw={hardwareTessellation}, x={x}: short line bottom inset {sb.MaxY - lastY} != circle {expectedInset:F1}");
                }
            }
            finally
            {
                NoteStyle_Line.SetHardwareTessellation(true);
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void SquareAspect_zero_start_and_stop_does_not_leak_plateau_artifact()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildSingleNoteProject(durationTicks: 2400, pitchHalfSpan: 2);
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Bar;
                var barStyle = track.TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(selectItem: true, "ZeroRange");
                var mod = barStyle.SelectedModEntry;
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = true;
                mod.YOriginEnable = false;
                mod.SquareAspect = true;
                mod.ColorDestEnable = true;
                mod.ColorDest = Microsoft.Xna.Framework.Color.Red;
                mod.Start = 0;
                mod.Stop = 0;
                mod.FadeIn = 0;
                mod.FadeOut = 0;
                mod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 0.5;

                // With Start == Stop == 0 and DiscardAfterStop == true, even the SquareAspect
                // plateau where interpolant == 0 must be discarded rather than dividing 0/0 -> 1.
                var discarded = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                var db = LitBounds(discarded, w, h);
                Assert.True(db.MaxX < 0, $"expected empty render for Start=Stop=0 with discard, got bounds {db}");

                // With DiscardAfterStop == false, the entire bar (including the plateau) must stay
                // unmodulated white rather than turning red.
                mod.DiscardAfterStop = false;
                var kept = RenderSquareAspectTrack(gds, project, track, true, out w, out h);
                var kb = LitBounds(kept, w, h);
                Assert.True(kb.MaxX > kb.MinX, "expected visible bar when DiscardAfterStop is false");
                int midX = (kb.MinX + kb.MaxX) / 2;
                int midY = (kb.MinY + kb.MaxY) / 2;
                var centerPixel = kept[midY * w + midX];
                Assert.True(centerPixel.G >= 240 && centerPixel.B >= 240,
                    $"plateau center should stay unmodulated white, got ({centerPixel.R},{centerPixel.G},{centerPixel.B})");
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        static Project BuildZigzagSharpTurnProject()
        {
            // N-shaped melody with a unique highest peak (pitch 63) and unique lowest valley
            // (pitch 58) followed by a flat tail — mirrors t.vmp while keeping both extrema
            // isolated at b.MinY / b.MaxY even at extreme ViewWidthQn.
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>
                {
                    new Track { Length = 6720 },
                    new Track
                    {
                        Length = 6720,
                        Notes = new List<Note>
                        {
                            new Note { start = 960,  stop = 1920, channel = 0, pitch = 59, velocity = 100 },
                            new Note { start = 1920, stop = 2880, channel = 0, pitch = 63, velocity = 100 },
                            new Note { start = 2880, stop = 3840, channel = 0, pitch = 58, velocity = 100 },
                            new Note { start = 3840, stop = 4800, channel = 0, pitch = 62, velocity = 100 },
                            new Note { start = 4800, stop = 5760, channel = 0, pitch = 62, velocity = 100 },
                        },
                    },
                },
                SongLengthT = 6720,
            };
            var project = new Project { Notes = song };
            project.Props.MinPitch = 58;
            project.Props.MaxPitch = 63;
            return project;
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_round_join_modulates_distance_from_centerline_at_sharp_turns()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildZigzagSharpTurnProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;
                lineStyle.AddModEntry(selectItem: true, "EdgeGreen");
                var mod = lineStyle.SelectedModEntry;
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0.5f;
                mod.XOriginEnable = false;
                mod.YOriginEnable = true;
                mod.CombineXY = 1;
                mod.SquareAspect = false;
                mod.ColorDestEnable = true;
                // White base modulated toward pure green (0,255,0) with FadeIn=1, FadeOut=0:
                // R channel directly reads back 255 * (1 - normDistFromCenter).
                mod.ColorDest = new Microsoft.Xna.Framework.Color(0, 255, 0, 255);
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 1;
                mod.FadeOut = 0;
                mod.Power = 1;
                mod.DiscardAfterStop = true;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 2880.0 / 6720.0;

                var bakedGeo = Assert.IsType<LineGeo>(track.Geo);
                Assert.Equal(2, bakedGeo.hardwareRoundJoinCount);

                static (int MinX, int MaxX) RowSpanInWindow(Microsoft.Xna.Framework.Color[] pixels,
                    int w, int row, int xStart, int xEnd, byte gThreshold = 40)
                {
                    int minX = w, maxX = -1;
                    xStart = Math.Max(0, xStart);
                    xEnd = Math.Min(w - 1, xEnd);
                    for (int x = xStart; x <= xEnd; x++)
                    {
                        if (pixels[row * w + x].G < gThreshold)
                            continue;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                    }
                    return (minX, maxX);
                }

                // 1) Open sharp turns (ViewWidthQn = 16, both DiscardAfterStop = true and false).
                foreach (bool discardAfterStop in new[] { true, false })
                {
                    mod.DiscardAfterStop = discardAfterStop;
                    track.TrackProps.SpatialProps.ViewWidthQn = 16f;
                    var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                    var b = LitBounds(pixels, w, h, threshold: 40);
                    Assert.True(b.MaxX > b.MinX && b.MaxY > b.MinY);

                    int peakTop = b.MinY;
                    var (peakApexL, peakApexR) = RowSpanInWindow(pixels, w, peakTop + 1, b.MinX, b.MaxX);
                    int peakCenterX = (peakApexL + peakApexR) / 2;

                    // At ~80% of one radius (~16px on 800x450) below the peak apex, the old round join
                    // painted a flat horizontal unmodulated bar (R≈200+) all the way across the
                    // semicircle; with centerline-distance shading, the outer flanks are green (low R)
                    // while the center stays bright (high R).
                    int probeY = peakTop + 16;
                    var (probeL, probeR) = RowSpanInWindow(pixels, w, probeY, peakCenterX - 60, peakCenterX + 60);
                    Assert.True(probeR - probeL >= 30, $"expected wide peak at y={probeY}");
                    byte centerR = pixels[probeY * w + peakCenterX].R;
                    byte leftEdgeR = pixels[probeY * w + (probeL + 3)].R;
                    byte rightEdgeR = pixels[probeY * w + (probeR - 3)].R;
                    Assert.True(centerR >= 160, $"discard={discardAfterStop}: peak center should stay bright, got R={centerR}");
                    Assert.True(leftEdgeR <= 80, $"discard={discardAfterStop}: peak left flank should modulate green, got R={leftEdgeR}");
                    Assert.True(rightEdgeR <= 80, $"discard={discardAfterStop}: peak right flank should modulate green, got R={rightEdgeR}");

                    // No hard seam step across the interior of the outer peak cap (staying clear of
                    // the 1.5px FadeOut antialiasing rim, which fades back toward the base color
                    // when DiscardAfterStop is false). The old shader jumped > 120 in R across the
                    // round-join chord and arc edges right through the interior of the turn.
                    int maxPeakStep = 0;
                    for (int y = peakTop + 5; y <= peakTop + 22; y++)
                    {
                        var (lx, rx) = RowSpanInWindow(pixels, w, y, peakCenterX - 50, peakCenterX + 50);
                        for (int x = lx + 5; x <= rx - 5; x++)
                        {
                            var here = pixels[y * w + x];
                            var right = pixels[y * w + (x + 1)];
                            var below = pixels[(y + 1) * w + x];
                            if (here.G >= 200 && right.G >= 200)
                                maxPeakStep = Math.Max(maxPeakStep, Math.Abs(here.R - right.R));
                            if (here.G >= 200 && below.G >= 200)
                                maxPeakStep = Math.Max(maxPeakStep, Math.Abs(here.R - below.R));
                        }
                    }
                    Assert.True(maxPeakStep <= 35,
                        $"discard={discardAfterStop}: sharp shading seam inside peak round join (max adjacent dR={maxPeakStep}).");

                    // Same check for the bottom valley (unique lowest feature at b.MaxY).
                    int valleyBot = b.MaxY;
                    var (valApexL, valApexR) = RowSpanInWindow(pixels, w, valleyBot - 1, b.MinX, b.MaxX);
                    int valleyCenterX = (valApexL + valApexR) / 2;
                    int vProbeY = valleyBot - 16;
                    var (vL, vR) = RowSpanInWindow(pixels, w, vProbeY, valleyCenterX - 60, valleyCenterX + 60);
                    Assert.True(vR - vL >= 30, $"expected wide valley at y={vProbeY}, span=[{vL}..{vR}]");
                    Assert.True(pixels[vProbeY * w + valleyCenterX].R >= 160,
                        $"discard={discardAfterStop}: valley center should stay bright, got R={pixels[vProbeY * w + valleyCenterX].R}");
                    Assert.True(pixels[vProbeY * w + (vL + 3)].R <= 80,
                        $"discard={discardAfterStop}: valley left flank should modulate green, got R={pixels[vProbeY * w + (vL + 3)].R}");
                    Assert.True(pixels[vProbeY * w + (vR - 3)].R <= 80,
                        $"discard={discardAfterStop}: valley right flank should modulate green, got R={pixels[vProbeY * w + (vR - 3)].R}");

                    int maxValleyStep = 0;
                    for (int y = valleyBot - 22; y <= valleyBot - 5; y++)
                    {
                        var (lx, rx) = RowSpanInWindow(pixels, w, y, valleyCenterX - 50, valleyCenterX + 50);
                        for (int x = lx + 5; x <= rx - 5; x++)
                        {
                            var here = pixels[y * w + x];
                            var right = pixels[y * w + (x + 1)];
                            var above = pixels[(y - 1) * w + x];
                            if (here.G >= 200 && right.G >= 200)
                                maxValleyStep = Math.Max(maxValleyStep, Math.Abs(here.R - right.R));
                            if (here.G >= 200 && above.G >= 200)
                                maxValleyStep = Math.Max(maxValleyStep, Math.Abs(here.R - above.R));
                        }
                    }
                    Assert.True(maxValleyStep <= 35,
                        $"discard={discardAfterStop}: sharp shading seam inside valley round join (max adjacent dR={maxValleyStep}).");
                }

                // 2) Stacked vertical turns (ViewWidthQn = 30, 64, 512, 1024): both the outer cap
                // and the inner rectangular stem plug must modulate horizontally from center to edges,
                // and DiscardAfterStop = false must never snap outer-rim pixels back to unmodulated white.
                foreach (float viewWidth in new[] { 30f, 64f, 512f, 1024f })
                {
                    foreach (bool discardAfterStop in new[] { true, false })
                    {
                        mod.DiscardAfterStop = discardAfterStop;
                        track.TrackProps.SpatialProps.ViewWidthQn = viewWidth;
                        var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                        var b = LitBounds(pixels, w, h, threshold: 40);

                        int valleyBot = b.MaxY;
                        var (vApexL, vApexR) = RowSpanInWindow(pixels, w, valleyBot - 1, b.MinX, b.MaxX);
                        int cx = (vApexL + vApexR) / 2;

                        // Outer cap rim (valleyBot - 3) must be green (low R), never snapped to white.
                        Assert.True(pixels[(valleyBot - 3) * w + cx].R <= 80,
                            $"vw={viewWidth}, discard={discardAfterStop}: valley cap rim should be green, got R={pixels[(valleyBot - 3) * w + cx].R}");

                        // Inner stem plug region (~1.25 radii above bottom) must be bright at the horizontal
                        // center and green on both left and right edges (not a vertical gradient!).
                        int stemY = valleyBot - 25;
                        var (sL, sR) = RowSpanInWindow(pixels, w, stemY, cx - 50, cx + 50);
                        int stemMid = (sL + sR) / 2;
                        Assert.True(sR - sL >= 28, $"vw={viewWidth}: expected full-width stem at y={stemY}");
                        Assert.True(pixels[stemY * w + stemMid].R >= 180,
                            $"vw={viewWidth}, discard={discardAfterStop}: stem plug center should stay bright, got R={pixels[stemY * w + stemMid].R}");
                        Assert.True(pixels[stemY * w + (sL + 3)].R <= 80,
                            $"vw={viewWidth}, discard={discardAfterStop}: stem plug left edge should modulate green, got R={pixels[stemY * w + (sL + 3)].R}");
                        Assert.True(pixels[stemY * w + (sR - 3)].R <= 80,
                            $"vw={viewWidth}, discard={discardAfterStop}: stem plug right edge should modulate green, got R={pixels[stemY * w + (sR - 3)].R}");
                    }
                }
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }

        [Fact]
        [Trait("Category", "Integration")]
        public void Hardware_round_join_preserves_signed_side_for_asymmetric_origin_modulation()
        {
            string contentRoot = EnsureContentRoot();
            Project.SetDrawHost(new FakeSongDrawHost());
            var previousNumTracks = TrackView.NumTracks;
            IntPtr hwnd = IntPtr.Zero;
            GraphicsDeviceService gds = null;
            ContentManager cm = null;
            try
            {
                var project = BuildZigzagSharpTurnProject();
                project.CreateTrackViews(2, eraseCurrent: true);
                var track = project.TrackViews[1];
                track.TrackProps.StyleProps.Type = NoteStyleType.Line;
                var lineStyle = track.TrackProps.StyleProps.GetLineStyle();
                lineStyle.LineWidth = 50;
                lineStyle.HlSize = 0;
                lineStyle.AddModEntry(selectItem: true, "TopGreen");
                var mod = lineStyle.SelectedModEntry;
                // Origin.y = 0: normPos.y == 0 (bottom / valley outer edge) stays white (R≈255),
                // normPos.y == 1 (top / peak outer edge) modulates to green (R≈0).
                mod.XOrigin = 0.5f;
                mod.YOrigin = 0f;
                mod.XOriginEnable = false;
                mod.YOriginEnable = true;
                mod.ColorDestEnable = true;
                mod.ColorDest = new Microsoft.Xna.Framework.Color(0, 255, 0, 255);
                mod.Start = 0;
                mod.Stop = 1;
                mod.FadeIn = 1;
                mod.FadeOut = 0;
                mod.Power = 1;
                mod.DiscardAfterStop = false;
                ApplyFlatWhiteMaterialAndLight(project, track);

                hwnd = CreateHostWindow();
                gds = GraphicsDeviceService.AddRef(hwnd, 64, 64);
                var svc = new ServiceContainer();
                svc.AddService<IGraphicsDeviceService>(gds);
                cm = new ContentManager(svc, contentRoot);

                NoteStyle.SetGraphicsDevice(gds.GraphicsDevice);
                NoteStyle.SInitAllStyles();
                NoteStyle.SetContent(cm);
                NoteStyle.SetProject(project);
                project.NormSongPos = 2880.0 / 6720.0;

                foreach (float viewWidth in new[] { 16f, 128f })
                {
                    track.TrackProps.SpatialProps.ViewWidthQn = viewWidth;
                    var pixels = RenderSquareAspectTrack(gds, project, track, true, out int w, out int h);
                    var b = LitBounds(pixels, w, h, threshold: 40);

                    // Peak outer rim (unique topmost feature at b.MinY) is the normPos.y==1 edge -> green.
                    int peakTop = b.MinY;
                    int plx = w, prx = -1;
                    for (int x = b.MinX; x <= b.MaxX; x++)
                    {
                        if (pixels[(peakTop + 1) * w + x].G < 40) continue;
                        plx = Math.Min(plx, x);
                        prx = Math.Max(prx, x);
                    }
                    int peakCx = (plx + prx) / 2;
                    var peakRim = pixels[(peakTop + 3) * w + peakCx];
                    Assert.True(peakRim.R <= 60 && peakRim.G >= 200,
                        $"vw={viewWidth}: peak outer rim (normPos.y=1) should be green, got ({peakRim.R},{peakRim.G},{peakRim.B})");

                    // Valley outer rim (unique bottommost feature at b.MaxY) is the normPos.y==0 edge -> white.
                    int valleyBot = b.MaxY;
                    int vlx = w, vrx = -1;
                    for (int x = b.MinX; x <= b.MaxX; x++)
                    {
                        if (pixels[(valleyBot - 1) * w + x].G < 40) continue;
                        vlx = Math.Min(vlx, x);
                        vrx = Math.Max(vrx, x);
                    }
                    int valleyCx = (vlx + vrx) / 2;
                    var valleyRim = pixels[(valleyBot - 3) * w + valleyCx];
                    Assert.True(valleyRim.R >= 200 && valleyRim.G >= 200 && valleyRim.B >= 200,
                        $"vw={viewWidth}: valley outer rim (normPos.y=0) should stay white, got ({valleyRim.R},{valleyRim.G},{valleyRim.B})");
                }
            }
            finally
            {
                NoteStyle.SetContent(null);
                NoteStyle.SetProject(null);
                NoteStyle.SetGraphicsDevice(null);
                cm?.Dispose();
                gds?.Release(disposing: true);
                if (hwnd != IntPtr.Zero)
                    DestroyWindow(hwnd);
                TrackView.NumTracks = previousNumTracks;
                Project.SetDrawHost(null);
            }
        }
    }
}
