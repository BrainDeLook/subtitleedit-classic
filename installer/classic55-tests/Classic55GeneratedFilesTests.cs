using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.AudioToText;

namespace Classic54Tests
{
    public class Classic55GeneratedFilesTests
    {
        [Theory]
        [InlineData("en", 850, 440)]
        [InlineData("ru", 560, 300)]
        public void LargeBatchReportKeepsEveryFullPathAndUsableControls(string language, int width, int height)
        {
            var oldLanguage = Configuration.Settings.General.Language;
            try
            {
                Configuration.Settings.General.Language = language;
                var paths = Enumerable.Range(0, 1000).Select(index => Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "a long folder name", "Серия " + index + ".srt")).ToArray();
                using (var form = new ClassicGeneratedFilesForm(paths))
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-20000, -20000);
                    form.ShowInTaskbar = false;
                    form.ClientSize = new Size(width, height);
                    form.Show();
                    Application.DoEvents();
                    var list = (ListView)form.Controls["generatedFiles"];
                    Assert.Equal(1000, list.Items.Count);
                    Assert.Equal(paths[999], (string)list.Items[999].Tag);
                    Assert.Equal(Path.GetFileName(paths[999]), list.Items[999].Text);
                    Assert.Equal(Path.GetDirectoryName(paths[999]), list.Items[999].SubItems[1].Text);
                    Assert.True(list.Focused);
                    Assert.Equal(1, list.SelectedItems.Count);
                    Assert.True(list.Height > 150);
                    var footer = form.Controls.OfType<FlowLayoutPanel>().Single();
                    Assert.True(list.Bottom <= footer.Top);
                    foreach (Control button in footer.Controls)
                        Assert.True(button.Right <= footer.ClientSize.Width, "Footer button is clipped");
                    Assert.Same(form.AcceptButton, form.CancelButton);
                    form.Close();
                }
            }
            finally { Configuration.Settings.General.Language = oldLanguage; }
        }
    }
}
