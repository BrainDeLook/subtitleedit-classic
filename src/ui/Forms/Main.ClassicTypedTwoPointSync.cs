using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private void ShowClassicTypedTwoPointSync()
        {
            if (_subtitle.Paragraphs.Count < 2)
            {
                ShowStatus(ClassicLocalization.Text("Для синхронизации нужны хотя бы две реплики.", "Two-point sync needs at least two cues."));
                return;
            }

            var selected = SubtitleListview1.GetSelectedIndices();
            using var dialog = new Form
            {
                Text = ClassicLocalization.Text("Синхронизация по двум точкам", "Two-point synchronization"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
            };
            var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(12), ColumnCount = 2 };
            var first = new NumericUpDown { Minimum = 1, Maximum = _subtitle.Paragraphs.Count, Value = selected.Length > 1 ? selected[0] + 1 : 1 };
            var last = new NumericUpDown { Minimum = 1, Maximum = _subtitle.Paragraphs.Count, Value = selected.Length > 1 ? selected.Last() + 1 : _subtitle.Paragraphs.Count };
            var firstTime = new NikseTimeUpDown { Width = 128 };
            var lastTime = new NikseTimeUpDown { Width = 128 };
            var warning = new Label { ForeColor = Color.Firebrick, AutoSize = true, MaximumSize = new Size(480, 0) };
            var ok = new Button { AutoSize = true, Text = LanguageSettings.Current.General.Ok };
            var cancel = new Button { AutoSize = true, Text = LanguageSettings.Current.General.Cancel, DialogResult = DialogResult.Cancel };
            layout.Controls.Add(new Label { AutoSize = true, Text = ClassicLocalization.Text("Первая реплика", "First cue") }, 0, 0);
            layout.Controls.Add(first, 1, 0);
            layout.Controls.Add(new Label { AutoSize = true, Text = ClassicLocalization.Text("Новое начало первой реплики", "New start of first cue") }, 0, 1);
            layout.Controls.Add(firstTime, 1, 1);
            layout.Controls.Add(new Label { AutoSize = true, Text = ClassicLocalization.Text("Вторая реплика", "Second cue") }, 0, 2);
            layout.Controls.Add(last, 1, 2);
            layout.Controls.Add(new Label { AutoSize = true, Text = ClassicLocalization.Text("Новое начало второй реплики", "New start of second cue") }, 0, 3);
            layout.Controls.Add(lastTime, 1, 3);
            layout.Controls.Add(warning, 0, 4);
            layout.SetColumnSpan(warning, 2);
            layout.Controls.Add(ok, 0, 5);
            layout.Controls.Add(cancel, 1, 5);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;

            double CueTime(NumericUpDown index) => _subtitle.Paragraphs[(int)index.Value - 1].StartTime.TotalMilliseconds;
            first.ValueChanged += (_, _) => firstTime.SetTotalMilliseconds(CueTime(first));
            last.ValueChanged += (_, _) => lastTime.SetTotalMilliseconds(CueTime(last));
            firstTime.SetTotalMilliseconds(CueTime(first));
            lastTime.SetTotalMilliseconds(CueTime(last));
            ok.Click += (_, _) =>
            {
                if (first.Value >= last.Value || CueTime(first) >= CueTime(last) ||
                    firstTime.TimeCode.TotalMilliseconds >= lastTime.TimeCode.TotalMilliseconds)
                {
                    warning.Text = ClassicLocalization.Text("Вторая реплика и её новое время должны быть позже первой.",
                        "The second cue and its new start must be after the first.");
                    return;
                }
                dialog.DialogResult = DialogResult.OK;
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            var oldStart = CueTime(first);
            var newStart = firstTime.TimeCode.TotalMilliseconds;
            var ratio = (lastTime.TimeCode.TotalMilliseconds - newStart) / (CueTime(last) - oldStart);
            MakeHistoryForUndo(dialog.Text);
            SaveSubtitleListviewIndices();
            foreach (var cue in _subtitle.Paragraphs)
            {
                cue.StartTime.TotalMilliseconds = Math.Round(newStart + (cue.StartTime.TotalMilliseconds - oldStart) * ratio);
                cue.EndTime.TotalMilliseconds = Math.Round(newStart + (cue.EndTime.TotalMilliseconds - oldStart) * ratio);
            }
            UpdateSourceView();
            SubtitleListview1.Fill(_subtitle, _subtitleOriginal);
            RestoreSubtitleListviewIndices();
            RefreshSelectedParagraph();
            audioVisualizer.Invalidate();
        }
    }
}
