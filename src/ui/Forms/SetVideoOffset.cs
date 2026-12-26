using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class SetVideoOffset : PositionAndSizeForm
    {
        public bool FromCurrentVideoPosition { get; set; }
        public bool DoNotaddVideoOffsetToTimeCodes { get; set; }
        public bool Reset { get; set; }
        public event EventHandler OffsetApplied;

        private readonly TimeCode _videoOffset;
        private readonly List<long> _history = new List<long>();
        private const long HourMs = 3600000;
        private const int MaxHistory = 10;
        private (double Milliseconds, bool Relative, bool KeepTimes)? _lastApplied;

        public TimeCode VideoOffset
        {
            get => _videoOffset;
            set
            {
                _videoOffset.TotalMilliseconds = value.TotalMilliseconds;
                timeUpDownVideoPosition.SetTotalMilliseconds(value.TotalMilliseconds);
            }
        }

        public SetVideoOffset(string videoFileName = null)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            _videoOffset = new TimeCode();
            checkBoxKeepTimeCodes.Checked = Configuration.Settings.Tools.VideoOffsetKeepTimeCodes;
            checkBoxFromCurrentPosition.Checked = Configuration.Settings.Tools.VideoOffsetRelativeToCurrentVideoPosition;
            Text = LanguageSettings.Current.SetVideoOffset.Title;
            labelDescription.Text = LanguageSettings.Current.SetVideoOffset.Description;
            checkBoxFromCurrentPosition.Text = LanguageSettings.Current.SetVideoOffset.RelativeToCurrentVideoPosition;
            checkBoxKeepTimeCodes.Text = LanguageSettings.Current.SetVideoOffset.KeepTimeCodes;
            buttonReset.Text = LanguageSettings.Current.SetVideoOffset.Reset;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            var apply = new Button
            {
                Name = "buttonApply",
                Text = LanguageSettings.Current.General.Apply,
                Location = buttonCancel.Location,
                Size = buttonCancel.Size,
                Anchor = buttonCancel.Anchor,
                UseVisualStyleBackColor = true,
                TabIndex = buttonCancel.TabIndex + 1,
            };
            buttonCancel.Left = apply.Left - buttonCancel.Width - 6;
            buttonOK.Left = buttonCancel.Left - buttonOK.Width - 6;
            buttonReset.Left = labelDescription.Left;
            buttonReset.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            apply.Click += (sender, args) => ApplyInput(false);
            Controls.Add(apply);
            AcceptButton = buttonOK;
            // Classic stores the newest value last.
            foreach (var value in Configuration.Settings.General.DefaultVideoOffsetInMsList.Split(';').AsEnumerable().Reverse())
            {
                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) && ms != 0 && !_history.Contains(ms))
                {
                    _history.Add(ms);
                    if (_history.Count == MaxHistory)
                    {
                        break;
                    }
                }
            }

            if (_history.Count == 0)
            {
                _history.Add(HourMs);
                _history.Add(10 * HourMs);
            }
            FillDefaultOffsets();
            UiUtil.FixLargeFonts(this, buttonOK);
            buttonPickOffset.Left = timeUpDownVideoPosition.Left + timeUpDownVideoPosition.Width + 6;
            var fromVideo = new Button { Name = "buttonOffsetFromVideo", Text = ClassicErrorReport.L("Из видео", "From video"), AutoSize = true, Enabled = false,
                Left = buttonPickOffset.Right + 8, Top = timeUpDownVideoPosition.Top, TabIndex = 2 };
            var hint = new ToolTip(components);
            hint.ShowAlways = true;
            hint.SetToolTip(fromVideo, ClassicErrorReport.L("В видео не найден начальный тайм-код.", "No start time code found in the video."));
            Controls.Add(fromVideo);
            var descriptionHeight = labelDescription.Height;
            labelDescription.MaximumSize = new System.Drawing.Size(ClientSize.Width - labelDescription.Left - 12, 0);
            var extraHeight = labelDescription.Height - descriptionHeight;
            if (extraHeight > 0)
            {
                foreach (Control control in Controls)
                    if (control != labelDescription && (control.Anchor & AnchorStyles.Bottom) == 0 && control.Top > labelDescription.Top)
                        control.Top += extraHeight;
                ClientSize = new System.Drawing.Size(ClientSize.Width, ClientSize.Height + extraHeight);
            }
            var frameRate = Configuration.Settings.General.CurrentFrameRate;
            Shown += async (sender, args) =>
            {
                VideoStartTimeCode timeCode;
                try { timeCode = await Task.Run(() => FfmpegMediaInfo.TryGetStartTimeCode(videoFileName, frameRate)); }
                catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception)
                { if (!IsDisposed) hint.SetToolTip(fromVideo, error.Message); return; }
                if (IsDisposed || timeCode == null) return;
                hint.SetToolTip(fromVideo, ClassicErrorReport.L("Начальный тайм-код из видео: ", "Start time code from video: ") + timeCode.Text);
                fromVideo.Click += (s, e) => { VideoOffset = new TimeCode(timeCode.Offset.TotalMilliseconds); checkBoxFromCurrentPosition.Checked = false; };
                fromVideo.Enabled = true;
            };
        }

        private void FillDefaultOffsets()
        {
            while (contextMenuStripDefaultOffsets.Items.Count > 0)
            {
                contextMenuStripDefaultOffsets.Items[0].Dispose();
            }
            foreach (var ms in _history)
            {
                var item = new ToolStripMenuItem(new TimeCode(ms).ToDisplayString()) { Tag = ms };
                item.Click += Item_Click;
                contextMenuStripDefaultOffsets.Items.Add(item);
            }
            if (!_history.Contains(10 * HourMs))
            {
                contextMenuStripDefaultOffsets.Items.Add(new ToolStripSeparator());
                var tenHours = new ToolStripMenuItem(new TimeCode(10 * HourMs).ToDisplayString()) { Tag = 10 * HourMs };
                tenHours.Click += Item_Click;
                contextMenuStripDefaultOffsets.Items.Add(tenHours);
            }
        }

        private void AddToDefaultOffsets(TimeCode timeCode)
        {
            var ms = (long)Math.Round(timeCode.TotalMilliseconds, MidpointRounding.AwayFromZero);
            if (ms == 0)
            {
                return;
            }

            _history.Remove(ms);
            _history.Insert(0, ms);
            if (_history.Count > MaxHistory)
            {
                _history.RemoveAt(MaxHistory);
            }

            Configuration.Settings.General.DefaultVideoOffsetInMsList = string.Join(";",
                _history.AsEnumerable().Reverse().Select(value => value.ToString(CultureInfo.InvariantCulture)));
            FillDefaultOffsets();
        }

        private void Item_Click(object sender, EventArgs e)
        {
            if (sender is ToolStripMenuItem item)
            {
                VideoOffset = new TimeCode((long)item.Tag);
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            ApplyInput(true);
            DialogResult = DialogResult.OK;
        }

        private void ApplyInput(bool closing)
        {
            VideoOffset = timeUpDownVideoPosition.TimeCode;
            FromCurrentVideoPosition = checkBoxFromCurrentPosition.Checked;
            DoNotaddVideoOffsetToTimeCodes = checkBoxKeepTimeCodes.Checked;
            var input = (VideoOffset.TotalMilliseconds, FromCurrentVideoPosition, DoNotaddVideoOffsetToTimeCodes);
            if (closing && _lastApplied.HasValue && _lastApplied.Value.Equals(input))
            {
                return;
            }

            Reset = false;
            AddToDefaultOffsets(VideoOffset);
            _lastApplied = input;
            OffsetApplied?.Invoke(this, EventArgs.Empty);
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void buttonReset_Click(object sender, EventArgs e)
        {
            VideoOffset = new TimeCode();
            DoNotaddVideoOffsetToTimeCodes = checkBoxKeepTimeCodes.Checked;
            Reset = true;
            FromCurrentVideoPosition = checkBoxFromCurrentPosition.Checked;
            _lastApplied = (0, FromCurrentVideoPosition, DoNotaddVideoOffsetToTimeCodes);
            OffsetApplied?.Invoke(this, EventArgs.Empty);
        }

        private void SetVideoOffset_FormClosing(object sender, FormClosingEventArgs e)
        {
            Configuration.Settings.Tools.VideoOffsetKeepTimeCodes = checkBoxKeepTimeCodes.Checked;
            Configuration.Settings.Tools.VideoOffsetRelativeToCurrentVideoPosition = checkBoxFromCurrentPosition.Checked;
        }

        private void buttonPickOffset_Click(object sender, EventArgs e)
        {
            var coordinates = buttonPickOffset.PointToClient(Cursor.Position);
            contextMenuStripDefaultOffsets.Show(buttonPickOffset, coordinates);
        }
    }
}
