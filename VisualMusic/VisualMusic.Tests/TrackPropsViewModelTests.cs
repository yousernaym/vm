using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Midi;
using VisualMusic.Controls;
using VisualMusic.Controls.Tabs;
using VisualMusic.Keyframes;
using VisualMusic.ViewModels;
using Xunit;
using XnaColor = Microsoft.Xna.Framework.Color;

namespace VisualMusic.Tests
{
    public class TrackPropsViewModelTests
    {
        static Song EmptySong(int trackCount)
        {
            var song = new Song
            {
                TicksPerBeat = 480,
                TempoEvents = new List<TempoEvent> { new TempoEvent(0, 120.0) },
                Tracks = new List<Track>(),
                SongLengthT = 480,
            };
            for (int i = 0; i < trackCount; i++)
                song.Tracks.Add(new Track { Length = 480 });
            return song;
        }

        /// <summary>
        /// Mirrors MainViewModel: several selected tracks bind to a detached merge clone, while
        /// ApplyAndRebuild mutates the live TrackProps.
        /// </summary>
        static TrackPropsViewModel MultiSelectVm(NoteStyleType firstType, NoteStyleType secondType,
            out TrackProps[] live)
        {
            var song = EmptySong(3);
            var t1 = new TrackView(1, 3, song);
            var t2 = new TrackView(2, 3, song);
            t1.TrackProps.StyleProps.Type = firstType;
            t2.TrackProps.StyleProps.Type = secondType;
            var selected = new[] { t1.TrackProps, t2.TrackProps };
            live = selected;

            var merged = t1.TrackProps.Clone();
            if (firstType != secondType)
                merged.StyleProps.Type = null;

            return new TrackPropsViewModel
            {
                SelectedTrackCount = 2,
                ApplyAndRebuild = fn => { foreach (var tp in selected) fn(tp); },
                MergedProps = merged,
            };
        }

