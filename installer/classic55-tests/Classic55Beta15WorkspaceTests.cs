using System;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta15WorkspaceTests
    {
        [Theory]
        [InlineData("次の駅で", "降ります。", "次の駅で降ります。")]
        [InlineData("ภาษา", "ไทย", "ภาษาไทย")]
        [InlineData("漢", "𠀀ABC", "漢𠀀ABC")]
        [InlineData("Left", "right", "Left right")]
        public void WrappedPasteAndUnbreakPreserveEachScriptsWordBoundaries(string left, string right, string expected)
        {
            var pasted = left + Environment.NewLine + right;
            Assert.Equal(expected, Utilities.UnbreakLine(pasted));
            Assert.Equal(expected, Utilities.RemoveLineBreaks(pasted));
            var compose = typeof(Main).GetMethod("ComposeWrappedPaste", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(expected, (string)compose.Invoke(null, new object[] { left, left.Length, 0, right, "en" }));
        }

        [Fact]
        public void EitherPanelCanMoveAndReturnIndependently()
        {
            var general = Configuration.Settings.General;
            var previous = general.UndockedSinglePanel;
            var wasUndocked = general.Undocked;
            var previousLanguage = general.Language;
            var previousUiLanguage = LanguageSettings.Current;
            var previousLoadLastFile = general.StartLoadLastFile;
            try
            {
                general.Language = "en-US";
                general.StartLoadLastFile = false;
                general.Undocked = false;
                using var main = new Main();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(Main).GetField("_layout", flags).SetValue(main, LayoutManager.LayoutNoVideo);
                var mode = typeof(Main).GetNestedType("ClassicUndockedPanel", BindingFlags.NonPublic);
                var undock = typeof(Main).GetMethod("UndockClassicSinglePanel", flags);
                var video = (Control)typeof(Main).GetField("mediaPlayer", flags).GetValue(main);
                var waveform = main.audioVisualizer;
                var videoHost = video.Parent;
                var waveformHost = waveform.Parent;

                undock.Invoke(main, new[] { Enum.Parse(mode, "Video") });
                Assert.True(video.Parent != videoHost);
                Assert.True(waveform.Parent == waveformHost);
                Assert.Equal("Video", general.UndockedSinglePanel);

                undock.Invoke(main, new[] { Enum.Parse(mode, "Waveform") });
                Assert.True(video.Parent != videoHost);
                Assert.True(waveform.Parent != waveformHost);
                Assert.Equal("Both", general.UndockedSinglePanel);

                var floatingWaveform = waveform.Parent;
                _ = main.Handle;
                var requestRedock = typeof(Main).GetMethod("RequestRedockClassicSinglePanel", flags);
                var floatingVideo = (Form)typeof(Main).GetField("_videoPlayerUndocked", flags).GetValue(main);
                Assert.Equal(true, requestRedock.Invoke(main, new object[] { floatingVideo }));
                Application.DoEvents();
                Assert.Same(videoHost, video.Parent);
                Assert.Same(floatingWaveform, waveform.Parent);
                Assert.Equal("Waveform", general.UndockedSinglePanel);

                var setLayout = typeof(Main).GetMethod("SetLayout", flags);
                setLayout.Invoke(main, new object[] { 0, false });
                setLayout.Invoke(main, new object[] { 7, false });
                Assert.Same(floatingWaveform, waveform.Parent);

                main.RedockVideoControlsToolStripMenuItemClick(null, EventArgs.Empty);
                Assert.True(waveform.Parent == waveformHost);
                Assert.Equal(string.Empty, general.UndockedSinglePanel);
            }
            finally
            {
                general.UndockedSinglePanel = previous;
                general.Undocked = wasUndocked;
                general.Language = previousLanguage;
                LanguageSettings.Current = previousUiLanguage;
                general.StartLoadLastFile = previousLoadLastFile;
            }
        }
    }
}
