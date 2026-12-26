using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic.SpeechToText;
namespace Nikse.SubtitleEdit.Logic.Plugins
{
    public sealed class ClassicBatchPlugin
    {
        public PluginManifest Manifest {get;private set;}
        public string Folder {get;private set;}
        public string LaunchPath {get;private set;}
        internal ClassicPluginCatalogEntry CatalogEntry { get; set; }
        public string DisplayName => CatalogEntry?.DisplayName(Manifest.Name) ?? Manifest.Name;
        public string DisplayDescription => CatalogEntry?.DisplayDescription(Manifest.Description) ?? Manifest.Description;
        public override string ToString()=>DisplayName+" · "+Manifest.Version;
        private static readonly JsonSerializerSettings Json=new JsonSerializerSettings{ContractResolver=new CamelCasePropertyNamesContractResolver(),Formatting=Formatting.Indented};
        public static ClassicBatchPlugin Load(string file) => Load(file, requireBatch: true);

        internal static ClassicBatchPlugin Load(string file, bool requireBatch)
        {
            var manifest=JsonConvert.DeserializeObject<PluginManifest>(File.ReadAllText(file),Json);
            if (manifest == null || manifest.ApiVersion != PluginConstants.ApiVersion || string.IsNullOrWhiteSpace(manifest.Name) || (requireBatch && !manifest.Batch))
                throw new InvalidDataException("The plugin does not support the requested plugin API.");
            var folder=Path.GetDirectoryName(Path.GetFullPath(file));var entry=string.Equals(manifest.Runtime, PluginConstants.RuntimeDotnet, StringComparison.OrdinalIgnoreCase)?manifest.Entry:manifest.Executables?.Windows;
            if(string.IsNullOrWhiteSpace(entry))throw new InvalidDataException("The plugin has no Windows executable.");
            var launch = ClassicPluginPaths.ResolveInside(folder, entry);
            if (!File.Exists(launch)) throw new InvalidDataException("The plugin executable is missing or outside its folder.");
            return new ClassicBatchPlugin{Manifest=manifest,Folder=folder,LaunchPath=launch};
        }
        public static List<ClassicBatchPlugin> Installed() => FindInstalled(requireBatch: true);

        internal static List<ClassicBatchPlugin> InstalledForEditor() => FindInstalled(requireBatch: false);

        internal static List<ClassicBatchPlugin> FindInstalled(bool requireBatch, string root = null)
        {
            root = root ?? Configuration.PluginsDirectory;
            var result=new List<ClassicBatchPlugin>();if(!Directory.Exists(root))return result;
            var catalog = ClassicPluginCatalog.Load(root);
            foreach (var file in ClassicPluginPaths.EnumerateManifests(root))
            {
                try
                {
                    var plugin = Load(file, requireBatch: false);
                    catalog.TryGetValue(plugin.Manifest.Name, out var catalogEntry);
                    plugin.CatalogEntry = catalogEntry;
                    if (!requireBatch || plugin.Manifest.Batch) result.Add(plugin);
                }
                catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
                { SeLogger.Error(ex, "Read plugin manifest"); }
            }
            return result;
        }
        private static readonly ConcurrentDictionary<string,SemaphoreSlim> Gates=new ConcurrentDictionary<string,SemaphoreSlim>(StringComparer.OrdinalIgnoreCase);
        public Task<Subtitle> Run(Subtitle source, SubtitleFormat format, string fileName, string requestType, CancellationToken cancel)
        {
            var request = new PluginRequest { RequestType = requestType, Subtitle = DescribeSubtitle(source, format, fileName) };
            return Run(source, request, cancel);
        }

        public static PluginSubtitle DescribeSubtitle(Subtitle source, SubtitleFormat format, string fileName) => new PluginSubtitle
        {
            Format = format.Name,
            FileName = fileName ?? string.Empty,
            Native = format.IsTextBased ? source.ToText(format) : string.Empty,
            SubRip = source.ToText(new SubRip()),
            Header = source.Header,
            Paragraphs = source.Paragraphs.Select(p => new PluginParagraph
            {
                StartMs = p.StartTime.TotalMilliseconds, EndMs = p.EndTime.TotalMilliseconds, Text = p.Text,
                Style = p.Extra, Actor = p.Actor, Language = p.Language, Region = p.Region, Effect = p.Effect,
                Extra = p.Extra, MarginL = p.MarginL, MarginR = p.MarginR, MarginV = p.MarginV, Layer = p.Layer,
                IsComment = p.IsComment, Forced = p.Forced, NewSection = p.NewSection, Bookmark = p.Bookmark,
                BookmarkColor = p.Bookmark == null ? 0 : Math.Min(Paragraph.BookmarkColorCount - 1, Math.Max(0, p.BookmarkColor)),
            }).ToList(),
        };

