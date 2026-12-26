using Nikse.SubtitleEdit.Logic;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    internal sealed class ClassicDialogHelp : IMessageFilter
    {
        internal static string Topic(string dialog)
        {
            switch (dialog)
            {
                case "ExportPngXml":
                case "ExportPngXmlPreview": return "file.html#export-image-based";
                case "ClassicBitmapForm": return "ocr.html#openai-compatible-api";
                case "ClassicVideoOcr":
                case "VobSubOcr": return "ocr.html";
                case "AddToNames": return "word-lists.html#names--proper-nouns";
                case "AddToOcrReplaceList": return "word-lists.html#ocr-fix-replacements";
                case "AddToUserDic": return "word-lists.html#user-words";
                case "BookmarkAdd":
                case "BookmarksGoTo": return "subtitle-grid.html#bookmarks";
                case "GoToLine": return "edit.html#go-to-line-number";
                case "MatroskaSubtitleChooser":
                case "DvdSubRipChooseLanguage": return "file.html#choose-a-subtitle-track";
                case "ProfileChoose": return "settings.html#rules";
                case "VisualSync": return "point-sync.html#two-point-sync";
                case "SplitSubtitle": return "split-subtitle.html";
                case "GetVideoPosition":
                case "ClassicBurnInAdvanced": return "burn-in.html#cut-and-target-file-size";
                default: return null;
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x0100 || m.WParam.ToInt32() != (int)Keys.F1 || Control.ModifierKeys != Keys.None)
                return false;
            var topic = Topic(Form.ActiveForm?.GetType().Name);
            if (topic == null) return false;
            if ((m.LParam.ToInt64() & (1L << 30)) == 0)
                UiUtil.OpenUrl("https://subtitleedit.github.io/subtitleedit/features/" + topic);
            return true;
        }
    }
}