        [Fact]
        public void StyleTypeIndex_multi_select_mixed_to_line_shows_line_controls()
        {
            var previousNumTracks = TrackView.NumTracks;
            try
            {
                var vm = MultiSelectVm(NoteStyleType.Default, NoteStyleType.Bar, out var live);
                Assert.False(vm.LineStyleVisible);
                Assert.False(vm.ModulationVisible);

                vm.StyleTypeIndex = (int)NoteStyleType.Line;

                Assert.Equal((int)NoteStyleType.Line, vm.StyleTypeIndex);
                Assert.True(vm.LineStyleVisible);
                Assert.True(vm.ModulationVisible);
                Assert.Equal(NoteStyleType.Line, live[0].StyleProps.Type);
                Assert.Equal(NoteStyleType.Line, live[1].StyleProps.Type);
            }
            finally
            {
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void StyleTypeIndex_multi_select_same_default_to_line_shows_line_controls()
        {
            var previousNumTracks = TrackView.NumTracks;
            try
            {
                var vm = MultiSelectVm(NoteStyleType.Default, NoteStyleType.Default, out var live);
                Assert.False(vm.LineStyleVisible);

                vm.StyleTypeIndex = (int)NoteStyleType.Line;

                Assert.True(vm.LineStyleVisible);
                Assert.True(vm.ModulationVisible);
                Assert.Equal(NoteStyleType.Line, live[0].StyleProps.Type);
                Assert.Equal(NoteStyleType.Line, live[1].StyleProps.Type);
            }
            finally
            {
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void StyleTypeIndex_single_select_to_line_shows_line_controls()
        {
            var previousNumTracks = TrackView.NumTracks;
            try
            {
                var song = EmptySong(2);
                var tv = new TrackView(1, 2, song);
                var vm = new TrackPropsViewModel
                {
                    SelectedTrackCount = 1,
                    ApplyAndRebuild = fn => fn(tv.TrackProps),
                    MergedProps = tv.TrackProps,
                };

                vm.StyleTypeIndex = (int)NoteStyleType.Line;

                Assert.Equal((int)NoteStyleType.Line, vm.StyleTypeIndex);
                Assert.True(vm.LineStyleVisible);
                Assert.True(vm.ModulationVisible);
                Assert.Equal(NoteStyleType.Line, tv.TrackProps.StyleProps.Type);
            }
            finally
            {
                TrackView.NumTracks = previousNumTracks;
            }
        }

        static Project TwoLineTracks(Action<NoteStyle_Line, NoteStyle_Line> configure)
        {
            var song = EmptySong(3);
            var project = new Project
            {
                Notes = song,
                TrackViews = new List<TrackView>(),
            };
            for (int i = 0; i < 3; i++)
                project.TrackViews.Add(new TrackView(i, 3, song));
            var a = project.TrackViews[1].TrackProps.StyleProps;
            var b = project.TrackViews[2].TrackProps.StyleProps;
            a.Type = NoteStyleType.Line;
            b.Type = NoteStyleType.Line;
            configure(a.GetLineStyle(), b.GetLineStyle());
            return project;
        }

        [Fact]
        public void Multi_select_line_tracks_blanks_controls_that_differ()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                var project = TwoLineTracks((a, b) =>
                {
                    a.LineWidth = 5;
                    b.LineWidth = 20;
                    a.Qn_gapThreshold = 3;
                    b.Qn_gapThreshold = 3;
                    a.Continuous = true;
                    b.Continuous = false;
                    a.LineType = LineType.Ribbon;
                    b.LineType = LineType.Standard;
                    a.HlType = LineHlType.Arrow;
                    b.HlType = LineHlType.Circle;
                    a.HlSize = 20;
                    b.HlSize = 20;
                    a.HlMovementPow = 1;
                    b.HlMovementPow = 2;
                    a.MovingHl = false;
                    b.MovingHl = true;
                    a.ShrinkingHl = false;
                    b.ShrinkingHl = false;
                    a.HlBorder = true;
                    b.HlBorder = false;
                });

                var vm = new TrackPropsViewModel
                {
                    SelectedTrackCount = 2,
                    MergedProps = project.MergeTrackProps(new[] { 1, 2 }),
                };

                Assert.True(vm.LineStyleVisible);
                Assert.Null(vm.LineWidth);
                Assert.Equal(3, vm.QnGapThreshold);
                Assert.Null(vm.Continuous);
                Assert.Equal(-1, vm.LineTypeIndex);
                Assert.Equal(-1, vm.LineHlTypeIndex);
                Assert.Equal(20, vm.HlSize);
                Assert.Null(vm.HlMovementPow);
                Assert.Null(vm.MovingHl);
                Assert.False(vm.ShrinkingHl);
                Assert.Null(vm.HlBorder);

                // Live tracks must keep their own values.
                Assert.Equal(5f, project.TrackViews[1].TrackProps.StyleProps.GetLineStyle().LineWidth);
                Assert.Equal(20f, project.TrackViews[2].TrackProps.StyleProps.GetLineStyle().LineWidth);
                Assert.Equal(LineType.Ribbon, project.TrackViews[1].TrackProps.StyleProps.GetLineStyle().LineType);
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void Multi_select_line_tracks_keeps_matching_line_type()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                var project = TwoLineTracks((a, b) =>
                {
                    a.LineType = LineType.Ribbon;
                    b.LineType = LineType.Ribbon;
                    a.LineWidth = 8;
                    b.LineWidth = 8;
                });

                var vm = new TrackPropsViewModel
                {
                    SelectedTrackCount = 2,
                    MergedProps = project.MergeTrackProps(new[] { 1, 2 }),
                };

                Assert.True(vm.LineStyleVisible);
                Assert.Equal((int)LineType.Ribbon, vm.LineTypeIndex);
                Assert.Equal(8, vm.LineWidth);
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void TextureThumbnailScaling_follows_point_sampling()
        {
            var previousNumTracks = TrackView.NumTracks;
            try
            {
                var song = EmptySong(2);
                var tv = new TrackView(1, 2, song);
                var vm = new TrackPropsViewModel
                {
                    SelectedTrackCount = 1,
                    ApplyToSelected = fn => fn(tv.TrackProps),
                    MergedProps = tv.TrackProps,
                };

                Assert.False(vm.PointSmp);
                Assert.Equal(BitmapScalingMode.Linear, vm.TextureThumbnailScaling);

                vm.PointSmp = true;
                Assert.True(tv.TrackProps.MaterialProps.TexProps.PointSmp);
                Assert.Equal(BitmapScalingMode.NearestNeighbor, vm.TextureThumbnailScaling);

                vm.PointSmp = false;
                Assert.Equal(BitmapScalingMode.Linear, vm.TextureThumbnailScaling);
            }
            finally
            {
                TrackView.NumTracks = previousNumTracks;
            }
        }

        static void RunSta(Action body)
        {
            var prevProject = KeyframeService.Project;
            var prevTrackIds = KeyframeService.SelectedTrackIds;
            var prevUndo = KeyframeService.RequestUndoSnapshot;
            KeyframeService.Project = null;
            KeyframeService.SelectedTrackIds = Array.Empty<int>();
            KeyframeService.RequestUndoSnapshot = null;
            try
            {
                Exception caught = null;
                var thread = new Thread(() =>
                {
                    try { body(); }
                    catch (Exception ex) { caught = ex; }
                    finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (caught != null)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught).Throw();
            }
            finally
            {
                KeyframeService.Project = prevProject;
                KeyframeService.SelectedTrackIds = prevTrackIds;
                KeyframeService.RequestUndoSnapshot = prevUndo;
            }
        }

        static Window HostInHiddenWindow(FrameworkElement content)
        {
            var win = new Window
            {
                Content = content,
                Width = 300,
                Height = 800,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Left = -10000,
                Top = -10000,
            };
            win.Show();
            FlushDispatcher();
            return win;
        }

        static void FlushDispatcher()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                new DispatcherOperationCallback(_ => { frame.Continue = false; return null; }), null);
            Dispatcher.PushFrame(frame);
        }

        static IEnumerable<T> FindLogicalChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent))
            {
                if (child is DependencyObject dep)
                {
                    if (dep is T match) yield return match;
                    foreach (var sub in FindLogicalChildren<T>(dep))
                        yield return sub;
                }
            }
        }

