using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicOnlineVideoWait : Form
    {
        private readonly Func<VideoPlayer> _player;
        private readonly Func<bool> _isCurrent;
        private readonly Action _cancel;
        private readonly Action _timeout;
        private readonly int _timeoutMilliseconds;
        private readonly Stopwatch _elapsed = Stopwatch.StartNew();
        private readonly Timer _timer = new Timer { Interval = 200 };
        private bool _completed;

        public ClassicOnlineVideoWait(Func<VideoPlayer> player, Func<bool> isCurrent, Action cancel, Action timeout, int timeoutMilliseconds = 90000)
        {
            _player = player; _isCurrent = isCurrent; _cancel = cancel; _timeout = timeout; _timeoutMilliseconds = timeoutMilliseconds;
            UiUtil.PreInitialize(this);
            Text = ClassicErrorReport.L("Загрузка онлайн-видео", "Loading online video");
            StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false; MaximizeBox = MinimizeBox = false; ClientSize = new Size(430, 125);
            var status = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(12), AutoEllipsis = true,
                Text = ClassicErrorReport.L("Загрузка онлайн-видео…", "Loading online video...") };
            var progress = new ProgressBar { Dock = DockStyle.Top, Height = 20, Style = ProgressBarStyle.Marquee };
            var cancelButton = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true };
            cancelButton.Click += (s, e) => Close(); CancelButton = cancelButton;
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40, Padding = new Padding(5) };
            footer.Controls.Add(cancelButton); Controls.Add(progress); Controls.Add(status); Controls.Add(footer);
            _timer.Tick += (s, e) => RefreshReadiness(); Shown += (s, e) => _timer.Start();
            UiUtil.FixFonts(this);
        }

        public void RefreshReadiness()
        {
            var player = _player();
            if (!_isCurrent() || player == null || player.Duration > .001) { Complete(); return; }
            if (_elapsed.ElapsedMilliseconds >= _timeoutMilliseconds) { _timeout(); Complete(); }
        }

        public void Complete() { _completed = true; Close(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            if (!_completed && _isCurrent()) _cancel();
            _completed = true;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
    }
}
