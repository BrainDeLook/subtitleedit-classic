using System;

namespace Nikse.SubtitleEdit.Core.Common
{
    public sealed class VideoStartTimeCode
    {
        public string Text { get; }
        public TimeSpan Offset { get; }

        public VideoStartTimeCode(string text, TimeSpan offset)
        {
            Text = text;
            Offset = offset;
        }
    }
}