        static void ClickCheckBox(CheckBox cb)
        {
            var onClick = typeof(CheckBox).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            onClick.Invoke(cb, null);
            FlushDispatcher();
        }

        static Project ProjectWithTracks(int count)
        {
            var song = EmptySong(count);
            var project = new Project
            {
                Notes = song,
                TrackViews = new List<TrackView>(),
            };
            for (int i = 0; i < count; i++)
            {
                var tv = new TrackView(i, count, song);
                if (i > 0) tv.TrackProps.GlobalProps = project.TrackViews[0].TrackProps;
                project.TrackViews.Add(tv);
            }
            return project;
        }

        static (TrackPropsViewModel Vm, Action<int[]> Select) CreateWiredVm(Project project)
        {
            var selected = new List<int>();
            var vm = new TrackPropsViewModel();
            vm.ApplyToSelected = fn =>
            {
                foreach (var i in selected)
                    fn(project.TrackViews[i].TrackProps);
            };
            vm.ApplyAndRebuild = fn =>
            {
                foreach (var i in selected)
                    fn(project.TrackViews[i].TrackProps);
            };
            vm.SelectModEntry = idx =>
            {
                foreach (var i in selected)
                {
                    var ns = project.TrackViews[i].TrackProps.ActiveNoteStyle;
                    if (ns != null) ns.SelectedModEntryIndex = idx;
                }
                vm.SelectedTrackCount = selected.Count;
                vm.MergedProps = project.MergeTrackProps(selected);
            };
            void Select(int[] indices)
            {
                selected = indices.ToList();
                vm.SelectedTrackCount = selected.Count;
                vm.MergedProps = project.MergeTrackProps(selected);
                FlushDispatcher();
            }
            return (vm, Select);
        }

