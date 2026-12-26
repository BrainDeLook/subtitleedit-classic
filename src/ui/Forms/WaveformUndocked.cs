using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class WaveformUndocked : PositionAndSizeForm
    {
        private readonly Main _mainForm;
        private readonly Keys _redockKeys;

        public Panel PanelContainer => panelContainer;

        public WaveformUndocked(Main mainForm)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            _mainForm = mainForm;
            Icon = (Icon)mainForm.Icon.Clone();
            _redockKeys = UiUtil.GetKeys(Configuration.Settings.Shortcuts.MainVideoToggleVideoControls);
            panelContainer.Resize += (_, _) =>
            {
                if (panelContainer.Controls.Count != 3) return;
                var waveform = panelContainer.Controls[0];
                var buttons = panelContainer.Controls[1];
                var position = panelContainer.Controls[2];
                waveform.SetBounds(0, 0, panelContainer.ClientSize.Width, System.Math.Max(0, panelContainer.ClientSize.Height - buttons.Height));
                buttons.Location = new Point(0, waveform.Bottom);
                position.SetBounds(buttons.Right + 2, buttons.Top,
                    System.Math.Max(0, panelContainer.ClientSize.Width - buttons.Right - 2), position.Height);
            };
        }

        public WaveformUndocked()
        {
        }

        private void WaveformUndocked_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && panelContainer.Controls.Count > 0)
            {
                if (_mainForm.RequestRedockClassicSinglePanel(this))
                {
                    e.Cancel = true;
                    return;
                }

                var controlWaveform = panelContainer.Controls[0];
                var controlButtons = panelContainer.Controls[1];
                var controlTrackBar = panelContainer.Controls[2];
                panelContainer.Controls.Clear();
                _mainForm.ReDockWaveform(controlWaveform, controlButtons, controlTrackBar);
            }
        }

        private void WaveformUndocked_KeyDown(object sender, KeyEventArgs e)
        {
            if (_redockKeys == e.KeyData)
            {
                _mainForm.RedockVideoControlsToolStripMenuItemClick(null, null);
            }
            else
            {
                _mainForm.MainKeyDown(sender, e);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_mainForm.ProcessCmdKeyFromChildForm(ref msg, keyData))
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
