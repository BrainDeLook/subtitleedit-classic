using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Logic
{
    public class UiGetPacEncoding : Pac.IGetPacEncodingWithSuggestion
    {
        private readonly Form _parent;

        public UiGetPacEncoding(Form parent)
        {
            _parent = parent;
        }

        public int GetPacEncoding(byte[] previewBuffer, string fileName)
            => GetPacEncoding(previewBuffer, fileName, -1);

        public int GetPacEncoding(byte[] previewBuffer, string fileName, int suggestedCodePage)
        {
            using (var pacEncoding = new PacEncoding(previewBuffer, fileName, suggestedCodePage))
            {
                if (pacEncoding.ShowDialog(_parent) == DialogResult.OK)
                {
                    Configuration.Settings.General.LastPacCodePage = pacEncoding.CodePageIndex;
                    return pacEncoding.CodePageIndex;
                }
                return -2;
            }
        }

    }
}
