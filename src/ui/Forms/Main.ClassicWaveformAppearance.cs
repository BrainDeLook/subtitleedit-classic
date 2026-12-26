using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private void InitializeClassicWaveformAppearance()
        {
            var waveform = new ToolStripMenuItem(ClassicLocalization.Text("Стиль осциллограммы", "Waveform style"))
                { Name = "classicWaveformDrawStyle" };
            foreach (ClassicWaveformStyle style in Enum.GetValues(typeof(ClassicWaveformStyle)))
            {
                var item = new ToolStripMenuItem(WaveformStyleLabel(style)) { Tag = style };
                item.Click += (_, _) => SetClassicWaveformStyle(style);
                waveform.DropDownItems.Add(item);
            }

            var cycle = new ToolStripMenuItem(ClassicLocalization.Text("Следующий стиль", "Next style"))
                { Name = "classicWaveformCycle", ShortcutKeys = Keys.Control | Keys.Shift | Keys.W };
            cycle.Click += (_, _) => CycleClassicWaveformStyle();
            waveform.DropDownItems.Add(new ToolStripSeparator());
            waveform.DropDownItems.Add(cycle);
            waveform.DropDownOpening += (_, _) =>
            {
                foreach (var item in waveform.DropDownItems.OfType<ToolStripMenuItem>().Where(item => item.Tag is ClassicWaveformStyle))
                {
                    item.Checked = item.Tag is ClassicWaveformStyle style &&
                                   style == Configuration.Settings.VideoControls.WaveformDrawStyle;
                }
            };

            var spectrogram = new ToolStripMenuItem(ClassicLocalization.Text("Стиль спектрограммы", "Spectrogram style"))
                { Name = "classicSpectrogramDrawStyle" };
            var labels = LanguageSettings.Current.Settings;
            var styles = new[]
            {
                ("OneColorGradient", labels.SpectrogramOneColorGradient),
                ("Classic", labels.SpectrogramClassic),
                ("Heat", labels.SpectrogramHeat),
                ("Cyan to orange", labels.SpectrogramCyanToOrange),
                (WavePeakGenerator.SpectrogramDrawer.HarmonicTraces, ClassicLocalization.Text("Гармонические линии", "Harmonic Traces")),
                (WavePeakGenerator.SpectrogramDrawer.MelBands, ClassicLocalization.Text("Мел-полосы", "Mel Bands")),
            };
            foreach (var (key, label) in styles)
            {
                var item = new ToolStripMenuItem(label) { Tag = key };
                item.Click += (_, _) =>
                {
                    Configuration.Settings.VideoControls.SpectrogramAppearance = key;
                    Configuration.Settings.VideoControls.GenerateSpectrogram = true;
                    audioVisualizer.ShowSpectrogram = true;
                    Configuration.Settings.General.ShowSpectrogram = true;
                    Configuration.Settings.Save();
                    RefreshClassicSpectrogramAppearance();
                };
                spectrogram.DropDownItems.Add(item);
            }

            spectrogram.DropDownOpening += (_, _) =>
            {
                foreach (ToolStripMenuItem item in spectrogram.DropDownItems)
                {
                    item.Checked = (string)item.Tag == Configuration.Settings.VideoControls.SpectrogramAppearance;
                }
            };

            var renderer = new ToolStripMenuItem(ClassicLocalization.Text("Отрисовка Skia", "Skia rendering"))
            {
                Name = "classicSkiaWaveformRenderer",
                Checked = Configuration.Settings.VideoControls.UseSkiaWaveformRenderer,
                CheckOnClick = true,
            };
            renderer.CheckedChanged += (_, _) =>
            {
                Configuration.Settings.VideoControls.UseSkiaWaveformRenderer = renderer.Checked;
                audioVisualizer.Invalidate();
                Configuration.Settings.Save();
            };
            waveform.DropDownItems.Add(renderer);
            waveform.DropDownOpening += (_, _) => renderer.Checked = Configuration.Settings.VideoControls.UseSkiaWaveformRenderer;

            contextMenuStripWaveform.Items.Add(waveform);
            contextMenuStripWaveform.Items.Add(spectrogram);
        }

        private static string WaveformStyleLabel(ClassicWaveformStyle style) => style switch
        {
            ClassicWaveformStyle.Pens => ClassicLocalization.Text("Штрихи", "Pens"),
            ClassicWaveformStyle.Ribbon => ClassicLocalization.Text("Лента", "Ribbon"),
            _ => ClassicLocalization.Text("Классический", "Classic"),
        };

        private void SetClassicWaveformStyle(ClassicWaveformStyle style)
        {
            Configuration.Settings.VideoControls.WaveformDrawStyle = style;
            audioVisualizer.Invalidate();
            Configuration.Settings.Save();
        }

        private void CycleClassicWaveformStyle()
        {
            var next = Configuration.Settings.VideoControls.WaveformDrawStyle switch
            {
                ClassicWaveformStyle.Classic => ClassicWaveformStyle.Pens,
                ClassicWaveformStyle.Pens => ClassicWaveformStyle.Ribbon,
                _ => ClassicWaveformStyle.Classic,
            };
            SetClassicWaveformStyle(next);
            ShowStatus(WaveformStyleLabel(next));
        }

        internal void RefreshClassicSpectrogramAppearance(bool promptForFfmpeg = true)
        {
            if (!Configuration.Settings.VideoControls.GenerateSpectrogram || string.IsNullOrEmpty(_videoFileName)) return;
            _classicWaveformCancellation?.Cancel();
            var request = new CancellationTokenSource();
            _classicWaveformCancellation = request;
            _classicWaveformTask = LoadSpectrumAsync(_videoFileName, ClassicSelectedAudioIndex(), request, _classicWaveformTask, promptForFfmpeg);
        }

        private async Task LoadSpectrumAsync(string file, int track, CancellationTokenSource request, Task previous, bool prompt)
        {
            var token = request.Token;
            var appearance = Configuration.Settings.VideoControls.SpectrogramAppearance;
            SpectrogramData data = null;
            try
            {
                await Task.Yield();
                await previous;
                token.ThrowIfCancellationRequested();
                var hasPeaks = audioVisualizer.WavePeaks != null;
                var available = await Task.Run(() =>
                {
                    if (!File.Exists(file)) return false;
                    var folder = WavePeakGenerator.SpectrogramDrawer.GetSpectrogramFolder(file, track, appearance);
                    if (hasPeaks && WavePeakGenerator.SpectrogramDrawer.HasCachedSpectrogram(folder))
                        data = SpectrogramData.FromDisk(folder);
                    return true;
                }, token);
                if (!available || token.IsCancellationRequested || IsDisposed || Disposing ||
                    request != _classicWaveformCancellation || file != _videoFileName || track != ClassicSelectedAudioIndex() ||
                    appearance != Configuration.Settings.VideoControls.SpectrogramAppearance ||
                    !Configuration.Settings.VideoControls.GenerateSpectrogram) return;
                if (data != null)
                {
                    audioVisualizer.SetSpectrogram(data);
                    data = null;
                }
                else if (File.Exists(Configuration.Settings.General.FFmpegLocation) || (prompt && RequireFfmpegOk()))
                    BeginClassicWaveform(file, track, refreshSpectrogram: true);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error) { SeLogger.Error(error, "Reading spectrogram cache"); }
            finally
            {
                data?.Dispose();
                if (_classicWaveformCancellation == request) _classicWaveformCancellation = null;
                request.Dispose();
            }
        }
    }
}
