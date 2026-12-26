using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BatchConvert
    {
        private readonly TextBox _batchDeleteActorsOrStyles = new TextBox { Name = "batchDeleteActorsOrStyles" };
        private readonly TextBox _batchCasingActorsOrStyles = new TextBox { Name = "batchCasingActorsOrStyles" };

        private void InitializeClassicBatchLineFilters()
        {
            var settings = Configuration.Settings.Tools;
            _batchDeleteActorsOrStyles.Text = settings.BatchConvertDeleteActorsOrStyles;
            _batchCasingActorsOrStyles.Text = settings.BatchConvertCasingActorsOrStyles;
            AddBatchLineFilter(groupBoxDeleteLines, _batchDeleteActorsOrStyles, textBoxDeleteContains.Bottom + 6,
                ClassicAssistedText.L("Удалять по актёру или стилю:", "Delete by actor or style:"));
            AddBatchLineFilter(groupBoxChangeCasing, _batchCasingActorsOrStyles, checkBoxProperCaseOnlyUpper.Bottom + 6,
                ClassicAssistedText.L("Только эти актёры или стили:", "Only these actors or styles:"));
            FormClosing += (_, e) =>
            {
                if (!e.Cancel)
                {
                    settings.BatchConvertDeleteActorsOrStyles = _batchDeleteActorsOrStyles.Text;
                    settings.BatchConvertCasingActorsOrStyles = _batchCasingActorsOrStyles.Text;
                }
            };
        }

        private static void AddBatchLineFilter(GroupBox group, TextBox filter, int top, string caption)
        {
            var label = new Label { Text = caption, AutoSize = true, Left = 10, Top = top };
            filter.Left = 10;
            filter.Top = label.Bottom + 3;
            filter.Width = group.ClientSize.Width - 20;
            filter.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            filter.AccessibleName = caption.TrimEnd(':');
            group.Height = filter.Bottom + 9;
            group.Controls.Add(label);
            group.Controls.Add(filter);
        }

        private static HashSet<string> ParseBatchActorOrStyleNames(string value) => new HashSet<string>(
            value.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(name => name.Trim()).Where(name => name.Length > 0), StringComparer.OrdinalIgnoreCase);

        private static bool MatchesBatchActorOrStyle(Paragraph paragraph, HashSet<string> names, bool styleInExtra) =>
            names.Contains(paragraph.Actor) || names.Contains(paragraph.Style) ||
            styleInExtra && names.Contains(paragraph.Extra?.TrimStart('*'));

        private void ApplyBatchCasing(Subtitle subtitle, string language, bool fixNames)
        {
            var names = ParseBatchActorOrStyleNames(_batchCasingActorsOrStyles.Text);
            var selected = subtitle;
            if (names.Count > 0)
            {
                var styleInExtra = subtitle.OriginalFormat is AdvancedSubStationAlpha || subtitle.OriginalFormat is SubStationAlpha;
                selected = new Subtitle { Header = subtitle.Header, Footer = subtitle.Footer, OriginalFormat = subtitle.OriginalFormat };
                selected.Paragraphs.AddRange(subtitle.Paragraphs.Where(p => MatchesBatchActorOrStyle(p, names, styleInExtra)));
                if (selected.Paragraphs.Count == 0)
                {
                    return;
                }
            }

            if (!radioButtonFixOnlyNames.Checked)
            {
                new FixCasing(language)
                {
                    FixNormal = radioButtonNormal.Checked,
                    FixNormalOnlyAllUppercase = checkBoxOnlyAllUpper.Checked,
                    FixMakeUppercase = radioButtonUppercase.Checked,
                    FixMakeLowercase = radioButtonLowercase.Checked,
                    FixMakeProperCase = radioButtonProperCase.Checked,
                    FixProperCaseOnlyAllUppercase = checkBoxProperCaseOnlyUpper.Checked,
                    Format = subtitle.OriginalFormat,
                }.Fix(selected);
            }

            if (fixNames && (radioButtonFixOnlyNames.Checked || radioButtonNormal.Checked && checkBoxFixNames.Checked))
            {
                _changeCasingNames.Initialize(selected);
                _changeCasingNames.FixCasing();
            }
        }
    }
}
