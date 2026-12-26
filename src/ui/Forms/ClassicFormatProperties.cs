using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    internal sealed class ClassicFormatProperties : Form
    {
        private Action<XElement> _populateRosetta;

        internal string Header { get; private set; }

        internal static bool Supports(SubtitleFormat format) =>
            format is DvbTeletext || format is TmpegEncXml || format is TimedTextImscRosetta;

        internal ClassicFormatProperties(SubtitleFormat format, string header)
        {
            UiUtil.PreInitialize(this);
            Text = format.Name;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12), Dock = DockStyle.Fill };
            Controls.Add(grid);
            var ok = new Button { Text = LanguageSettings.Current.General.Ok, AutoSize = true };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            AcceptButton = ok;
            CancelButton = cancel;
            var settings = Configuration.Settings.SubtitleSettings;
            var inv = CultureInfo.InvariantCulture;
            var actions = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
            var error = new Label { ForeColor = Color.Firebrick, AutoSize = true };

            void Add(string caption, Control input)
            {
                var row = grid.RowCount++;
                grid.Controls.Add(new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = caption }, 0, row);
                input.Width = 220;
                grid.Controls.Add(input, 1, row);
            }

            NumericUpDown Number(string caption, string value, decimal min, decimal max, int digits, decimal step)
            {
                decimal.TryParse(value.Replace(',', '.'), NumberStyles.Number, inv, out var initial);
                var input = new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = digits,
                    Increment = step, Value = Math.Max(min, Math.Min(initial, max)) };
                Add(caption, input);
                return input;
            }

            if (format is DvbTeletext dvb)
            {
                var (page, language, impaired) = dvb.ResolveOptions(header);
                var number = Number(L("Страница", "Page"), page.ToString(inv), 100, 899, 0, 1);
                var code = new TextBox { Text = language };
                Add(L("Язык (ISO 639-2)", "Language (ISO 639-2)"), code);
                var hearing = new CheckBox { Checked = impaired, AutoSize = true, Text = L("Для слабослышащих", "Hearing impaired") };
                Add("", hearing);
                ok.Click += (_, _) =>
                {
                    if (!Regex.IsMatch(code.Text.Trim(), "^[a-zA-Z]{3}$"))
                    {
                        error.Text = L("Введите три буквы, например rus.", "Enter three letters, e.g. eng.");
                        return;
                    }
                    settings.DvbTeletextPage = (int)number.Value;
                    settings.DvbTeletextLanguage = code.Text.Trim().ToLowerInvariant();
                    settings.DvbTeletextHearingImpaired = hearing.Checked;
                    Header = DvbTeletext.CreateHeader(settings.DvbTeletextPage, settings.DvbTeletextLanguage, hearing.Checked);
                    DialogResult = DialogResult.OK;
                };
            }
            else if (format is TmpegEncXml)
            {
                var font = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Text = settings.TmpegEncXmlFontName };
                font.Items.AddRange(FontFamily.Families.Select(f => f.Name).ToArray());
                Add(L("Шрифт", "Font"), font);
                var height = Number(L("Высота шрифта", "Font height"), settings.TmpegEncXmlFontHeight, 0.04m, 1, 3, 0.001m);
                var x = Number(L("Смещение X", "Offset X"), settings.TmpegEncXmlOffsetX, -100, 100, 3, 0.001m);
                var y = Number(L("Смещение Y", "Offset Y"), settings.TmpegEncXmlOffsetY, -100, 100, 3, 0.001m);
                var bold = new CheckBox { AutoSize = true, Text = L("Полужирный", "Bold"), Checked = settings.TmpegEncXmlBold };
                Add("", bold);
                ok.Click += (_, _) =>
                {
                    if (string.IsNullOrWhiteSpace(font.Text))
                    {
                        error.Text = L("Укажите шрифт.", "Choose a font.");
                        return;
                    }
                    settings.TmpegEncXmlFontName = font.Text.Trim();
                    settings.TmpegEncXmlFontHeight = height.Value.ToString(inv);
                    settings.TmpegEncXmlOffsetX = x.Value.ToString(inv);
                    settings.TmpegEncXmlOffsetY = y.Value.ToString(inv);
                    settings.TmpegEncXmlBold = bold.Checked;
                    DialogResult = DialogResult.OK;
                };
            }
            else
            {
                var lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                lang.Items.Add(L("Автоопределение", "Auto-detect"));
                lang.Items.AddRange(RosettaLanguages.Split(' '));
                void SelectLanguage(string tag)
                {
                    if (string.IsNullOrEmpty(tag))
                    {
                        lang.SelectedIndex = 0;
                        return;
                    }

                    var index = lang.FindStringExact(tag);
                    lang.SelectedIndex = index >= 0 ? index : lang.Items.Add(tag);
                }

                SelectLanguage(settings.RosettaLanguage);
                Add(L("Язык", "Language"), lang);
                var size = Number(L("Размер шрифта (rh)", "Font size (rh)"), settings.RosettaFontSize.Replace("rh", ""), 1, 100, 1, 0.1m);
                var line = new TextBox { Text = settings.RosettaLineHeight };
                Add(L("Высота строки", "Line height"), line);

                void Populate(XElement root)
                {
                    var tag = (string)root.Attribute(XNamespace.Xml + "lang");
                    if (!string.IsNullOrEmpty(tag))
                    {
                        SelectLanguage(tag);
                    }

                    var style = TimedTextImscRosetta.DefaultStyle(root);
                    var rh = (string)style?.Attribute(TimedTextImscRosetta.Styling + "fontSize");
                    if (rh != null && rh.EndsWith("rh", StringComparison.Ordinal) &&
                        decimal.TryParse(rh.Substring(0, rh.Length - 2), NumberStyles.Float, inv, out var value))
                    {
                        size.Value = Math.Max(size.Minimum, Math.Min(size.Maximum, value));
                    }

                    line.Text = (string)style?.Attribute(TimedTextImscRosetta.Styling + "lineHeight") ?? line.Text;
                }

                _populateRosetta = Populate;
                var document = TimedTextImscRosetta.ReadHeader(header);
                if (document != null)
                {
                    Populate(document);
                }

                var import = new Button { AutoSize = true, Text = L("Импорт...", "Import...") };
                actions.Controls.Add(import);
                import.Click += (_, _) =>
                {
                    using var picker = new OpenFileDialog { Filter = "IMSC Rosetta (*.imscr)|*.imscr" };
                    if (picker.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }

                    try
                    {
                        if (!ImportRosetta(picker.FileName))
                        {
                            error.Text = L("Некорректный файл Rosetta.", "Invalid Rosetta file.");
                            return;
                        }
                        error.Text = "";
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };

                ok.Click += (_, _) =>
                {
                    var tag = lang.SelectedIndex == 0 ? "" : lang.Text;
                    var height = line.Text.Trim();
                    var fontSize = size.Value.ToString("0.#", inv) + "rh";
                    if (document != null)
                    {
                        var previous = document.ToString(SaveOptions.DisableFormatting);
                        document.SetAttributeValue(XNamespace.Xml + "lang", tag.Length == 0 ? null : tag);
                        var style = TimedTextImscRosetta.DefaultStyle(document);
                        style?.SetAttributeValue(TimedTextImscRosetta.Styling + "fontSize", fontSize);
                        var fontStyle = document.Descendants(TimedTextImscRosetta.Tt + "style")
                            .FirstOrDefault(e => (string)e.Attribute(XNamespace.Xml + "id") == "p_font1");
                        var lineHeight = height.Length == 0 ? null : height;
                        style?.SetAttributeValue(TimedTextImscRosetta.Styling + "lineHeight", lineHeight);
                        fontStyle?.SetAttributeValue(TimedTextImscRosetta.Styling + "lineHeight", lineHeight);
                        var updated = document.ToString(SaveOptions.DisableFormatting);
                        Header = updated == previous ? header : updated;
                    }

                    settings.RosettaLanguage = tag;
                    settings.RosettaFontSize = fontSize;
                    settings.RosettaLineHeight = height;
                    DialogResult = DialogResult.OK;
                };
            }

            grid.Controls.Add(error, 0, grid.RowCount++);
            grid.SetColumnSpan(error, 2);
            actions.Controls.AddRange(new Control[] { ok, cancel });
            grid.Controls.Add(actions, 1, grid.RowCount++);
            UiUtil.FixFonts(this);
        }

        internal bool ImportRosetta(string fileName)
        {
            var source = TimedTextImscRosetta.ReadHeader(File.ReadAllText(fileName), import: true);
            if (source == null || (TimedTextImscRosetta.DefaultStyle(source) == null && string.IsNullOrWhiteSpace((string)source.Attribute(XNamespace.Xml + "lang"))))
            {
                return false;
            }

            _populateRosetta(source);
            return true;
        }

        // Subtitle Edit 5.5 RC8 Rosetta BCP 47 list, in picker order.
        private const string RosettaLanguages =
            "aeb af af-NA af-ZA als am am-ET ar-AE ar-BH ar-DZ ar-EG ar-IQ ar-JO ar-KW ar-LB " +
            "ar-LY ar-MA ar-OM ar-QA ar-SA ar-SD ar-SY ar-TN ar-YE arb ars as-IN ase az-AZ azj " +
            "be be-BY bg bg-BG bi bi-VU bn-BD bn-IN bs bs-BA bzs ca-ES ca-FR ca-IT ca-valencia " +
            "ckb cmn cmn-CN cmn-SG cmn-TW cnr cnr-Latn cnr-ME crs crs-SC cs cs-CZ cy cy-GB da " +
            "da-DK da-GL de de-AT de-BE de-CH de-DE de-LI de-LU dv dv-MV dz dz-BT ekk el " +
            "el-CY el-GR en en-419 en-AE en-AG en-AI en-AS en-AU en-BB en-BE en-BM en-BW en-BZ en-CA " +
            "en-CC en-CK en-CM en-CX en-DG en-DK en-ER en-FJ en-FK en-FM en-GB en-GD en-GG en-GH en-GI " +
            "en-GM en-GU en-GY en-HK en-IE en-IL en-IN en-IO en-JE en-JM en-KE en-KI en-KN en-KY en-LC " +
            "en-LR en-LS en-MG en-MH en-MO en-MP en-MS en-MT en-MU en-MW en-MY en-NA en-NG en-NZ en-PG " +
            "en-PH en-PK en-PN en-PR en-PW en-RW en-SB en-SC en-SD en-SE en-SG en-SH en-SI en-SL en-SS " +
            "en-SX en-SZ en-TC en-TK en-TO en-TT en-TV en-TZ en-UG en-UM en-US en-VC en-VG en-VI en-VU " +
            "en-WS en-ZA en-ZM en-ZW es es-419 es-AR es-BO es-CL es-CO es-CR es-CU es-DO es-EC es-ES " +
            "es-GT es-HN es-MX es-NI es-PA es-PE es-PR es-PY es-SV es-US es-UY es-VE et-EE eu eu-ES " +
            "fa-AF fa-IR fi fi-FI fil fil-PH fj fj-FJ fo fo-DK fo-FO fr fr-BE fr-BF fr-BI " +
            "fr-BJ fr-CA fr-CD fr-CF fr-CG fr-CH fr-CI fr-CM fr-DJ fr-FR fr-GA fr-GF fr-GN fr-GP fr-HT " +
            "fr-LU fr-MA fr-MC fr-MG fr-ML fr-MQ fr-MR fr-MU fr-NC fr-NE fr-PF fr-RE fr-RW fr-SN fr-SY " +
            "fr-TD fr-TG fr-TN fr-VU fr-WF fr-YT fsl ga ga-IE gl gl-ES gu gu-IN he he-IL " +
            "hi hi-IN hif hif-FJ hr hr-HR hu hu-HU hu-RO hu-SK hy hy-AM id id-ID ig-NG " +
            "is is-IS it it-CH it-IT it-SM ja ja-Hira ja-Hira-JP ja-JP ja-Jpan ja-Jpan-JP ja-Kana ja-Kata-JP ka " +
            "ka-GE khk khk-Cyrl khk-Mong kk kk-KZ kl kl-GL km km-KH kmr kn kn-IN ko ko-KP " +
            "ko-KR ky ky-KG ky-Latn la lb lb-LU lg lg-UG lo lo-LA lt lt-LT lv-LV lvs " +
            "meu meu-PG mg-MG mk mk-MK ml ml-IN mn-MN mr mr-IN ms-BN ms-MY mt mt-MT my " +
            "my-MM na na-NR nan nan-TW nap nap-IT nb nb-NO ne-IN ne-NP nl nl-AW nl-BE nl-NL " +
            "nl-SR nn nn-NO no no-NO npi ny ny-MW oc-aranes pa pa-IN pa-PK pau pau-PW pes " +
            "pih pih-PN pl pl-PL pnb prs prs-AF ps-AF pt-AO pt-BR pt-CH pt-CV pt-GQ pt-GW pt-LU " +
            "pt-MO pt-MZ pt-PT pt-ST pt-TL rn rn-BI ro ro-MD ro-RO ru ru-BY ru-KG ru-KZ ru-MD " +
            "ru-RU ru-UA rw rw-RW sdh si si-LK sk sk-SK sl sl-SI sm sm-WS so so-SO " +
            "sq-AL sq-MK sr sr-BA sr-Latn sr-Latn-RS sr-ME sr-RS srn srn-SR ss ss-SZ st st-ZA sv " +
            "sv-FI sv-SE sw-CD sw-KE sw-TZ sw-UG swh swh-KE swh-TZ swl ta ta-IN ta-LK ta-MY ta-SG " +
            "te te-IN tg tg-Cyrl tg-TJ th th-TH ti ti-ER ti-ET tk tk-TM tl tl-PH tn " +
            "tn-BW to to-TO tpi tpi-PG tr tr-CY tr-TR ts ts-ZA tsq tvl tvl-TV ty ty-PF " +
            "uk uk-UA und ur ur-IN ur-PK uz uz-UZ vi vi-VN vls wo xh-ZA yi yo-BJ " +
            "yo-NG yue yue-HK zh zh-CN zh-HK zh-Hans-CN zh-Hans-SG zh-Hans-TW zh-Hant-HK zh-Hant-MO zh-Hant-TW zh-MO zh-SG zh-TW " +
            "zlm-SG zsm zu zu-ZA zxx";

        private static string L(string ru, string en) => ClassicLocalization.Text(ru, en);
    }
}


