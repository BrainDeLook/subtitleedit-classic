using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Plugins;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private ToolStripMenuItem _classicExternalPluginsMenu;

        private void RefreshClassicExternalPluginMenu()
        {
            _classicExternalPluginsMenu?.Dispose();
            _classicExternalPluginsMenu = null;
            _classicExternalToolbarSettings?.Dispose();
            _classicExternalToolbarSettings = null;
            _classicExternalPluginCommands.Clear();
            var plugins = ClassicBatchPlugin.InstalledForEditor();
            if (plugins.Count == 0)
            {
                RefreshClassicExternalToolbarButtons();
                return;
            }

            var menu = new ToolStripMenuItem(ClassicLocalization.Text("Внешние плагины", "External plugins"));
            foreach (var plugin in plugins.OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = new ToolStripMenuItem(plugin.DisplayName) { ToolTipText = plugin.DisplayDescription };
                item.Click += (sender, args) => RunClassicExternalPlugin(plugin);
                menu.DropDownItems.Add(item);
                _classicExternalPluginCommands.Add((plugin, item));
            }

            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(CreateExternalPluginToolbarOptions());
            UiUtil.FixFonts(menu);
            toolsToolStripMenuItem.DropDownItems.Add(menu);
            _classicExternalPluginsMenu = menu;
            menu.Enabled = !_classicExternalPluginRunning;
            if (toolStrip1.ContextMenuStrip == null) toolStrip1.ContextMenuStrip = new ContextMenuStrip(components);
            _classicExternalToolbarSettings = CreateExternalPluginToolbarOptions();
            toolStrip1.ContextMenuStrip.Items.Add(_classicExternalToolbarSettings);
            RefreshClassicExternalToolbarButtons();
        }

        private async void RunClassicExternalPlugin(ClassicBatchPlugin plugin)
        {
            if (_classicExternalPluginRunning) return;
            ReloadFromSourceView();
            var working = _subtitle;
            if (working.Paragraphs.Count == 0 && !plugin.Manifest.AllowEmptySubtitle)
            {
                MessageBox.Show(this, _language.NoSubtitleLoaded, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var original = _subtitleOriginal;
            var format = GetCurrentSubtitleFormat();
            var before = GetFastSubtitleHash();
            var snapshot = new Subtitle(working, false);
            var request = new PluginRequest
            {
                Subtitle = ClassicBatchPlugin.DescribeSubtitle(snapshot, format, _fileName),
                OriginalSubtitle = original?.Paragraphs.Count > 0
                    ? ClassicBatchPlugin.DescribeSubtitle(new Subtitle(original, false), original.OriginalFormat ?? format, _subtitleOriginalFileName)
                    : null,
                SubtitleEncoding = UiUtil.GetTextEncodingComboBoxCurrentEncoding(comboBoxEncoding.ComboBox).DisplayName,
                SelectedIndices = SubtitleListview1.GetSelectedIndices().Where(i => i < snapshot.Paragraphs.Count).ToList(),
                VideoFileName = _videoFileName ?? string.Empty,
                FrameRate = _videoInfo?.FramesPerSecond ?? 0,
                VideoDurationSeconds = _videoInfo?.TotalSeconds,
                VideoPositionSeconds = mediaPlayer.VideoPlayer != null ? (double?)mediaPlayer.CurrentPosition : null,
                VideoWidth = _videoInfo?.Width,
                VideoHeight = _videoInfo?.Height,
            };

            SetClassicExternalPluginRunning(true);
            try
            {
                var result = await plugin.Run(snapshot, request, CancellationToken.None);
                if (IsDisposed || ReferenceEquals(result, snapshot))
                {
                    return;
                }

                ReloadFromSourceView();
                if (!ReferenceEquals(working, _subtitle) || !ReferenceEquals(original, _subtitleOriginal) || before != GetFastSubtitleHash() || format.GetType() != GetCurrentSubtitleFormat().GetType())
                {
                    ShowStatus(ClassicLocalization.Text("Субтитры изменились во время работы плагина. Результат не применён.", "The subtitles changed while the plugin was running. Its result was not applied."));
                    return;
                }

                MakeHistoryForUndo(string.Format(_language.BeforeRunningPluginXVersionY, plugin.DisplayName, plugin.Manifest.Version));
                _subtitle.Paragraphs.Clear();
                _subtitle.Paragraphs.AddRange(result.Paragraphs);
                _subtitle.Header = result.Header;
                _subtitle.Footer = result.Footer;
                SaveSubtitleListviewIndices();
                SubtitleListview1.Fill(_subtitle, _subtitleOriginal);
                RestoreSubtitleListviewIndices();
                UpdateSourceView();
                SetWaveformPosition(audioVisualizer.StartPositionSeconds, mediaPlayer.CurrentPosition, FirstSelectedIndex);
                ShowStatus(string.Format(_language.PluginXExecuted, plugin.DisplayName));
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is JsonException || ex is InvalidOperationException || ex is OperationCanceledException || ex is Win32Exception || ex is UnauthorizedAccessException)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, plugin.DisplayName);
            }
            finally
            {
                if (!IsDisposed) SetClassicExternalPluginRunning(false);
            }
        }
    }
}
