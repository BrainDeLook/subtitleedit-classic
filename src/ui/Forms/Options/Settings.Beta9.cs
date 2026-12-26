namespace Nikse.SubtitleEdit.Forms.Options
{
    public sealed partial class Settings
    {
        private void InitializeBeta9PickerUi() => ClassicPickerUi.FilterInPlace(listBoxSubtitleFormats, textBoxFormatsSearch, () => listBoxSubtitleFormats.Items.Count);
    }
}