        internal async Task<Subtitle> Run(Subtitle source, PluginRequest request, CancellationToken cancel)
        {
            var gate=Gates.GetOrAdd(Folder,_=>new SemaphoreSlim(1,1));
            await gate.WaitAsync(cancel).ConfigureAwait(false);
            try { return await RunCore(source, request, cancel).ConfigureAwait(false); }
            finally{gate.Release();}
        }
        private async Task<Subtitle> RunCore(Subtitle source, PluginRequest request, CancellationToken cancel)
        {
            var temp=Path.Combine(Path.GetTempPath(),"SubtitleEdit-plugin-"+Guid.NewGuid().ToString("N"));
            var dataRoot = ClassicPluginPaths.ResolveInside(Configuration.DataDirectory, "ClassicPluginData");
            var data = dataRoot == null ? null : ClassicPluginPaths.ResolveInside(dataRoot, Path.GetFileName(Folder));
            var settingsPath = data == null ? null : ClassicPluginPaths.ResolveInside(data, "settings.json");
            if (settingsPath == null) throw new InvalidDataException("The plugin data folder must stay inside the application data directory.");
            Directory.CreateDirectory(data);
            JObject settings=null;if(File.Exists(settingsPath))settings=JObject.Parse(File.ReadAllText(settingsPath));
            request.ResponseFilePath = Path.Combine(temp, PluginConstants.ResponseFileName);
            request.TempDirectory = temp;
            request.PluginDataDirectory = data;
            request.UiLanguage = Configuration.Settings.General.Language;
            request.Theme = Configuration.Settings.General.UseDarkTheme ? "Dark" : "Light";
            request.SeVersion = typeof(ClassicBatchPlugin).Assembly.GetName().Version.ToString();
            request.Settings = settings?["settings"];
            request.SettingsVersion = (int?)settings?["version"];
            if (request.FrameRate <= 0) request.FrameRate = Configuration.Settings.General.CurrentFrameRate;
            var rules=Configuration.Settings.General;
            request.Rules=new PluginRules{SubtitleMinimumDisplayMilliseconds=rules.SubtitleMinimumDisplayMilliseconds,SubtitleMaximumDisplayMilliseconds=rules.SubtitleMaximumDisplayMilliseconds,SubtitleMaximumCharactersPerSeconds=rules.SubtitleMaximumCharactersPerSeconds,SubtitleOptimalCharactersPerSeconds=rules.SubtitleOptimalCharactersPerSeconds,SubtitleLineMaximumLength=rules.SubtitleLineMaximumLength,MaxNumberOfLines=rules.MaxNumberOfLines,MinimumMillisecondsBetweenLines=rules.MinimumMillisecondsBetweenLines,MinimumFramesBetweenLines=rules.MinimumFramesBetweenLines ?? SubtitleFormat.MillisecondsToFrames(rules.ConfiguredMinimumGapMilliseconds),UseFrameMode=rules.UseTimeFormatHHMMSSFF || rules.UseAbsoluteFrameNumbers};
            request.ThemeColors = GetThemeColors(rules.UseDarkTheme, UiUtil.BackColor, UiUtil.ForeColor,
                System.Drawing.Color.FromArgb(ClassicEditor55Settings.Load().BookmarkColors[0]));
            try
            {
                Directory.CreateDirectory(temp);
                var requestPath=Path.Combine(temp,PluginConstants.RequestFileName);File.WriteAllText(requestPath,JsonConvert.SerializeObject(request,Json),new UTF8Encoding(false));
                var dotnet=string.Equals(Manifest.Runtime, PluginConstants.RuntimeDotnet, StringComparison.OrdinalIgnoreCase);var start=new ProcessStartInfo(dotnet?"dotnet":LaunchPath,(dotnet?ClassicSpeechRunner.Quote(LaunchPath)+" ":"")+ClassicSpeechRunner.Quote(requestPath)){WorkingDirectory=Folder};
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
                { timeout.CancelAfter(TimeSpan.FromMinutes(10));await ClassicSpeechRunner.RunProcessAsync(start,timeout.Token,null).ConfigureAwait(false); }
                if(!File.Exists(request.ResponseFilePath))throw new InvalidDataException("Plugin produced no response.");
                var response=JsonConvert.DeserializeObject<PluginResponse>(File.ReadAllText(request.ResponseFilePath),Json);
                if(response==null || response.ApiVersion!=PluginConstants.ApiVersion)throw new InvalidDataException("Invalid plugin response version.");
                var editorRequest = request.RequestType == PluginConstants.RequestTypeRun;
                if (response.Status == PluginConstants.StatusCancelled) return editorRequest ? source : new Subtitle(source, false);
                if(response.Status!=PluginConstants.StatusOk)throw new InvalidDataException(response.Message ?? "Plugin returned an error.");
                var result=new Subtitle(source,false);
                if(request.RequestType!=PluginConstants.RequestTypeConfigure && response.Subtitle!=null)
                {
                    var output=response.Subtitle;
                    if(output.Paragraphs!=null)
                    {
                        result.Paragraphs.Clear();foreach(var p in output.Paragraphs)
                        {
                            if(p==null || double.IsNaN(p.StartMs) || double.IsInfinity(p.StartMs) || double.IsNaN(p.EndMs) || double.IsInfinity(p.EndMs) || p.StartMs<0 || p.EndMs<p.StartMs || p.Text==null)throw new InvalidDataException("Plugin returned an invalid subtitle line.");
                            result.Paragraphs.Add(new Paragraph(p.Text, p.StartMs, p.EndMs)
                            {
                                Extra = p.Style ?? p.Extra, Actor = p.Actor, Language = p.Language, Region = p.Region,
                                Effect = p.Effect, MarginL = p.MarginL, MarginR = p.MarginR, MarginV = p.MarginV,
                                Layer = p.Layer, IsComment = p.IsComment, Forced = p.Forced, NewSection = p.NewSection,
                                Bookmark = p.Bookmark, BookmarkColor = p.Bookmark == null ? 0 : Math.Min(Paragraph.BookmarkColorCount - 1, Math.Max(0, p.BookmarkColor)),
                            });
                        }
                        if(output.Header!=null)result.Header=output.Header;result.Renumber();
                    }
                    else if(!string.IsNullOrEmpty(output.Native))
                    {
                        var outputFormat=SubtitleFormat.FromName(output.Format,null);
                        if(outputFormat==null || !outputFormat.IsTextBased)throw new InvalidDataException("Plugin returned an unsupported text format.");
                        result = new Subtitle { OriginalFormat = outputFormat };
                        outputFormat.LoadSubtitle(result, output.Native.SplitToLines(), request.Subtitle.FileName);
                        if(result.Paragraphs.Count==0 && source.Paragraphs.Count>0)throw new InvalidDataException("Plugin returned unreadable subtitles.");
                    }
                }
                cancel.ThrowIfCancellationRequested();
                if(response.Settings!=null)
                {
                    var pending=settingsPath+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{File.WriteAllText(pending,new JObject{["settings"]=response.Settings,["version"]=response.SettingsVersion}.ToString());if(File.Exists(settingsPath))File.Replace(pending,settingsPath,null);else File.Move(pending,settingsPath);}
                    finally{if(File.Exists(pending))File.Delete(pending);}
                }
                return editorRequest && response.Subtitle == null ? source : result;
            }
            finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }

        internal static PluginThemeColors GetThemeColors(bool dark, System.Drawing.Color background, System.Drawing.Color foreground, System.Drawing.Color bookmark)
        {
            static string Opaque(System.Drawing.Color color) => $"#FF{color.R:X2}{color.G:X2}{color.B:X2}";
            static System.Drawing.Color Lift(System.Drawing.Color color, int delta) => System.Drawing.Color.FromArgb(
                Math.Min(255, color.R + delta), Math.Min(255, color.G + delta), Math.Min(255, color.B + delta));

            return new PluginThemeColors
            {
                IsDark = dark,
                BackgroundColor = Opaque(background),
                ForegroundColor = Opaque(foreground),
                AccentColor = "#FF0078D4",
                BackgroundColorLighter = Opaque(Lift(background, 12)),
                BackgroundColorHeader = Opaque(Lift(background, 24)),
                BookmarkColor = Opaque(bookmark),
            };
        }
    }
}
