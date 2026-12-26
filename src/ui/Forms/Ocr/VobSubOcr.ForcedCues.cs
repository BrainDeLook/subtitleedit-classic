using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4.Boxes;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Ocr
{
    public sealed partial class VobSubOcr
    {
        private readonly Label _forcedCueCountLabel = new Label
        {
            AutoSize = true,
            Name = "forcedCueCount",
            Visible = false,
        };
        private ToolTip _forcedCueCountHint;

        public static List<SubPicturesWithSeparateTimeCodes> ReadMp4ImageCues(Trak track)
        {
            var samples = track.Mdia.Minf.Stbl;
            var subtitles = samples.GetParagraphs();
            var count = Math.Min(subtitles.Count, samples.SubPictures.Count);
            var cues = new List<SubPicturesWithSeparateTimeCodes>(count);
            for (var i = 0; i < count; i++)
            {
                cues.Add(new SubPicturesWithSeparateTimeCodes(samples.SubPictures[i], subtitles[i].StartTime.TimeSpan, subtitles[i].EndTime.TimeSpan));
            }

            return cues;
        }

        private void InitializeForcedCueCount()
        {
            _forcedCueCountHint = new ToolTip(components);
            splitContainerBottom.Panel1.Controls.Add(_forcedCueCountLabel);
            _forcedCueCountLabel.BringToFront();
            _forcedCueCountLabel.Top = labelSubtitleText.Top;
            _forcedCueCountLabel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            splitContainerBottom.Panel1.SizeChanged += (_, __) => AlignForcedCueCount();
        }

        private void AlignForcedCueCount() =>
            _forcedCueCountLabel.Left = splitContainerBottom.Panel1.ClientSize.Width - _forcedCueCountLabel.Width - labelSubtitleText.Left;

        private void UpdateForcedCueCount()
        {
            var total = _subtitle.Paragraphs.Count;
            var forced = _subtitle.Paragraphs.Count(cue => cue.Forced);
            if (checkBoxShowOnlyForced.Checked)
            {
                if (_bluRaySubtitlesOriginal != null)
                {
                    total = _bluRaySubtitlesOriginal.Count;
                    forced = _bluRaySubtitlesOriginal.Count(cue => cue.IsForced);
                }
                else if (_bdnXmlOriginal != null)
                {
                    total = _bdnXmlOriginal.Paragraphs.Count;
                    forced = _bdnXmlOriginal.Paragraphs.Count(cue => cue.Forced);
                }
                else if (_vobSubMergedPackListOriginal != null)
                {
                    total = _vobSubMergedPackListOriginal.Count;
                    forced = _vobSubMergedPackListOriginal.Count(cue => cue.IsForced);
                }
            }

            _forcedCueCountLabel.Visible = forced > 0;
            if (forced == 0)
            {
                return;
            }

            _forcedCueCountLabel.Text = string.Format(ClassicAssistedText.L("Форсированных: {0}", "Forced: {0}"), forced);
            _forcedCueCountLabel.AccessibleName = _forcedCueCountLabel.Text;
            _forcedCueCountHint.SetToolTip(_forcedCueCountLabel, string.Format(ClassicAssistedText.L(
                "Форсированных реплик в источнике: {0} из {1}.", "{0} of {1} source cues are flagged forced."), forced, total));
            AlignForcedCueCount();
        }
    }
}
