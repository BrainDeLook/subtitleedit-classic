using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Classic54Tests
{
    public class Classic55SaveDialogTests
    {
        private static readonly Type UiUtil = typeof(Nikse.SubtitleEdit.Forms.Main).Assembly.GetType("Nikse.SubtitleEdit.Logic.UiUtil");
        private static object Call(string name, params object[] args) => UiUtil.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);

        [Theory]
        [InlineData("Movie.en", ".sup", "Movie.en.sup")]
        [InlineData("test.hdr", "*.sup", "test.hdr.sup")]
        [InlineData("test...", "srt", "test.srt")]
        [InlineData("Movie.SRT", ".srt", "Movie.SRT")]
        [InlineData("movie", "*", "movie")]
        public void SavePickerExtensionMatchesSelectedType(string name, string extension, string expected)
        {
            Assert.Equal(expected, (string)Call("EnsureSaveExtension", name, new[] { extension }));
        }

        [Fact]
        public void SupportedAlternateExtensionIsRetained()
        {
            Assert.Equal("movie.xml", (string)Call("EnsureSaveExtension", "movie.xml", new[] { ".ttml", ".xml" }));
        }

        [Theory]
        [InlineData(1, "movie.hdr.sup")]
        [InlineData(2, "movie.hdr.xml")]
        public void ImageExportPickerUsesItsCurrentFilter(int index, string expected)
        {
            using (var dialog = new SaveFileDialog { Filter = "Blu-ray SUP|*.sup|TTML images|*.xml;*.ttml", FilterIndex = index, FileName = "movie.hdr" })
            {
                Call("EnforceSaveDialogExtension", dialog);
                Call("SaveDialogFileOk", dialog, new CancelEventArgs());
                Assert.Equal(expected, dialog.FileName);
            }
        }

        [Fact]
        public void FavoriteFormatIndexMatchesTheWriterAndActualFilter()
        {
            var oldFavorites = Configuration.Settings.General.FavoriteSubtitleFormats;
            try
            {
                var assa = new AdvancedSubStationAlpha();
                var srt = new SubRip();
                Configuration.Settings.General.FavoriteSubtitleFormats = assa.Name + ";" + srt.Name;
                using (var dialog = new SaveFileDialog())
                {
                    Call("SetSaveDialogFilter", dialog, srt);
                    var formats = ((System.Collections.Generic.IEnumerable<SubtitleFormat>)Call("GetSaveDialogFormats")).ToArray();
                    var filter = dialog.Filter.Split('|');
                    Assert.Equal(assa.Name, formats[0].Name);
                    Assert.Equal(srt.Name, formats[1].Name);
                    Assert.Equal(2, dialog.FilterIndex);
                    Assert.Equal(srt.Name, filter[(dialog.FilterIndex - 1) * 2]);
                    Assert.Equal(srt.Name, formats[dialog.FilterIndex - 1].Name);
                    for (var index = 0; index < formats.Length; index++)
                        Assert.Equal(formats[index].Name, filter[index * 2]);
                }
            }
            finally { Configuration.Settings.General.FavoriteSubtitleFormats = oldFavorites; }
        }

        [Fact]
        public void FileOkNormalizesToTheSelectedFilterInsteadOfTheInitialFormat()
        {
            using (var dialog = new SaveFileDialog())
            {
                Call("SetSaveDialogFilter", dialog, new SubRip());
                var formats = ((System.Collections.Generic.IEnumerable<SubtitleFormat>)Call("GetSaveDialogFormats")).ToArray();
                dialog.FilterIndex = Array.FindIndex(formats, format => format is AdvancedSubStationAlpha) + 1;
                dialog.FileName = Path.Combine(Path.GetTempPath(), "classic55-" + Guid.NewGuid().ToString("N") + ".en");
                var expected = dialog.FileName + ".ass";
                var args = new CancelEventArgs();
                Call("SaveDialogFileOk", dialog, args);
                Assert.False(args.Cancel);
                Assert.Equal(expected, dialog.FileName);
            }
        }
    }
}
