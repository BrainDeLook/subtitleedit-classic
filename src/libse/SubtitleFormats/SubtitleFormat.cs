using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace Nikse.SubtitleEdit.Core.SubtitleFormats
{
    public abstract class SubtitleFormat
    {
        public static bool SubtitleFormatsOrderChanged { get; set; }

        private static IList<SubtitleFormat> _allSubtitleFormats;
        private static IList<SubtitleFormat> _subtitleFormatsWithDefaultOrder;

        protected static readonly char[] SplitCharColon = { ':' };

        /// <summary>
        /// Text formats supported by Subtitle Edit
        /// </summary>
        public static IEnumerable<SubtitleFormat> AllSubtitleFormats
        {
            get
            {
                if (_allSubtitleFormats != null)
                {
                    if (SubtitleFormatsOrderChanged)
                    {
                        SubtitleFormatsOrderChanged = false;
                        _allSubtitleFormats = GetOrderedFormatsList(_subtitleFormatsWithDefaultOrder);
                    }

                    return _allSubtitleFormats;
                }

                _allSubtitleFormats = new List<SubtitleFormat>
                {
                    new SubRip(),
                    new AbcIViewer(),
                    new AdobeAfterEffectsFTME(),
                    new AudacityLabels(),
                    new MacCaption10(),
                    new AdobeEncore(),
                    new AdobeEncoreLineTabNewLine(),
                    new AdobeEncoreLineTabs(),
                    new AdobeEncoreTabs(),
                    new AdobeEncoreWithLineNumbers(),
                    new AdobeEncoreWithLineNumbersNtsc(),
                    new AdvancedSubStationAlpha(),
                    new AQTitle(),
                    new AvidCaption(),
                    new AvidCaptionDropFrame(),
                    new AvidDvd(),
                    new AvidLocationMarkers(),
                    new AwsTranscribeJson(),
                    new BelleNuitSubtitler(),
                    new Bilibili(),
                    new Cappella(),
                    new CaptionAssistant(),
                    new Captionate(),
                    new CaptionateMs(),
                    new CaraokeXml(),
                    new Csv(),
                    new Csv2(),
                    new Csv3(),
                    new Csv4(),
                    new Csv5(),
                    new CsvNuendo(),
                    new CsvDaVinci(),
                    new DCinemaInterop(),
                    new DCinemaSmpte2007(),
                    new DCinemaSmpte2010(),
                    new DCinemaSmpte2014(),
                    new DfxpBasic(),
                    new DigiBeta(),
                    new Drtic(),
                    new DvdStudioPro(),
                    new DvdStudioProSpaceOne(),
                    new DvdStudioProSpaceOneSemicolon(),
                    new DvdStudioProSpace(),
                    new DvdSubtitle(),
                    new DvdSubtitleSystem(),
                    new DvSubtitle(),
                    new Ebu(),
                    new Edius4Frames(),
                    new Edius4Ms(),
                    new EdiusMarkerList2Frames(),
                    new EdiusMarkerList2Ms(),
                    new EdiusMarkerList3Frames(),
                    new EdiusMarkerList3Ms(),
                    new Edl(),
                    new Eeg708(),
                    new ElrPrint(),
                    new ESubXf(),
                    new F4Text(),
                    new EZTSubtitlesProject(),
                    new F4Rtf(),
                    new F4Xml(),
                    new FabSubtitler(),
                    new FilmEditXml(),
                    new FinalCutProXml(),
                    new FinalCutProXXml(),
                    new FinalCutProXmlGap(),
                    new FinalCutProXmlName(),
                    new FinalCutProXCM(),
                    new FinalCutProXml13(),
                    new FinalCutProXml14(),
                    new FinalCutProXml14Text(),
                    new FinalCutProXml15(),
                    new FinalCutProXml16(),
                    new FinalCutProXml17(),
                    new FinalCutProXml18(),
                    new FinalCutProXml19(),
                    new FinalCutProXml110(),
                    new FinalCutProXml111(),
                    new FinalCutProTestXml(),
                    new FinalCutProTest2Xml(),
                    new FlashXml(),
                    new FLVCoreCuePoints(),
                    new Footage(),
                    new GooglePlayJson(),
                    new GpacTtxt(),
                    new Gremots(),
                    new HollyStarJson(),
                    new ImageLogicAutocaption(),
                    new InqScribe(),
                    new IssXml(),
                    new ItunesTimedText(),
                    new JacoSub(),
                    new JsonAeneas(),
                    new JsonTed(),
                    new Json(),
                    new JsonType2(),
                    new JsonType3(),
                    new JsonType4(),
                    new JsonType5(),
                    new JsonType6(),
                    new JsonType7(),
                    new JsonType8(),
                    new JsonType8b(),
                    new JsonType9(),
                    new JsonType10(),
                    new JsonType11(),
                    new JsonType12(),
                    new JsonType13(),
                    new JsonType14(),
                    new JsonType15(),
                    new JsonType16(),
                    new JsonType17(),
                    new JsonType18(),
                    new JsonType19(),
                    new JsonType20(),
                    new JsonType21(),
                    new JsonType22(),
                    new JsonType23(),
                    new KanopyHtml(),
                    new LambdaCap(),
                    new Lrc(),
                    new Lrc3DigitsMs(),
                    new LrcNoEndTime(),
                    new MacSub(),
                    new MagicVideoTitler(),
                    new MediaTransData(),
                    new MicroDvd(),
                    new MidwayInscriberCGX(),
                    new MPlayer2(),
                    new MsOfficeWorkbook(),
                    new NciTimedRollUpCaptions(),
                    new NetflixImsc11Japanese(),
                    new NetflixTimedText(),
                    new NinsightXml(),
                    new NVivoTranscript(),
                    new OgmChapters(),
                    new OpenDvt(),
                    new Oresme(),
                    new OresmeDocXDocument(),
                    new OtterAi(),
                    new Pe2(),
                    new PhoenixSubtitle(),
                    new PinnacleImpression(),
                    new PListCaption(),
                    new PodcastIndexer(),
                    new ProjectionSubtitleList(),
                    new QubeMasterImport(),
                    new QuickTimeText(),
                    new RealTime(),
                    new RhozetHarmonic(),
                    new Rtf1(),
                    new Rtf2(),
                    new RxMarker(),
                    new Sami(),
                    new SamiAvDicPlayer(),
                    new SamiModern(),
                    new SamiYouTube(),
                    new Scenarist(),
                    new ScenaristClosedCaptions(),
                    new ScenaristClosedCaptionsDropFrame(),
                    new SmartTitler(),
//                    new Smil30(),
                    new SmilTimesheetData(),
                    new SmpteTt2052(),
                    new SoftNiSub(),
                    new SoftNicolonSub(),
                    new SonyDVDArchitect(),
                    new SonyDVDArchitectExplicitDuration(),
                    new SonyDVDArchitectLineAndDuration(),
                    new SonyDVDArchitectLineDurationLength(),
                    new SonyDVDArchitectTabs(),
                    new SonyDVDArchitectWithLineNumbers(),
                    new Speechmatics(),
                    new Spruce(),
                    new SpruceWithSpace(),
                    new StructuredTitles(),
                    new SubStationAlpha(),
                    new SubtitleEditorProject(),
                    new SubUrbia(),
                    new SubViewer10(),
                    new SubViewer20(),
                    new SwiftInterchange2(),
                    new SwiftText(),
                    new SwiftTextLineNumber(),
                    new SwiftTextLineNOAndDur(),
                    new TimeXml(),
                    new TimeXml2(),
                    new TimedText10(),
                    new TimedText200604(),
                    new TimedText200604CData(),
                    new TimedText200604Ooyala(),
                    new TimedText(),
                    new TimedTextImsc11(),
                    new TimedTextNoNs(),
                    new TitleExchangePro(),
                    new Titra(),
                    new TmpegEncText(),
                    new TmpegEncAW5(),
                    new TmpegEncXml(),
                    new TMPlayer(),
                    new TranscriberXml(),
                    new Tmx14(),
                    new Tsv1(),
                    new Tsv2(),
                    new TurboTitler(),
                    new TwentyThreeJson(),
                    new TwentyThreeJsonEmbed(),
                    new TwentyThreeJsonEmbedWebSrt(),
                    new UniversalSubtitleFormat(),
                    new UTSubtitleXml(),
                    new Utx(),
                    new UtxFrames(),
                    new UleadSubtitleFormat(),
                    new VideoIndexerJson(),
                    new VocapiaSplit(),
                    new WebVTT(),
                    new WebVTTFileWithLineNumber(),
                    new WhisperRaw(),
                    new WhisperRaw2(),
                    new Xif(),
                    new Xmp(),
                    new YouTubeAnnotations(),
                    new YouTubeSbv(),
                    new YouTubeTranscript(),
                    new YouTubeTranscriptOneLine(),
                    new ZeroG(),
                    // new Idx(),
                    new UnknownSubtitle1(),
                    new UnknownSubtitle2(),
                    new UnknownSubtitle3(),
                    new UnknownSubtitle4(),
                    new UnknownSubtitle5(),
                    new UnknownSubtitle6(),
                    new UnknownSubtitle7(),
                    new UnknownSubtitle8(),
                    new UnknownSubtitle9(),
                    new UnknownSubtitle10(),
                    new UnknownSubtitle11(),
                    new UnknownSubtitle12(),
                    new UnknownSubtitle13(),
                    new UnknownSubtitle14(),
                    new UnknownSubtitle15(),
                    new UnknownSubtitle16(),
                    new UnknownSubtitle17(),
                    new UnknownSubtitle18(),
                    new UnknownSubtitle19(),
                    new UnknownSubtitle20(),
                    new UnknownSubtitle21(),
                    new UnknownSubtitle22(),
                    new UnknownSubtitle23(),
                    new UnknownSubtitle24(),
                    new UnknownSubtitle25(),
                    new UnknownSubtitle26(),
                    new UnknownSubtitle27(),
                    new UnknownSubtitle28(),
                    new UnknownSubtitle29(),
                    new UnknownSubtitle30(),
                    new UnknownSubtitle31(),
                    new UnknownSubtitle32(),
                    new UnknownSubtitle33(),
                    new UnknownSubtitle34(),
                    new UnknownSubtitle35(),
                    new UnknownSubtitle36(),
                    new UnknownSubtitle37(),
                    new UnknownSubtitle38(),
                    new UnknownSubtitle39(),
                    new UnknownSubtitle40(),
                    new UnknownSubtitle41(),
                    new UnknownSubtitle42(),
                    new UnknownSubtitle43(),
                    new UnknownSubtitle44(),
                    new UnknownSubtitle45(),
                    new UnknownSubtitle46(),
                    new UnknownSubtitle47(),
                    new UnknownSubtitle48(),
                    new UnknownSubtitle49(),
                    new UnknownSubtitle50(),
                    new UnknownSubtitle51(),
                    new UnknownSubtitle52(),
                    new UnknownSubtitle53(),
                    new UnknownSubtitle54(),
                    new UnknownSubtitle55(),
                    new UnknownSubtitle56(),
                    new UnknownSubtitle57(),
                    new UnknownSubtitle58(),
                    new UnknownSubtitle59(),
                    new UnknownSubtitle60(),
                    new UnknownSubtitle61(),
                    new UnknownSubtitle62(),
                    new UnknownSubtitle63(),
                    new UnknownSubtitle64(),
                    new UnknownSubtitle65(),
                    new UnknownSubtitle66(),
                    new UnknownSubtitle67(),
                    new UnknownSubtitle68(),
                    new UnknownSubtitle69(),
                    new UnknownSubtitle70(),
                    new UnknownSubtitle71(),
                    new UnknownSubtitle72(),
                    new UnknownSubtitle73(),
                    new UnknownSubtitle74(),
                    new UnknownSubtitle75(),
                    new UnknownSubtitle76(),
                    new UnknownSubtitle77(),
                    new UnknownSubtitle78(),
                    new UnknownSubtitle79(),
                    new UnknownSubtitle80(),
                    new UnknownSubtitle81(),
                    new UnknownSubtitle82(),
                    new UnknownSubtitle83(),
                    new UnknownSubtitle84(),
                    new UnknownSubtitle85(),
                    new UnknownSubtitle86(),
                    new UnknownSubtitle87(),
                    new UnknownSubtitle88(),
                    new UnknownSubtitle89(),
                    new UnknownSubtitle90(),
                    new UnknownSubtitle91(),
                    new UnknownSubtitle92(),
                    new UnknownSubtitle93(),
                    new UnknownSubtitle94(),
                    new UnknownSubtitle95(),
                    new UnknownSubtitle96(),
                    new UnknownSubtitle97(),
                    new UnknownSubtitle98(),
                    new UnknownSubtitle99(),
                    new UnknownSubtitle100(),
                    new UnknownSubtitle101(),
                    new UnknownSubtitle102(),
                    new UnknownSubtitle103(),
                    new UnknownSubtitle104(),
                    new UnknownSubtitle105(),
                    new UnknownSubtitle106(),
                    new UnknownSubtitle107(),
                    new UnknownSubtitle108(),
                };

                foreach (var pluginFileName in Configuration.GetPlugins())
                {
                    try
                    {
                        var assembly = System.Reflection.Assembly.Load(FileUtil.ReadAllBytesShared(pluginFileName));
                        foreach (var exportedType in assembly.GetExportedTypes())
                        {
                            try
                            {
                                var pluginObject = Activator.CreateInstance(exportedType);
                                if (pluginObject is SubtitleFormat po)
                                {
                                    _allSubtitleFormats.Insert(1, po);
                                }
                            }
                            catch
                            {
                                // ignored
                            }
                        }
                    }
                    catch
                    {
                        // ignored
                    }
                }

                _subtitleFormatsWithDefaultOrder = new List<SubtitleFormat>(_allSubtitleFormats);
                _allSubtitleFormats = GetOrderedFormatsList(_subtitleFormatsWithDefaultOrder);

                return _allSubtitleFormats;
            }
        }

        protected int _errorCount;

        public abstract string Extension
        {
            get;
        }

        public abstract string Name
        {
            get;
        }

        public virtual bool IsTimeBased => true;

        protected static bool AnyLineContains(List<string> lines, string value)
        {
            foreach (var line in lines)
            {
                if (line.Contains(value))
                {
                    return true;
                }
            }

            return false;
        }

        protected static string ConcatLines(List<string> lines) => string.Concat(lines);

        protected static bool StartsWithRtfHeader(List<string> lines)
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                return line.TrimStart().StartsWith("{\\rtf", StringComparison.Ordinal);
            }

            return false;
        }

        private double? _loadFrameRate;

        /// <summary>
        /// When true, a frame rate a file declares while loading (TTML ttp:frameRate, D-Cinema
        /// EditRate, EBU STL's header, ...) is kept on this instance only, in
        /// <see cref="DeclaredFrameRate"/>, and Configuration.Settings.General.CurrentFrameRate is
        /// never written - so several files can load at the same time
        /// (<see cref="ConcurrentSubtitleParser"/>). When false (the default) the declared frame rate
        /// is also written to CurrentFrameRate, as it always was, so File > Open picks it up.
        /// </summary>
        public bool KeepDeclaredFrameRateLocal { get; set; }

        /// <summary>
        /// The frame rate the last loaded file declared (or BatchSourceFrameRate), null if it
        /// declared none.
        /// </summary>
        public double? DeclaredFrameRate => _loadFrameRate;

        /// <summary>
        /// The frame rate to convert frames with while loading: the one the file declared (see
        /// <see cref="SetLoadFrameRate"/>), else Configuration.Settings.General.CurrentFrameRate.
        /// </summary>
        protected double LoadFrameRate => _loadFrameRate ?? Configuration.Settings.General.CurrentFrameRate;

        /// <summary>
        /// Call when the file being loaded declares its frame rate - use <see cref="LoadFrameRate"/>
        /// (not CurrentFrameRate) for the rest of the load.
        /// </summary>
        protected void SetLoadFrameRate(double frameRate)
        {
            _loadFrameRate = frameRate;
            if (!KeepDeclaredFrameRateLocal)
            {
                Configuration.Settings.General.CurrentFrameRate = frameRate;
            }
        }

        /// <summary>
        /// Call at the start of a load that may call <see cref="SetLoadFrameRate"/>, so a frame
        /// rate the previous file declared is not used for this one.
        /// </summary>
        protected void ResetLoadFrameRate()
        {
            _loadFrameRate = null;
        }

        protected static TimeCode DecodeTimeCodeFramesFourParts(string[] tokens, double frameRate)
        {
            if (tokens == null)
            {
                return new TimeCode();
            }

            if (tokens.Length != 4)
            {
                throw new InvalidOperationException();
            }

            if (tokens[0] == "--" && tokens[1] == "--" && tokens[2] == "--" && tokens[3] == "--")
            {
                return new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
            }

            if (tokens[0] == "-" && tokens[1] == "-" && tokens[2] == "-" && tokens[3] == "-")
            {
                return new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
            }

            return new TimeCode(int.Parse(tokens[0], CultureInfo.InvariantCulture), int.Parse(tokens[1], CultureInfo.InvariantCulture), int.Parse(tokens[2], CultureInfo.InvariantCulture), FramesToMillisecondsMax999(int.Parse(tokens[3], CultureInfo.InvariantCulture), frameRate));
        }

        protected static TimeCode DecodeTimeCodeFrames(string timestamp, char[] splitChars, double frameRate)
        {
            return DecodeTimeCodeFramesFourParts(timestamp.Split(splitChars, StringSplitOptions.RemoveEmptyEntries), frameRate);
        }

        public virtual bool StoresFrameNumbers => IsFrameBased;

        public bool IsFrameBased => !IsTimeBased;

        public string FriendlyName => $"{Name} ({Extension})";

        public int ErrorCount => _errorCount;

        public virtual bool IsMine(List<string> lines, string fileName) =>
            TryLoadAndDetect(new Subtitle(), lines, fileName, keep: false);

        internal virtual bool TryLoadAndDetect(Subtitle subtitle, List<string> lines, string fileName, bool keep)
        {
            var oldFrameRate = Configuration.Settings.General.CurrentFrameRate;
            var detected = false;
            try
            {
                LoadSubtitle(subtitle, lines, fileName);
                detected = subtitle.Paragraphs.Count > _errorCount;
                return detected;
            }
            finally
            {
                if (!keep || !detected)
                {
                    Configuration.Settings.General.CurrentFrameRate = oldFrameRate;
                }
            }
        }

        public abstract string ToText(Subtitle subtitle, string title);

        public abstract void LoadSubtitle(Subtitle subtitle, List<string> lines, string fileName);

        public bool IsVobSubIndexFile => Extension.Equals(".idx", StringComparison.Ordinal);

        public virtual void RemoveNativeFormatting(Subtitle subtitle, SubtitleFormat newFormat)
        {
        }

        protected static string JoinLines(List<string> lines) => string.Join(Environment.NewLine, lines);
        protected static string JoinLinesTrimmed(List<string> lines) => JoinLines(lines).Trim();

        public virtual SubtitleFormatLimits FormatLimits => null;

        /// <summary>Largest writable clock; extensible text formats override the legacy 99-hour ceiling.</summary>
        public virtual double MaxTimeCodeTotalMilliseconds => TimeCode.MaxTimeTotalMilliseconds;

        public virtual bool HasPositionSupport => false;

        public virtual List<string> AlternateNames => new List<string>();

        public virtual List<string> AlternateExtensions => new List<string>();

        public static int MillisecondsToFrames(double milliseconds)
        {
            return MillisecondsToFrames(milliseconds, Configuration.Settings.General.CurrentFrameRate);
        }

        public static int MillisecondsToFrames(double milliseconds, double frameRate)
        {
            return (int)Math.Round(milliseconds / (TimeCode.BaseUnit / GetTimeCodeFrameRate(frameRate)), MidpointRounding.AwayFromZero);
        }

        public static bool IsSmpteTimeCodeClock(double frameRate)
        {
            return Configuration.Settings.General.CurrentVideoIsSmpte &&
                   (Math.Abs(frameRate - 23.976) < 0.001 ||
                    Math.Abs(frameRate - 29.97) < 0.001 ||
                    Math.Abs(frameRate - 59.94) < 0.001);
        }

        /// <summary>
        /// The frame rate subtitle times and frame numbers convert with: the whole-number time code
        /// rate in SMPTE timing (see <see cref="IsSmpteTimeCodeClock"/>), otherwise the exact
        /// NTSC rate from <see cref="GetFrameForCalculation"/>.
        /// </summary>
        public static double GetTimeCodeFrameRate(double frameRate)
        {
            return IsSmpteTimeCodeClock(frameRate) ? Math.Round(frameRate) : GetFrameForCalculation(frameRate);
        }

        /// <summary>
        /// For formats that count frames with their own math (FCP 7 XML): the whole-number rate in
        /// SMPTE timing (see <see cref="IsSmpteTimeCodeClock"/>), otherwise <paramref name="frameRate"/>
        /// unchanged.
        /// </summary>
        public static double ToTimeCodeFrameRate(double frameRate)
        {
            return IsSmpteTimeCodeClock(frameRate) ? Math.Round(frameRate) : frameRate;
        }

        /// <summary>
        /// Final Cut Pro X stores real media time (a 23.976 frame is 1001/24000 s), but in SMPTE
        /// timing the subtitle's times are on the time code clock, 1.001 faster (see
        /// <see cref="IsSmpteTimeCodeClock"/>). Returns a copy on media time to write, or
        /// <paramref name="subtitle"/> itself when SMPTE timing is off.
        /// </summary>
        protected static Subtitle ToMediaTime(Subtitle subtitle)
        {
            if (!IsSmpteTimeCodeClock(Configuration.Settings.General.CurrentFrameRate))
            {
                return subtitle;
            }

            var copy = new Subtitle(subtitle, false);
            foreach (var p in copy.Paragraphs)
            {
                p.StartTime.TotalMilliseconds *= 1.001;
                p.EndTime.TotalMilliseconds *= 1.001;
            }

            return copy;
        }

        /// <summary>
        /// The reverse of <see cref="ToMediaTime"/> for a subtitle just read from media time.
        /// </summary>
        protected static void FromMediaTime(Subtitle subtitle)
        {
            if (!IsSmpteTimeCodeClock(Configuration.Settings.General.CurrentFrameRate))
            {
                return;
            }

            foreach (var p in subtitle.Paragraphs)
            {
                p.StartTime.TotalMilliseconds /= 1.001;
                p.EndTime.TotalMilliseconds /= 1.001;
            }
        }

        public static double GetFrameForCalculation(double frameRate)
        {
            if (Math.Abs(frameRate - 23.976) < 0.001)
            {
                return 24000.0 / 1001.0;
            }
            if (Math.Abs(frameRate - 29.97) < 0.001)
            {
                return 30000.0 / 1001.0;
            }
            if (Math.Abs(frameRate - 59.94) < 0.001)
            {
                return 60000.0 / 1001.0;
            }

            return frameRate;
        }

        public static int MillisecondsToFramesMaxFrameRate(double milliseconds)
        {
            var frames = (int)Math.Round(milliseconds / (TimeCode.BaseUnit / GetFrameForCalculation(Configuration.Settings.General.CurrentFrameRate)), MidpointRounding.AwayFromZero);
            if (frames >= Configuration.Settings.General.CurrentFrameRate)
            {
                frames = (int)(Configuration.Settings.General.CurrentFrameRate - 0.01);
            }

            return frames;
        }

        public static int FramesToMilliseconds(double frames)
        {
            return FramesToMilliseconds(frames, Configuration.Settings.General.CurrentFrameRate);
        }

        public static int FramesToMilliseconds(double frames, double frameRate)
        {
            return (int)Math.Round(frames * (TimeCode.BaseUnit / GetTimeCodeFrameRate(frameRate)), MidpointRounding.AwayFromZero);
        }

        public static int FramesToMillisecondsMax999(double frames) => FramesToMillisecondsMax999(frames, Configuration.Settings.General.CurrentFrameRate);

        public static int FramesToMillisecondsMax999(double frames, double frameRate)
        {
            var ms = (int)Math.Round(frames * (TimeCode.BaseUnit / GetFrameForCalculation(frameRate)), MidpointRounding.AwayFromZero);
            return Math.Min(ms, 999);
        }

        public virtual bool HasStyleSupport => false;

        public bool BatchMode { get; set; }
        public double? BatchSourceFrameRate { get; set; }

        public static string ToUtf8XmlString(XmlDocument xml, bool omitXmlDeclaration = false)
        {
            var settings = new XmlWriterSettings
            {
                Indent = true,
                OmitXmlDeclaration = omitXmlDeclaration,
            };
            var result = new StringBuilder();

            using (var xmlWriter = XmlWriter.Create(result, settings))
            {
                xml.Save(xmlWriter);
            }

            return result.ToString().Replace(" encoding=\"utf-16\"", " encoding=\"utf-8\"").Trim();
        }

        public virtual bool IsTextBased => true;

        protected static TimeCode DecodeTimeCodeFramesTwoParts(string[] tokens)
        {
            if (tokens == null)
            {
                return new TimeCode();
            }

            if (tokens.Length != 2)
            {
                throw new InvalidOperationException();
            }

            return new TimeCode(0, 0, int.Parse(tokens[0]), FramesToMillisecondsMax999(int.Parse(tokens[1])));
        }

        protected static TimeCode DecodeTimeCodeFramesFourParts(string[] tokens)
        {
            if (tokens == null)
            {
                return new TimeCode();
            }

            if (tokens.Length != 4)
            {
                throw new InvalidOperationException();
            }

            if (tokens[0] == "--" && tokens[1] == "--" && tokens[2] == "--" && tokens[3] == "--")
            {
                return new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
            }

            if (tokens[0] == "-" && tokens[1] == "-" && tokens[2] == "-" && tokens[3] == "-")
            {
                return new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
            }

            return new TimeCode(int.Parse(tokens[0], CultureInfo.InvariantCulture), int.Parse(tokens[1], CultureInfo.InvariantCulture), int.Parse(tokens[2], CultureInfo.InvariantCulture), FramesToMillisecondsMax999(int.Parse(tokens[3], CultureInfo.InvariantCulture)));
        }

        protected static TimeCode DecodeTimeCodeMsFourParts(string[] tokens)
        {
            if (tokens == null)
            {
                return new TimeCode();
            }

            if (tokens.Length != 4)
            {
                throw new InvalidOperationException();
            }

            return new TimeCode(int.Parse(tokens[0]), int.Parse(tokens[1]), int.Parse(tokens[2]), int.Parse(tokens[3]));
        }

        protected static TimeCode DecodeTimeCodeFrames(string timestamp, char[] splitChars)
        {
            return DecodeTimeCodeFramesFourParts(timestamp.Split(splitChars, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// Load subtitle type of 'formats' from file.
        /// </summary>
        /// <param name="formats">List of possible formats</param>
        /// <param name="fileName">Name of subtitle file</param>
        /// <param name="subtitle">Subtitle to load file into</param>
        /// <returns>The format of the file, null of not format match found</returns>
        public static SubtitleFormat LoadSubtitleFromFile(SubtitleFormat[] formats, string fileName, Subtitle subtitle)
        {
            if (formats == null || formats.Length == 0 || string.IsNullOrEmpty(fileName))
            {
                return null;
            }

            var list = new List<string>(File.ReadAllLines(fileName, LanguageAutoDetect.GetEncodingFromFile(fileName)));
            foreach (var subtitleFormat in formats)
            {
                if (subtitleFormat.IsMine(list, fileName))
                {
                    subtitleFormat.LoadSubtitle(subtitle, list, fileName);
                    return subtitleFormat;
                }
            }
            return null;
        }

        /// <summary>
        /// Load subtitle from a list of lines and a file name (the last can be null).
        /// </summary>
        /// <param name="lines">Text lines from subtitle file</param>
        /// <param name="fileName">Optional file name</param>
        /// <returns>Subtitle, null if format not recognized</returns>
        public static Subtitle LoadSubtitleFromLines(List<string> lines, string fileName)
        {
            if (lines == null || lines.Count == 0)
            {
                return null;
            }

            var subtitle = new Subtitle();
            foreach (var subtitleFormat in AllSubtitleFormats)
            {
                if (subtitleFormat.IsMine(lines, fileName))
                {
                    subtitleFormat.LoadSubtitle(subtitle, lines, fileName);
                    return subtitle;
                }
            }

            return null;
        }

        public static SubtitleFormat[] GetBinaryFormats(bool batchMode)
        {
            return new SubtitleFormat[]
            {
                new Ebu { BatchMode = batchMode },
                new Pac { BatchMode = batchMode },
                new PacUnicode(),
                new Cavena890 { BatchMode = batchMode },
                new Spt(),
                new CheetahCaption(),
                new CheetahCaptionOld(),
                new TSB4(),
                new Chk(),
                new Ayato(),
                new CapMakerPlus(),
                new Ultech130(),
                new NciCaption(),
                new AvidStl(),
                new WinCaps32(),
                new IsmtDfxp(),
                new Spt(),
                new Sptx(),
                new IaiSub(),
                new ELRStudioClosedCaption(),
                new CaptionsInc(),
                new TimeLineMvt(),
                new Cmaft(),
                new Pns(),
                new PlayCaptionsFreeEditor(),
                new VideoCdDat(),
            };
        }

        public static SubtitleFormat[] GetTextOtherFormats()
        {
            return new SubtitleFormat[]
            {
                new NkhCuePoints(),
                new DlDd(),
                new Ted20(),
                new Captionate(),
                new TimeLineAscii(),
                new TimeLineFootageAscii(),
                new TimedTextImage(),
                new FinalCutProImage(),
                new SpuImage(),
                new Dost(),
                new SeImageHtmlIndex(),
                new BdnXml(),
                new Wsb(),
                new JsonTypeOnlyLoad1(),
                new JsonTypeOnlyLoad2(),
                new JsonTypeOnlyLoad3(),
                new JsonTypeOnlyLoad4(),
                new JsonTypeOnlyLoad5(),
                new JsonTypeOnlyLoad6(),
                new TranscriptiveJson(),
                new KaraokeCdgCreatorText(),
                new VidIcelandic(),
                new JsonArchtime(),
                new Rdf1(),
                new CombinedXml(),
                new Fte(),
                new ClqttJson(),
            };
        }

        public static SubtitleFormat FromName(string formatName, SubtitleFormat defaultFormat)
        {
            var trimmedFormatName = formatName.Trim();
            foreach (var format in AllSubtitleFormats)
            {
                if (format.Name.Trim().Equals(trimmedFormatName, StringComparison.OrdinalIgnoreCase) ||
                    format.FriendlyName.Trim().Equals(trimmedFormatName, StringComparison.OrdinalIgnoreCase) ||
                    format.AlternateNames.Any(n => n.Equals(trimmedFormatName, StringComparison.OrdinalIgnoreCase)))
                {
                    return format;
                }
            }

            return defaultFormat;
        }

        private static IList<SubtitleFormat> GetOrderedFormatsList(IEnumerable<SubtitleFormat> unorderedFormatsList)
        {
            IEnumerable<SubtitleFormat> newSelectedFormats = new[] { Utilities.GetSubtitleFormatByFriendlyName(Configuration.Settings.General.DefaultSubtitleFormat) };
            if (!string.IsNullOrEmpty(Configuration.Settings.General.FavoriteSubtitleFormats))
            {
                newSelectedFormats = newSelectedFormats.Union(Configuration.Settings.General.FavoriteSubtitleFormats.Split(';').Select(formatName => Utilities.GetSubtitleFormatByFriendlyName(formatName)));
            }

            return newSelectedFormats.Union(unorderedFormatsList).ToList();
        }
    }
}