        [Fact]
        public void ModEntryCombo_selects_entry_when_switching_between_tracks_with_mod_entries()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                RunSta(() =>
                {
                    var project = ProjectWithTracks(4);
                    var t1Style = project.TrackViews[1].TrackProps.StyleProps;
                    var t2Style = project.TrackViews[2].TrackProps.StyleProps;
                    var t3Style = project.TrackViews[3].TrackProps.StyleProps;
                    t1Style.Type = NoteStyleType.Line;
                    t2Style.Type = NoteStyleType.Line;
                    t3Style.Type = NoteStyleType.Line;
                    t1Style.GetLineStyle().AddModEntry(true);
                    t1Style.GetBarStyle().AddModEntry(true);
                    t2Style.GetLineStyle().AddModEntry(true);

                    var (vm, select) = CreateWiredVm(project);
                    var tab = new StyleTab { DataContext = vm };
                    var win = HostInHiddenWindow(tab);
                    try
                    {
                        var combo = (ComboBox)tab.FindName("modEntryCombo");

                        // Single select Track 1
                        select(new[] { 1 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectionBoxItem);

                        // Switch to Track 2 (also has a mod entry at index 0)
                        select(new[] { 2 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t2Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);
                        Assert.Same(t2Style.GetLineStyle().SelectedModEntry, combo.SelectionBoxItem);

                        // Switch back to Track 1
                        select(new[] { 1 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectionBoxItem);

                        // Switch to multi-select (1, 2) from Track 1
                        select(new[] { 1, 2 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.NotNull(combo.SelectedItem);
                        Assert.Same(combo.Items[0], combo.SelectedItem);
                        Assert.Same(combo.Items[0], combo.SelectionBoxItem);

                        // Switch from multi-select back to Track 2
                        select(new[] { 2 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t2Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);

                        // Switch through Track 3 (0 mod entries) and back to Track 1
                        select(new[] { 3 });
                        Assert.Equal(-1, combo.SelectedIndex);
                        Assert.Null(combo.SelectedItem);
                        select(new[] { 1 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);

                        // Switch Note style from Line to Bar when both have a mod entry at index 0
                        vm.StyleTypeIndex = (int)NoteStyleType.Bar;
                        FlushDispatcher();
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetBarStyle().SelectedModEntry, combo.SelectedItem);
                        vm.StyleTypeIndex = (int)NoteStyleType.Line;
                        FlushDispatcher();
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);

                        // Add a second mod entry to both tracks, set mixed selection, then pick via dropdown
                        t1Style.GetLineStyle().AddModEntry(true);
                        t1Style.GetLineStyle().SelectedModEntryIndex = 0;
                        t2Style.GetLineStyle().AddModEntry(true);
                        t2Style.GetLineStyle().SelectedModEntryIndex = 1;
                        select(new[] { 1, 2 });
                        Assert.Equal(-1, combo.SelectedIndex);
                        Assert.Null(combo.SelectedItem);

                        combo.IsDropDownOpen = true;
                        ((ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(1)).IsSelected = true;
                        combo.IsDropDownOpen = false;
                        FlushDispatcher();
                        Assert.Equal(1, combo.SelectedIndex);
                        Assert.Same(combo.Items[1], combo.SelectedItem);
                        Assert.Same(combo.Items[1], combo.SelectionBoxItem);
                        Assert.Equal(1, t1Style.GetLineStyle().SelectedModEntryIndex);
                        Assert.Equal(1, t2Style.GetLineStyle().SelectedModEntryIndex);

                        // Switch from entry 1 to entry 0 while multi-selected
                        combo.IsDropDownOpen = true;
                        ((ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(0)).IsSelected = true;
                        combo.IsDropDownOpen = false;
                        FlushDispatcher();
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(combo.Items[0], combo.SelectedItem);
                        Assert.Same(combo.Items[0], combo.SelectionBoxItem);
                        Assert.Equal(0, t1Style.GetLineStyle().SelectedModEntryIndex);
                        Assert.Equal(0, t2Style.GetLineStyle().SelectedModEntryIndex);

                        // Delete entry 0 on Track 1 (remaining entry becomes index 0)
                        select(new[] { 1 });
                        t1Style.GetLineStyle().DeleteModEntry();
                        select(new[] { 1 });
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(t1Style.GetLineStyle().SelectedModEntry, combo.SelectedItem);
                    }
                    finally
                    {
                        win.Close();
                        FlushDispatcher();
                    }
                });
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void Multi_select_modulation_checkboxes_and_controls_update_ui_and_live_tracks()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                RunSta(() =>
                {
                    var project = ProjectWithTracks(3);
                    var t1Line = project.TrackViews[1].TrackProps.StyleProps.GetLineStyle();
                    var t2Line = project.TrackViews[2].TrackProps.StyleProps.GetLineStyle();
                    project.TrackViews[1].TrackProps.StyleProps.Type = NoteStyleType.Line;
                    project.TrackViews[2].TrackProps.StyleProps.Type = NoteStyleType.Line;
                    t1Line.AddModEntry(true);
                    t2Line.AddModEntry(true);

                    // Make ColorDestEnable mixed across the two tracks
                    t1Line.SelectedModEntry.ColorDestEnable = true;
                    t2Line.SelectedModEntry.ColorDestEnable = false;

                    var (vm, select) = CreateWiredVm(project);
                    var tab = new StyleTab { DataContext = vm };
                    var win = HostInHiddenWindow(tab);
                    try
                    {
                        select(new[] { 1, 2 });
                        var checkboxes = FindLogicalChildren<CheckBox>(tab)
                            .ToDictionary(c => Keyframing.GetPropertyId(c));

                        // ModSquareAspect: initially false on both → click toggles true → click toggles false
                        var sqCb = checkboxes["ModSquareAspect"];
                        Assert.False(sqCb.IsChecked);
                        ClickCheckBox(sqCb);
                        Assert.True(sqCb.IsChecked);
                        Assert.True(vm.ModSquareAspect);
                        Assert.True(t1Line.SelectedModEntry.SquareAspect);
                        Assert.True(t2Line.SelectedModEntry.SquareAspect);
                        ClickCheckBox(sqCb);
                        Assert.False(sqCb.IsChecked);
                        Assert.False(vm.ModSquareAspect);
                        Assert.False(t1Line.SelectedModEntry.SquareAspect);
                        Assert.False(t2Line.SelectedModEntry.SquareAspect);

                        // ModXOriginEnable: initially true on both → updates dependent ModXOriginEnabled & ModCombineEnabled
                        var xCb = checkboxes["ModXOriginEnable"];
                        Assert.True(xCb.IsChecked);
                        Assert.True(vm.ModXOriginEnabled);
                        Assert.True(vm.ModCombineEnabled);
                        ClickCheckBox(xCb);
                        Assert.False(xCb.IsChecked);
                        Assert.False(vm.ModXOriginEnabled);
                        Assert.False(vm.ModCombineEnabled);
                        Assert.False(t1Line.SelectedModEntry.XOriginEnable);
                        Assert.False(t2Line.SelectedModEntry.XOriginEnable);
                        ClickCheckBox(xCb);
                        Assert.True(xCb.IsChecked);
                        Assert.True(vm.ModXOriginEnabled);
                        Assert.True(vm.ModCombineEnabled);
                        Assert.True(t1Line.SelectedModEntry.XOriginEnable);
                        Assert.True(t2Line.SelectedModEntry.XOriginEnable);

                        // ModYOriginEnable: initially true on both → click toggles false → click toggles true
                        var yCb = checkboxes["ModYOriginEnable"];
                        Assert.True(yCb.IsChecked);
                        ClickCheckBox(yCb);
                        Assert.False(yCb.IsChecked);
                        Assert.False(vm.ModYOriginEnabled);
                        Assert.False(vm.ModCombineEnabled);
                        ClickCheckBox(yCb);
                        Assert.True(yCb.IsChecked);
                        Assert.True(vm.ModYOriginEnabled);
                        Assert.True(vm.ModCombineEnabled);

                        // ModColorDestEnable: initially mixed (null) → 1st click sets false, 2nd sets true
                        var colorCb = checkboxes["ModColorDestEnable"];
                        Assert.Null(colorCb.IsChecked);
                        ClickCheckBox(colorCb);
                        Assert.False(colorCb.IsChecked);
                        Assert.False(t1Line.SelectedModEntry.ColorDestEnable);
                        Assert.False(t2Line.SelectedModEntry.ColorDestEnable);
                        ClickCheckBox(colorCb);
                        Assert.True(colorCb.IsChecked);
                        Assert.True(t1Line.SelectedModEntry.ColorDestEnable);
                        Assert.True(t2Line.SelectedModEntry.ColorDestEnable);

                        // Remaining modulation checkboxes: ModAngleDestEnable, ModDiscardAfterStop, ModInvert
                        var angleCb = checkboxes["ModAngleDestEnable"];
                        Assert.True(angleCb.IsChecked);
                        ClickCheckBox(angleCb);
                        Assert.False(angleCb.IsChecked);
                        Assert.False(t1Line.SelectedModEntry.AngleDestEnable);
                        Assert.False(t2Line.SelectedModEntry.AngleDestEnable);

                        var discardCb = checkboxes["ModDiscardAfterStop"];
                        Assert.True(discardCb.IsChecked);
                        ClickCheckBox(discardCb);
                        Assert.False(discardCb.IsChecked);
                        Assert.False(t1Line.SelectedModEntry.DiscardAfterStop);
                        Assert.False(t2Line.SelectedModEntry.DiscardAfterStop);

                        var invertCb = checkboxes["ModInvert"];
                        Assert.False(invertCb.IsChecked);
                        ClickCheckBox(invertCb);
                        Assert.True(invertCb.IsChecked);
                        Assert.True(t1Line.SelectedModEntry.Invert);
                        Assert.True(t2Line.SelectedModEntry.Invert);

                        // Non-modulation checkbox (Continuous), combo (ModCombineIndex), slider (ModXOrigin), color (ModColorDest)
                        var contCb = checkboxes["Continuous"];
                        Assert.True(contCb.IsChecked);
                        ClickCheckBox(contCb);
                        Assert.False(contCb.IsChecked);
                        Assert.False(t1Line.Continuous);
                        Assert.False(t2Line.Continuous);

                        var combineCombo = FindLogicalChildren<ComboBox>(tab)
                            .First(c => Keyframing.GetPropertyId(c) == "ModCombineIndex");
                        combineCombo.SelectedIndex = 2;
                        FlushDispatcher();
                        Assert.Equal(2, combineCombo.SelectedIndex);
                        Assert.Equal(2, t1Line.SelectedModEntry.CombineXY);
                        Assert.Equal(2, t2Line.SelectedModEntry.CombineXY);

                        var modXSlider = FindLogicalChildren<TbSliderWpf>(tab)
                            .First(s => Keyframing.GetPropertyId(s) == "ModXOrigin");
                        modXSlider.Value = 0.25;
                        FlushDispatcher();
                        Assert.Equal(0.25, modXSlider.Value);
                        Assert.Equal(0.25f, t1Line.SelectedModEntry.XOrigin);
                        Assert.Equal(0.25f, t2Line.SelectedModEntry.XOrigin);

                        var modColorBtn = FindLogicalChildren<HueSatButtonWpf>(tab)
                            .First(b => Keyframing.GetPropertyId(b) == "ModColorDest");
                        modColorBtn.SelectedXnaColor = XnaColor.Red;
                        FlushDispatcher();
                        Assert.Equal(XnaColor.Red, modColorBtn.SelectedXnaColor);
                        Assert.Equal(XnaColor.Red, t1Line.SelectedModEntry.ColorDest);
                        Assert.Equal(XnaColor.Red, t2Line.SelectedModEntry.ColorDest);
                    }
                    finally
                    {
                        win.Close();
                        FlushDispatcher();
                    }
                });
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void Multi_select_three_tracks_with_mismatched_mod_entry_counts_does_not_throw()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                var project = ProjectWithTracks(4);
                for (int i = 1; i <= 3; i++)
                    project.TrackViews[i].TrackProps.StyleProps.Type = NoteStyleType.Bar;

                project.TrackViews[1].TrackProps.StyleProps.GetBarStyle().AddModEntry(true);
                project.TrackViews[2].TrackProps.StyleProps.GetBarStyle().AddModEntry(true);
                project.TrackViews[2].TrackProps.StyleProps.GetBarStyle().AddModEntry(false); // 2 entries, SelectedModEntryIndex = 0
                project.TrackViews[3].TrackProps.StyleProps.GetBarStyle().AddModEntry(true);

                var merged = project.MergeTrackProps(new[] { 1, 2, 3 });
                var vm = new TrackPropsViewModel
                {
                    SelectedTrackCount = 3,
                    MergedProps = merged,
                };

                Assert.True(vm.ModulationVisible);
                Assert.False(vm.ModEntryComboEnabled);
                Assert.Null(vm.ModEntries);
                Assert.Equal(-1, vm.ModEntryIndex);
                Assert.False(vm.ModEntryDetailsVisible);
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void Multi_select_style_type_switch_shows_merged_inactive_style_and_mod_entries()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                RunSta(() =>
                {
                    var project = ProjectWithTracks(3);
                    var t1Style = project.TrackViews[1].TrackProps.StyleProps;
                    var t2Style = project.TrackViews[2].TrackProps.StyleProps;
                    // Both start as Default, so neither Bar nor Line is active when initially merged.
                    t1Style.Type = NoteStyleType.Default;
                    t2Style.Type = NoteStyleType.Default;

                    t1Style.GetLineStyle().LineWidth = 5;
                    t1Style.GetLineStyle().Continuous = true;
                    t1Style.GetLineStyle().AddModEntry(true);
                    t1Style.GetLineStyle().AddModEntry(false); // 2 entries, selected index 0

                    t2Style.GetLineStyle().LineWidth = 30;
                    t2Style.GetLineStyle().Continuous = false;
                    // 0 Line mod entries on track 2

                    t1Style.GetBarStyle().AddModEntry(true);
                    t1Style.GetBarStyle().SelectedModEntry.SquareAspect = true;
                    t2Style.GetBarStyle().AddModEntry(true);
                    t2Style.GetBarStyle().SelectedModEntry.SquareAspect = false;

                    var (vm, select) = CreateWiredVm(project);
                    var tab = new StyleTab { DataContext = vm };
                    var win = HostInHiddenWindow(tab);
                    try
                    {
                        var combo = (ComboBox)tab.FindName("modEntryCombo");
                        var sqCb = FindLogicalChildren<CheckBox>(tab)
                            .First(c => Keyframing.GetPropertyId(c) == "ModSquareAspect");
                        select(new[] { 1, 2 });

                        // Switching Default -> Line must reveal merged Line props and disabled mod combo (2 vs 0 entries).
                        vm.StyleTypeIndex = (int)NoteStyleType.Line;
                        FlushDispatcher();
                        Assert.True(vm.LineStyleVisible);
                        Assert.Null(vm.LineWidth);
                        Assert.Null(vm.Continuous);
                        Assert.True(vm.ModulationVisible);
                        Assert.False(vm.ModEntryComboEnabled);
                        Assert.False(combo.IsEnabled);
                        Assert.Null(vm.ModEntries);
                        Assert.Equal(-1, combo.SelectedIndex);
                        Assert.False(vm.ModEntryDetailsVisible);

                        // Switching Line -> Bar must reveal merged Bar mod entry (1 vs 1 entry, mixed SquareAspect).
                        vm.StyleTypeIndex = (int)NoteStyleType.Bar;
                        FlushDispatcher();
                        Assert.False(vm.LineStyleVisible);
                        Assert.True(vm.ModulationVisible);
                        Assert.True(vm.ModEntryComboEnabled);
                        Assert.True(combo.IsEnabled);
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(combo.Items[0], combo.SelectedItem);
                        Assert.True(vm.ModEntryDetailsVisible);
                        Assert.Null(sqCb.IsChecked);
                    }
                    finally
                    {
                        win.Close();
                        FlushDispatcher();
                    }
                });
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void MergeTrackProps_out_of_bounds_selected_mod_entry_index_does_not_throw()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                var project = ProjectWithTracks(3);
                for (int i = 1; i <= 2; i++)
                {
                    project.TrackViews[i].TrackProps.StyleProps.Type = NoteStyleType.Bar;
                    project.TrackViews[i].TrackProps.StyleProps.GetBarStyle().SelectedModEntryIndex = 2;
                }

                var merged = project.MergeTrackProps(new[] { 1, 2 });
                Assert.NotNull(merged);
                Assert.Null(merged.StyleProps.GetBarStyle().SelectedModEntry);
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void UpdateLiveMergedProps_skips_mod_entries_refresh_unless_structure_changes()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                RunSta(() =>
                {
                    var project = ProjectWithTracks(3);
                    var t1Style = project.TrackViews[1].TrackProps.StyleProps;
                    var t2Style = project.TrackViews[2].TrackProps.StyleProps;
                    t1Style.Type = NoteStyleType.Line;
                    t2Style.Type = NoteStyleType.Line;
                    t1Style.GetLineStyle().AddModEntry(true);
                    t2Style.GetLineStyle().AddModEntry(true);
                    t1Style.GetBarStyle().AddModEntry(true);
                    t2Style.GetBarStyle().AddModEntry(true);

                    var (vm, select) = CreateWiredVm(project);
                    var tab = new StyleTab { DataContext = vm };
                    var win = HostInHiddenWindow(tab);
                    try
                    {
                        var combo = (ComboBox)tab.FindName("modEntryCombo");
                        select(new[] { 1, 2 });
                        var initialItemsSource = combo.ItemsSource;
                        var initialSelectedItem = combo.SelectedItem;

                        var raised = new List<string>();
                        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

                        // Value-only keyframe update on multi-select: sliders update, combo is not torn down.
                        t1Style.GetLineStyle().SelectedModEntry.XOrigin = 0.25f;
                        t2Style.GetLineStyle().SelectedModEntry.XOrigin = 0.25f;
                        vm.UpdateLiveMergedProps(project.MergeTrackProps(new[] { 1, 2 }));
                        FlushDispatcher();

                        Assert.Equal(0.25, vm.ModXOrigin);
                        Assert.DoesNotContain(nameof(TrackPropsViewModel.ModEntries), raised);
                        Assert.DoesNotContain(nameof(TrackPropsViewModel.ModEntryIndex), raised);
                        Assert.Same(initialItemsSource, combo.ItemsSource);
                        Assert.Same(initialSelectedItem, combo.SelectedItem);

                        // StyleTypeIndex keyframe switches Line -> Bar: mod combo must refresh cleanly.
                        raised.Clear();
                        t1Style.Type = NoteStyleType.Bar;
                        t2Style.Type = NoteStyleType.Bar;
                        vm.UpdateLiveMergedProps(project.MergeTrackProps(new[] { 1, 2 }));
                        FlushDispatcher();

                        Assert.Contains(nameof(TrackPropsViewModel.ModEntries), raised);
                        Assert.Contains(nameof(TrackPropsViewModel.ModEntryIndex), raised);
                        Assert.Equal(0, combo.SelectedIndex);
                        Assert.Same(combo.Items[0], combo.SelectedItem);
                        Assert.Same(combo.Items[0], combo.SelectionBoxItem);
                    }
                    finally
                    {
                        win.Close();
                        FlushDispatcher();
                    }
                });
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }

        [Fact]
        public void New_modulation_defaults_fade_in_to_1_and_enables_angle()
        {
            var previousNumTracks = TrackView.NumTracks;
            Project.SetDrawHost(new FakeSongDrawHost());
            try
            {
                var project = ProjectWithTracks(2);
                var barStyle = project.TrackViews[1].TrackProps.StyleProps.GetBarStyle();
                barStyle.AddModEntry(true);

                var entry = barStyle.SelectedModEntry;
                Assert.NotNull(entry);
                Assert.Equal(1f, entry.FadeIn);
                Assert.True(entry.AngleDestEnable);
            }
            finally
            {
                Project.SetDrawHost(null);
                TrackView.NumTracks = previousNumTracks;
            }
        }
    }
}
