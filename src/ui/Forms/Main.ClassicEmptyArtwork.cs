using Nikse.SubtitleEdit.Logic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private void InitializeClassicEmptyArtwork()
        {
            var menu = new ToolStripMenuItem(ClassicTextTools.L("Фон пустых панелей", "Empty panel background"))
            {
                Name = "classicEmptyPanelArtwork",
            };
            var choices = new[]
            {
                new ToolStripMenuItem(ClassicTextTools.L("Обычный", "Plain")) { Tag = string.Empty },
                new ToolStripMenuItem("Classic") { Tag = "Classic" },
                new ToolStripMenuItem("Pastel") { Tag = "Pastel" },
                new ToolStripMenuItem(ClassicTextTools.L("Тёмный", "Dark")) { Tag = "Dark" },
            };
            foreach (var choice in choices)
            {
                choice.Click += (s, e) =>
                {
                    _classicTimelineOptions.EmptyPanelArtwork = (string)choice.Tag;
                    foreach (var item in choices) item.Checked = item == choice;
                    ChangeClassicEmptyArtwork(_classicTimelineOptions.EmptyPanelArtwork);
                    _classicTimelineOptions.Save(ClassicTimelineOptionsPath);
                };
            }

            var selected = choices.FirstOrDefault(choice => (string)choice.Tag == _classicTimelineOptions.EmptyPanelArtwork) ?? choices[0];
            selected.Checked = true;
            menu.DropDownItems.AddRange(choices);
            var animate = new ToolStripMenuItem(ClassicTextTools.L("Анимировать фон видео", "Animate video background"))
            {
                CheckOnClick = true,
                Checked = _classicTimelineOptions.AnimateEmptyVideoArtwork,
            };
            animate.CheckedChanged += (sender, args) =>
            {
                mediaPlayer.AnimateEmptyBackdrop = _classicTimelineOptions.AnimateEmptyVideoArtwork = animate.Checked;
                _classicTimelineOptions.Save(ClassicTimelineOptionsPath);
            };
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(animate);
            mediaPlayer.AnimateEmptyBackdrop = animate.Checked;
            toolStripMenuItemVideo.DropDownItems.Add(menu);
            ChangeClassicEmptyArtwork((string)selected.Tag);
            audioVisualizer.WaveformAvailabilityChanged += (s, e) =>
            {
                if (audioVisualizer.EmptyArtwork != null)
                {
                    audioVisualizer.Invalidate();
                    _classicTracks.Invalidate();
                }
            };
            Disposed += (s, e) =>
            {
                mediaPlayer.EmptyArtwork?.Dispose();
                audioVisualizer.EmptyArtwork?.Dispose();
            };
        }

        private void ChangeClassicEmptyArtwork(string name)
        {
            Image LoadArtwork(string fileName)
            {
                using var stream = typeof(Main).Assembly.GetManifestResourceStream("EmptyPanels/" + name + "/" + fileName);
                if (stream == null) return null;
                using var image = Image.FromStream(stream);
                return new Bitmap(image);
            }

            var video = mediaPlayer.EmptyArtwork;
            var waveform = audioVisualizer.EmptyArtwork;
            mediaPlayer.EmptyArtwork = LoadArtwork("VideoBackground.jpg");
            mediaPlayer.EmptyBackdropTheme = name;
            audioVisualizer.EmptyArtwork = LoadArtwork("WaveformBackground.png");
            video?.Dispose();
            waveform?.Dispose();
            mediaPlayer.PanelPlayer.Invalidate();
            audioVisualizer.Invalidate();
            _classicTracks.Invalidate();
        }
    }
}
