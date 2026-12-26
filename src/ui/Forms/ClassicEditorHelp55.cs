using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public enum ClassicEditorHelpTopic55 { SyncToAudio, SyncAudioTrack, DialogueList }

    /// <summary>Offline help for the native Classic workflows, rather than Avalonia menu instructions.</summary>
    public sealed class ClassicEditorHelp55 : PositionAndSizeForm
    {
        public ClassicEditorHelp55(ClassicEditorHelpTopic55 topic)
        {
            UiUtil.PreInitialize(this);
            string title, text;
            switch (topic)
            {
                case ClassicEditorHelpTopic55.SyncToAudio:
                    title = ClassicEditor55Settings.L("Синхронизация субтитров со звуком", "Sync subtitle to audio");
                    text = ClassicEditor55Settings.L(
                        "Откройте нужные субтитры и видео. Выберите правильную аудиодорожку и создайте для неё осциллограмму. Анализ использует загруженный звук, а не распознавание речи.\n\n1. Укажите максимальный ожидаемый сдвиг в секундах.\n2. Включите «Проверить частоту кадров», если расхождение увеличивается к концу фильма.\n3. Нажмите «Анализировать» и дождитесь результата.\n4. Проверьте сдвиг, коэффициент, уверенность и времена в таблице.\n5. Нажмите «Применить», затем прослушайте начало, середину и конец видео. Изменение можно отменить обычным Undo.\n\nПри слабом совпадении проверьте язык дорожки и соответствие версии видео. Отмена закрывает окно без применения результата; во время анализа она останавливает операцию.",
                        "Open the subtitle and video, select the correct audio track and generate its waveform. Analysis uses the loaded audio, not speech recognition.\n\n1. Set the largest expected offset in seconds.\n2. Enable Detect frame-rate mismatch if the drift increases towards the end.\n3. Click Analyze and wait for the result.\n4. Review the offset, ratio, confidence and proposed times in the table.\n5. Click Apply, then check the beginning, middle and end of the video. Normal Undo reverses the timing change.\n\nFor a weak match, check the audio language and video edition. Cancel closes without applying a result; during analysis it stops the operation.");
                    break;
                case ClassicEditorHelpTopic55.SyncAudioTrack:
                    title = ClassicEditor55Settings.L("Синхронизация аудиодорожки", "Sync audio track");
                    text = ClassicEditor55Settings.L(
                        "Этот инструмент меняет временное смещение выбранной аудиодорожки в новом видеофайле. Тайминги субтитров он не меняет.\n\n1. Выберите дорожку по языку и названию.\n2. Укажите сдвиг в миллисекундах: положительный — звук позже, отрицательный — раньше.\n3. Задайте позицию предпросмотра в секундах рядом с хорошо видимой репликой.\n4. Нажмите «Предпросмотр 12 секунд» и оцените совпадение звука с видео. При необходимости измените сдвиг.\n5. Нажмите «Экспорт…» и сохраните новый файл MKV, MP4 или MOV.\n\nЭкспорт сдвигает только выбранную дорожку. Потоки копируются без смешивания и без замены исходника. Короткий предпросмотр перекодируется. Во время обработки кнопка закрытия отменяет операцию.",
                        "This tool changes the timing offset of one audio track in a new video file. It does not change subtitle timing.\n\n1. Choose the track by language and name.\n2. Enter an offset in milliseconds: positive plays audio later, negative earlier.\n3. Set Preview from second near a clearly visible line of dialogue.\n4. Click Preview 12 seconds and check audio against the video. Adjust the offset as needed.\n5. Click Export and save a new MKV, MP4 or MOV file.\n\nExport shifts only the selected track. Streams are copied without mixing and without replacing the input. The short preview is encoded. During processing, Close cancels the operation.");
                    break;
                case ClassicEditorHelpTopic55.DialogueList:
                    title = ClassicEditor55Settings.L("Экспорт списка реплик в CSV / XLSX", "Export a CSV / XLSX dialogue list");
                    text = ClassicEditor55Settings.L(
                        "Откройте Файл → Экспортировать в → CSV / XLSX: столбцы. Это таблица с отдельной строкой для каждой реплики, удобная для перевода и записи озвучки.\n\n1. В таблице задайте содержимое и заголовок каждого столбца. Стандартно включены начало, конец, текст и актёр.\n2. Добавьте нужные строки столбцов или удалите лишние. Стрелки вверх и вниз меняют их порядок.\n3. Выберите тайм-коды, секунды или миллисекунды и включите строку заголовка при необходимости.\n4. Нажмите «Сохранить…» и выберите CSV или Excel (*.xlsx).\n\nТекст, актёры, стили, слои и Forced берутся из открытых субтитров. Нужен хотя бы один допустимый столбец. Экспорт не изменяет исходные субтитры.",
                        "Open File → Export → CSV / XLSX: columns. The spreadsheet contains one row per cue, useful for translation or dialogue recording.\n\n1. Choose the field and header for each column. Start, end, text and actor are included initially.\n2. Add column rows or remove unwanted rows. The up/down arrows change their order.\n3. Choose time codes, seconds or milliseconds and enable a header row if needed.\n4. Click Save and choose CSV or Excel (*.xlsx).\n\nText, actors, styles, layers and Forced are taken from the open subtitle. At least one valid column is required. Export leaves the source subtitle unchanged.");
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(topic));
            }
            Text = title; Size = new Size(800, 620); MinimumSize = new Size(520, 360); StartPosition = FormStartPosition.CenterParent;
            var page = new RichTextBox { Name = "classicFeatureHelpText", Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = false, BorderStyle = BorderStyle.None, BackColor = UiUtil.BackColor, Text = text.Replace("\n", Environment.NewLine), Margin = new Padding(12), ScrollBars = RichTextBoxScrollBars.Vertical };
            var close = new Button { Text = LanguageSettings.Current.General.Close, DialogResult = DialogResult.Cancel, Dock = DockStyle.Bottom, Height = 35 };
            Controls.Add(page); Controls.Add(close); Padding = new Padding(12); AcceptButton = close; CancelButton = close; UiUtil.FixFonts(this);
        }
    }
}
