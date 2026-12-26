using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Classic54Tests
{
    public sealed class Classic55Beta10MediaTests
    {
        [Theory]
        [InlineData(Keys.Control | Keys.Shift | Keys.F)]
        [InlineData(Keys.Control | Keys.Alt | Keys.F)]
        [InlineData(Keys.Control | Keys.F)]
        public void NativeShortcutCaptureRoundTripsControlModifier(Keys keys)
        {
            var parser = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Logic.UiUtil").GetMethod("GetKeys", BindingFlags.Public | BindingFlags.Static);
            Assert.Equal(keys, (Keys)parser.Invoke(null, new object[] { new KeysConverter().ConvertToString(keys) }));
        }

        [Theory]
        [InlineData("10:00:00:12", "25 fps", 30, 36000480)]
        [InlineData("01:00:00;15", "29.97 fps", 25, 3600501)]
        [InlineData("00:00:10:12", "", 24, 10500)]
        [InlineData("00:00:10:12", "", 0, 10480)]
        public void EmbeddedTimeCodeUsesVideoRateAndFallback(string label, string rate, double fallback, long milliseconds)
        {
            var parsed = FfmpegMediaInfo.ParseStartTimeCode("Stream #0:0: Video: h264, " + rate + "\n    timecode : " + label + "\n", fallback);
            Assert.NotNull(parsed); Assert.Equal(label, parsed.Text); Assert.Equal(milliseconds, (long)parsed.Offset.TotalMilliseconds);
        }

        [Theory]
        [InlineData("timecode : 10:61:00:00")]
        [InlineData("timecode : 10:00:60:00")]
        [InlineData("timecode : 10:00:00:25")]
        [InlineData("timecode : nonsense")]
        [InlineData("Duration: 00:00:01.00, start: 10.0")]
        public void InvalidMetadataDoesNotBecomeAnOffset(string log)
        { Assert.Null(FfmpegMediaInfo.ParseStartTimeCode(log, 25)); }

        [Fact]
        public void RealMovTimeCodeFillsOffsetWithoutApplyingOrSavingIt()
        {
            var folder = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta10-tc-" + Guid.NewGuid().ToString("N"))).FullName;
            var oldOffset = Configuration.Settings.General.CurrentVideoOffsetInMs;
            try
            {
                var file = Path.Combine(folder, "time code.mov");
                using (var process = Process.Start(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation,
                    "-hide_banner -loglevel error -y -f lavfi -i color=c=red:s=160x90:r=25:d=1 -c:v mpeg2video -timecode 10:00:00:12 \"" + file + "\"") {UseShellExecute=false,CreateNoWindow=true}))
                { process.WaitForExit(); Assert.Equal(0, process.ExitCode); }
                Assert.Equal(36000480L, (long)FfmpegMediaInfo.TryGetStartTimeCode(file, 30).Offset.TotalMilliseconds);
                using (var dialog = new SetVideoOffset(file))
                {
                    dialog.Show();
                    var button = (Button)dialog.Controls.Find("buttonOffsetFromVideo", true).Single();
                    var end = DateTime.UtcNow.AddSeconds(12);
                    while (!button.Enabled && DateTime.UtcNow < end) { Application.DoEvents(); Thread.Sleep(20); }
                    Assert.True(button.Enabled, "embedded code button should enable after the probe");
                    button.PerformClick();
                    Assert.Equal(36000480.0, dialog.VideoOffset.TotalMilliseconds);
                    Assert.Equal(oldOffset, Configuration.Settings.General.CurrentVideoOffsetInMs);
                    dialog.Close();
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        [Fact]
        public void VisualSyncStepButtonsRespectEachVideoBoundary()
        {
            using var owner = new Form();
            using var form = new VisualSync(owner);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(VisualSync).GetField("_inputSubtitle", flags).SetValue(form, new Subtitle());
            foreach (var side in new[] { "Start", "End" })
            {
                var player = new PendingPlayer { Seconds = 10, CurrentPosition = 9.8 };
                var control = typeof(VisualSync).GetField("MediaPlayer" + side, flags).GetValue(form);
                control.GetType().GetProperty("VideoPlayer").SetValue(control, player);
                typeof(VisualSync).GetMethod("Button" + side + "HalfASecondBackClick", flags).Invoke(form, new object[] { null, EventArgs.Empty });
                Assert.Equal(10.0, player.CurrentPosition);
                player.CurrentPosition = 0.2;
                typeof(VisualSync).GetMethod("Button" + (side == "Start" ? side : "") + "ThreeSecondsBackClick", flags).Invoke(form, new object[] { null, EventArgs.Empty });
                Assert.Equal(0.0, player.CurrentPosition);
            }
        }

        private sealed class PendingPlayer : VideoPlayer
        {
            public double Seconds;
            public override string PlayerName => "Pending fixture";
            public override double Duration => Seconds;
            public override int Volume {get;set;}
            public override double CurrentPosition {get;set;}
            public override bool IsPaused => true;
            public override bool IsPlaying => false;
            public override event EventHandler OnVideoLoaded {add{} remove{}}
            public override event EventHandler OnVideoEnded {add{} remove{}}
            public override void Play(){} public override void Pause(){} public override void Stop(){}
            public override void Initialize(Control owner, string file, EventHandler loaded, EventHandler ended){}
            public override void DisposeVideoPlayer(){}
        }

        [Fact]
        public void OnlineLoadingClosesOnReadinessAndCancelsOnlyTheCurrentStream()
        {
            var player = new PendingPlayer(); var current = true; var cancelled = 0;
            using (var dialog = new ClassicOnlineVideoWait(() => player, () => current, () => cancelled++, () => {}))
            {
                dialog.Show(); dialog.RefreshReadiness(); Assert.True(dialog.Visible);
                player.Seconds = 12; dialog.RefreshReadiness(); Assert.False(dialog.Visible); Assert.Equal(0, cancelled);
            }
            player.Seconds = 0;
            using (var dialog = new ClassicOnlineVideoWait(() => player, () => current, () => cancelled++, () => {}))
            { dialog.Show(); dialog.Close(); Assert.Equal(1, cancelled); }
            using (var dialog = new ClassicOnlineVideoWait(() => player, () => current, () => cancelled++, () => {}))
            { dialog.Show(); current=false; dialog.RefreshReadiness(); Assert.False(dialog.Visible); Assert.Equal(1, cancelled); }
        }

        [Fact]
        public void OnlineLoadingTimeoutReportsAndDoesNotCancelPlayback()
        {
            var timeout=0; var cancel=0; var player=new PendingPlayer();
            using(var dialog=new ClassicOnlineVideoWait(()=>player,()=>true,()=>cancel++,()=>timeout++,0))
            { dialog.Show(); dialog.RefreshReadiness(); Assert.False(dialog.Visible); Assert.Equal(1,timeout); Assert.Equal(0,cancel); }
        }

        private static readonly System.Collections.Generic.List<string> FlipCommands=new System.Collections.Generic.List<string>();
        private static int CaptureMpvCommand(IntPtr handle, IntPtr argv)
        {
            var args=new System.Collections.Generic.List<string>();
            for(var i=0;;i++)
            {
                var arg=System.Runtime.InteropServices.Marshal.ReadIntPtr(argv,i*IntPtr.Size);
                if(arg==IntPtr.Zero)break;
                args.Add(System.Runtime.InteropServices.Marshal.PtrToStringAnsi(arg));
            }
            FlipCommands.Add(string.Join(" ",args)); return 0;
        }

        [Fact]
        public void FlipCyclesUseOnlyTheLabeledFilterAndNeverTouchSubtitleRendering()
        {
            var player=new LibMpvDynamic(); var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var command=typeof(LibMpvDynamic).GetField("_mpvCommand",flags);
            var callback=Delegate.CreateDelegate(command.FieldType,typeof(Classic55Beta10MediaTests).GetMethod("CaptureMpvCommand",BindingFlags.Static|BindingFlags.NonPublic));
            command.SetValue(player,callback);
            typeof(LibMpvDynamic).GetField("_initialized",flags).SetValue(player,true);
            typeof(LibMpvDynamic).GetField("_mpvHandle",flags).SetValue(player,new IntPtr(1));
            var previous=LibMpvDynamic.SessionVideoFlip; FlipCommands.Clear();
            try
            {
                foreach(var mode in new[]{VideoFlipMode.Horizontal,VideoFlipMode.Vertical,VideoFlipMode.HorizontalAndVertical,VideoFlipMode.None})
                { LibMpvDynamic.SessionVideoFlip=mode; Assert.True(player.ApplyVideoFlip()); Assert.True(player.ApplyVideoFlip()); }
                Assert.Equal(new[]{"vf add @se_flip:hflip","vf remove @se_flip","vf add @se_flip:vflip","vf remove @se_flip","vf add @se_flip:lavfi=[hflip,vflip]","vf remove @se_flip"},FlipCommands.ToArray());
            }
            finally { typeof(LibMpvDynamic).GetField("_mpvHandle",flags).SetValue(player,IntPtr.Zero); player.Dispose(); LibMpvDynamic.SessionVideoFlip=previous; }
        }

        [Fact]
        public void MpvCenterChannelUsesAnIndependentLabeledFilter()
        {
            using (var player = new LibMpvDynamic())
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(LibMpvDynamic);
                var command = type.GetField("_mpvCommand", flags);
                command.SetValue(player, Delegate.CreateDelegate(command.FieldType,
                    GetType().GetMethod(nameof(CaptureMpvCommand), BindingFlags.Static | BindingFlags.NonPublic)));
                type.GetField("_initialized", flags).SetValue(player, true);
                var handle = type.GetField("_mpvHandle", flags);
                handle.SetValue(player, new IntPtr(1));
                FlipCommands.Clear();
                try
                {
                    Assert.True(player.SetFrontCenterOnly(true));
                    Assert.True(player.SetFrontCenterOnly(true));
                    Assert.True(player.SetFrontCenterOnly(false));
                    Assert.Equal(new[] { "af add @se_fc:lavfi=[pan=mono|c0=FC]", "af remove @se_fc" }, FlipCommands.ToArray());
                }
                finally { handle.SetValue(player, IntPtr.Zero); }
            }
        }

        [Fact]
        public void FlipControlsAreOptInAndPersistShortcutWithoutPersistingFlipState()
        {
            var path=Path.Combine(Configuration.DataDirectory,"ClassicEditorPreferences.json");
            var prior=File.Exists(path)?File.ReadAllBytes(path):null;
            try
            {
                var defaults=new ClassicEditorPreferences(); Assert.False(defaults.VideoFlipButton); Assert.Equal("",defaults.CycleVideoFlipShortcut);
                defaults.VideoFlipButton=true; defaults.CycleVideoFlipShortcut="Ctrl+Shift+F"; defaults.Save();
                var loaded=ClassicEditorPreferences.Load(); Assert.True(loaded.VideoFlipButton); Assert.Equal("Ctrl+Shift+F",loaded.CycleVideoFlipShortcut);
                Assert.DoesNotContain("SessionVideoFlip",File.ReadAllText(path));
                using(var dialog=new ClassicEditorPreferencesForm())
                { Assert.True(((CheckBox)dialog.Controls.Find("classicVideoFlipOption",true).Single()).Checked); }
            }
            finally { if(prior==null)File.Delete(path);else File.WriteAllBytes(path,prior); }
        }
    }
}
