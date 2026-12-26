using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Plugins;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class PluginsGet : Form
    {
        private List<PluginInfoItem> _downloadList;
        private readonly LanguageStructure.PluginsGet _language;
        private List<PluginInfoItem> _pluginUpdates;
        private bool _fetchingData;
        private readonly CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private CancellationTokenSource _downloadCancellation;
        private bool _closeAfterOperation;
        private readonly ProgressBar _downloadProgress = new ProgressBar { Name = "pluginDownloadProgress", Visible = false };
        private readonly Button _cancelDownload = new Button { Name = "cancelPluginDownload", Visible = false, AutoSize = true };

        public PluginsGet()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            _language = LanguageSettings.Current.PluginsGet;
            Text = _language.Title;
            tabPageInstalledPlugins.Text = _language.InstalledPlugins;
            tabPageGetPlugins.Text = _language.GetPlugins;

            buttonDownload.Text = _language.Download;
            buttonRemove.Text = _language.Remove;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            linkLabelOpenPluginFolder.Text = _language.OpenPluginsFolder;
            labelDescription1.Text = _language.GetPluginsInfo1;
            labelClickDownload.Text = _language.GetPluginsInfo2;

            columnHeaderName.Text = LanguageSettings.Current.General.Name;
            columnHeaderDescription.Text = _language.Description;
            columnHeaderVersion.Text = _language.Version;
            columnHeaderDate.Text = _language.Date;

            columnHeaderInsName.Text = LanguageSettings.Current.General.Name;
            columnHeaderInsDescription.Text = _language.Description;
            columnHeaderInsVersion.Text = _language.Version;
            columnHeaderInsType.Text = _language.Type;

            labelShortcutsSearch.Text = LanguageSettings.Current.General.Search;
            labelShortcutsSearch.Left = textBoxSearch.Left - labelShortcutsSearch.Width - 9;
            buttonSearchClear.Text = LanguageSettings.Current.DvdSubRip.Clear;

            buttonUpdateAll.Visible = false;
            var progressTitle = ClassicLocalization.Text("Загрузка", "Download");
            columnHeaderDescription.Width -= 76;
            columnHeaderInsDescription.Width -= 76;
            listViewGetPlugins.Columns.Add(progressTitle, 76);
            listViewInstalledPlugins.Columns.Add(progressTitle, 76);
            InitializeDownloadProgress();
            FormClosing += (sender, args) =>
            {
                if (!_fetchingData && _downloadCancellation == null) return;
                _closeAfterOperation = true;
                _cancellationTokenSource.Cancel();
                args.Cancel = true;
            };
            Disposed += (_, _) => _cancellationTokenSource.Dispose();
        }

        public static string PluginXmlFileUrl = "https://raw.github.com/SubtitleEdit/plugins/master/Plugins4.xml";
        public bool UpdateAll { get; set; }

        private static string GetPluginFolder()
        {
            var pluginsFolder = Configuration.PluginsDirectory;
            if (!Directory.Exists(pluginsFolder))
            {
                try
                {
                    Directory.CreateDirectory(pluginsFolder);
                }
                catch (Exception exception)
                {
                    MessageBox.Show($"Unable to create plugin folder {pluginsFolder}: {exception.Message}");
                    return null;
                }
            }

            return pluginsFolder;
        }

        private async Task GetAndShowAllPluginInfo()
        {
            if (_fetchingData) return;
            _fetchingData = true;
            ChangeControlsState(false);
            labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
            try
            {
                var installedPlugins = new InstalledPluginMetadataProvider().GetPlugins();
                await ShowOnlinePlugins(installedPlugins);
            }
            catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _fetchingData = false;
                ChangeControlsState(true);
                if (_closeAfterOperation) Close();
            }
        }

        private async Task ShowOnlinePlugins(IEnumerable<PluginInfoItem> installedPlugins)
        {
            var token = _cancellationTokenSource.Token;
            var refresh = ClassicPluginCatalog.Refresh(Configuration.PluginsDirectory, token);
            var legacy = new OnlinePluginMetadataProvider(PluginXmlFileUrl).GetPluginsAsync(token);
            try
            {
                await Task.WhenAll(refresh, legacy);
            }
            catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is WebException || ex is System.Xml.XmlException || ex is Newtonsoft.Json.JsonException)
            {
                SeLogger.Error(ex, "Refresh plugin catalogs");
            }

            token.ThrowIfCancellationRequested();
            var catalog = refresh.Status == TaskStatus.RanToCompletion
                ? await refresh
                : ClassicPluginCatalog.Load(Configuration.PluginsDirectory);
            _downloadList = legacy.Status == TaskStatus.RanToCompletion
                ? (await legacy).ToList()
                : new List<PluginInfoItem>();
            listViewGetPlugins.BeginUpdate();
            _pluginUpdates = new List<PluginInfoItem>();
            try
            {
                _downloadList.AddRange(catalog.Values.Where(entry => !string.IsNullOrWhiteSpace(entry.WindowsDownload)).Select(entry => new PluginInfoItem
                {
                    Name = entry.Name,
                    Text = entry.DisplayName(entry.Name),
                    Description = entry.DisplayDescription(entry.Description),
                    Version = entry.Version ?? string.Empty,
                    Date = entry.Date,
                    Url = entry.WindowsDownload,
                    IsExternal = true,
                    ExternalCatalogEntry = entry,
                }));

                var installed = installedPlugins.ToList();
                foreach (var plugin in installed.Where(plugin => plugin.IsExternal))
                {
                    if (catalog.TryGetValue(plugin.Name, out var entry))
                    {
                        plugin.Text = entry.DisplayName(plugin.Text);
                        plugin.Description = entry.DisplayDescription(plugin.Description);
                    }
                }

                ShowInstalledPlugins(installed);
                LoadAvailablePlugins(installed, _downloadList);
                ShowAvailablePlugins();
            }
            finally
            {
                listViewGetPlugins.EndUpdate();
            }

            UpdateAvailability();
        }

        private void UpdateAvailability()
        {
            buttonUpdateAll.Visible = _pluginUpdates.Count > 0;
            if (buttonUpdateAll.Visible)
            {
                buttonUpdateAll.BackColor = Configuration.Settings.General.UseDarkTheme ? Color.Green : Color.LightGreen;
                if (LanguageSettings.Current.PluginsGet.UpdateAllX != null)
                {
                    buttonUpdateAll.Text = string.Format(LanguageSettings.Current.PluginsGet.UpdateAllX, _pluginUpdates.Count);
                }
                else
                {
                    buttonUpdateAll.Text = LanguageSettings.Current.PluginsGet.UpdateAll;
                }
            }
        }

        private void LoadAvailablePlugins(IEnumerable<PluginInfoItem> installedPlugins, IEnumerable<PluginInfoItem> onlinePlugins)
        {
            var updates = PluginUpdateChecker.GetAvailableUpdates(installedPlugins, onlinePlugins.ToArray());
            foreach (ListViewItem installed in listViewInstalledPlugins.Items)
            {
                var update = updates.FirstOrDefault(p => ReferenceEquals(p.InstalledPlugin, installed.Tag));
                if (update != null)
                {
                    installed.BackColor = Configuration.Settings.General.UseDarkTheme ? Color.IndianRed : Color.LightPink;
                    installed.SubItems[1].Text = $"{_language.UpdateAvailable} {installed.SubItems[1].Text}";
                    buttonUpdateAll.Visible = true;
                    _pluginUpdates.Add(update.OnlinePlugin);
                }
            }
        }

        private void ShowAvailablePlugins()
        {
            if (_downloadList == null)
            {
                return;
            }

            var search = textBoxSearch.Text.Length > 1;
            var searchText = textBoxSearch.Text;
            listViewGetPlugins.BeginUpdate();
            if (listViewGetPlugins.Items.Count > 0)
            {
                listViewGetPlugins.Items.Clear();
            }

            foreach (var plugin in _downloadList)
            {
                if (!search ||
                    plugin.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                    plugin.Text.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                    plugin.Description.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                    plugin.Version.ToString(CultureInfo.InvariantCulture).Contains(searchText, StringComparison.OrdinalIgnoreCase))
                {
                    var item = new ListViewItem(plugin.Text) { Tag = plugin };
                    item.SubItems.Add(plugin.Description);
                    item.SubItems.Add(plugin.Version.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add(plugin.Date);
                    item.SubItems.Add(string.Empty);
                    listViewGetPlugins.Items.Add(item);
                }
            }

            listViewGetPlugins.EndUpdate();
        }

        private void ShowInstalledPlugins(IEnumerable<PluginInfoItem> installedPlugins)
        {
            listViewInstalledPlugins.BeginUpdate();
            listViewInstalledPlugins.Items.Clear();
            foreach (var pluginInfo in installedPlugins)
            {
                var item = new ListViewItem(pluginInfo.IsExternal ? pluginInfo.Text : pluginInfo.Name) { Tag = pluginInfo };
                item.SubItems.Add(pluginInfo.Description);
                item.SubItems.Add(pluginInfo.Version.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(pluginInfo.ActionType);
                item.SubItems.Add(string.Empty);
                listViewInstalledPlugins.Items.Add(item);
            }
            listViewInstalledPlugins.EndUpdate();
        }

        private void InitializeDownloadProgress()
        {
            SuspendLayout();
            tabControlPlugins.Height -= 44;
            const AnchorStyles footer = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            labelPleaseWait.Parent = this;
            labelPleaseWait.AutoSize = false;
            labelPleaseWait.AutoEllipsis = true;
            labelPleaseWait.Anchor = footer;
            labelPleaseWait.SetBounds(tabControlPlugins.Left, tabControlPlugins.Bottom + 5, ClientSize.Width - 155, 18);
            _downloadProgress.Anchor = footer;
            _downloadProgress.SetBounds(labelPleaseWait.Left, labelPleaseWait.Bottom + 2, labelPleaseWait.Width, 10);
            _cancelDownload.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            _cancelDownload.Text = LanguageSettings.Current.General.Cancel;
            _cancelDownload.MinimumSize = new Size(buttonOK.Width, 0);
            _cancelDownload.Location = new Point(buttonOK.Right - _cancelDownload.GetPreferredSize(Size.Empty).Width, labelPleaseWait.Top);
            _cancelDownload.Click += (_, _) => _downloadCancellation?.Cancel();
            Controls.Add(_downloadProgress);
            Controls.Add(_cancelDownload);
            ResumeLayout();
        }

        private async void buttonDownload_Click(object sender, EventArgs e)
        {
            if (listViewGetPlugins.SelectedItems.Count != 0)
            {
                await DownloadPlugins(new[] { (PluginInfoItem)listViewGetPlugins.SelectedItems[0].Tag }, false);
            }
        }

        private async Task DownloadPlugins(IReadOnlyList<PluginInfoItem> plugins, bool updateAll)
        {
            if (_downloadCancellation != null || _fetchingData || plugins.Count == 0) return;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token);
            _downloadCancellation = cancellation;
            var token = cancellation.Token;
            ChangeControlsState(false);
            _downloadProgress.Visible = _cancelDownload.Visible = true;
            _downloadProgress.Value = 0;
            var failures = new List<string>();
            var updated = 0;
            try
            {
                for (var index = 0; index < plugins.Count; index++)
                {
                    token.ThrowIfCancellationRequested();
                    var plugin = plugins[index];
                    var position = index;
                    var rows = listViewGetPlugins.Items.Cast<ListViewItem>()
                        .Concat(listViewInstalledPlugins.Items.Cast<ListViewItem>())
                        .Where(row =>
                        {
                            var shown = (PluginInfoItem)row.Tag;
                            return ReferenceEquals(shown, plugin) ||
                                !string.IsNullOrEmpty(plugin.Name) && string.Equals(shown.Name, plugin.Name, StringComparison.OrdinalIgnoreCase);
                        })
                        .ToArray();
                    var reporting = true;
                    var completedFraction = 0f;
                    void Report(float fraction)
                    {
                        if (!reporting || !ReferenceEquals(_downloadCancellation, cancellation)) return;
                        completedFraction = Math.Max(completedFraction, Math.Min(1, fraction));
                        var percent = (int)Math.Round(completedFraction * 100);
                        foreach (var row in rows)
                        {
                            row.SubItems[4].Text = percent.ToString(CultureInfo.CurrentCulture) + "%";
                        }
                        _downloadProgress.Value = (int)Math.Round((position + completedFraction) * 100 / plugins.Count);
                        labelPleaseWait.Text = updateAll ? $"{position + 1}/{plugins.Count} · {plugin.Text} · {percent}%" : $"{plugin.Text} · {percent}%";
                    }

                    Report(0);
                    try
                    {
                        if (!Uri.TryCreate(plugin.Url, UriKind.Absolute, out var downloadUri) ||
                            downloadUri.Scheme != Uri.UriSchemeHttps)
                        {
                            throw new InvalidDataException(ClassicLocalization.Text("Для загрузки плагина нужен адрес HTTPS.", "The plugin download requires an HTTPS URL."));
                        }

                        using var httpClient = DownloaderFactory.MakeHttpClient();
                        var package = Path.Combine(Path.GetTempPath(), "se-plugin-" + Guid.NewGuid().ToString("N") + ".zip");
                        using var download = new FileStream(package, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
                        await httpClient.DownloadAsync(downloadUri.AbsoluteUri, download, new Progress<float>(Report), token);
                        token.ThrowIfCancellationRequested();
                        Report(1);
                        await InstallPlugin(download, plugin, token);
                        updated++;
                    }
                    catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is WebException || ex is InvalidOperationException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is Newtonsoft.Json.JsonException)
                    {
                        failures.Add(plugin.Text + " · " + ex.Message);
                        SeLogger.Error(ex, "Install plugin");
                    }
                    finally
                    {
                        reporting = false;
                        foreach (var row in rows)
                        {
                            row.SubItems[4].Text = string.Empty;
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            finally
            {
                _downloadCancellation = null;
                _downloadProgress.Visible = _cancelDownload.Visible = false;
                ChangeControlsState(true);
            }

            if (_closeAfterOperation)
            {
                Close();
                return;
            }

            if (updated > 0)
            {
                var installed = new InstalledPluginMetadataProvider().GetPlugins().ToList();
                ShowInstalledPlugins(installed);
                _pluginUpdates.Clear();
                buttonUpdateAll.Visible = false;
                LoadAvailablePlugins(installed, _downloadList);
                UpdateAvailability();
            }

            labelPleaseWait.Text = token.IsCancellationRequested
                ? ClassicLocalization.Text("Загрузка отменена", "Download cancelled")
                : updateAll ? string.Format(_language.XPluginsUpdated, updated)
                : updated > 0 ? string.Format(_language.PluginXDownloaded, plugins[0].Text) : string.Empty;
            if (failures.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, failures), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private Task InstallPlugin(Stream download, PluginInfoItem plugin, CancellationToken token)
        {
            if (download.Length == 0)
                throw new InvalidDataException(ClassicLocalization.Text("Загружен пустой файл", "The downloaded file is empty"));

            var folder = GetPluginFolder();
            if (folder == null) return Task.FromException(new IOException("Unable to open the plugins folder."));
            download.Position = 0;
            return Task.Run(() =>
            {
                if (plugin.IsExternal)
                {
                    ClassicPluginCatalog.Install(folder, download, plugin.ExternalCatalogEntry, token);
                    return;
                }

                using var zip = ZipExtractor.Open(download);
                foreach (var entry in zip.ReadCentralDir())
                {
                    token.ThrowIfCancellationRequested();
                    var destination = ClassicPluginPaths.ResolveInside(folder, Path.GetFileName(entry.FilenameInZip));
                    if (destination == null) throw new InvalidDataException("Invalid legacy plugin file name.");
                    var staged = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        if (!zip.ExtractFile(entry, staged)) throw new InvalidDataException("Unable to extract a legacy plugin file.");
                        if (File.Exists(destination)) File.Replace(staged, destination, null);
                        else File.Move(staged, destination);
                    }
                    finally
                    {
                        File.Delete(staged);
                    }
                }
            }, token);
        }

        private void ChangeControlsState(bool enable)
        {
            if (enable) labelPleaseWait.Text = string.Empty;
            buttonOK.Enabled = buttonDownload.Enabled = buttonRemove.Enabled = buttonUpdateAll.Enabled = enable;
            listViewGetPlugins.Enabled = listViewInstalledPlugins.Enabled = textBoxSearch.Enabled = enable;
        }

        private void linkLabelOpenDictionaryFolder_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            UiUtil.OpenFolder(GetPluginFolder());
        }

        private async void PluginsGet_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (_downloadCancellation == null) DialogResult = DialogResult.Cancel;
                else _downloadCancellation.Cancel();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#plugins");
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5 && !_fetchingData && _downloadCancellation == null)
            {
                await GetAndShowAllPluginInfo();
            }
        }

        private void PluginsGet_ResizeEnd(object sender, EventArgs e)
        {
            listViewGetPlugins.AutoSizeLastColumn();
            listViewInstalledPlugins.AutoSizeLastColumn();
        }

        private async void PluginsGet_Shown(object sender, EventArgs e)
        {
            await GetAndShowAllPluginInfo();
            if (IsDisposed || _closeAfterOperation) return;
            PluginsGet_ResizeEnd(sender, e);

            if (UpdateAll)
            {
                await DownloadPlugins(_pluginUpdates?.ToArray() ?? Array.Empty<PluginInfoItem>(), true);
            }
        }

        private async void buttonRemove_Click(object sender, EventArgs e)
        {
            if (listViewInstalledPlugins.SelectedItems.Count < 1)
            {
                return;
            }

            var pluginInfo = (PluginInfoItem)listViewInstalledPlugins.SelectedItems[0].Tag;
            var fileName = pluginInfo.FileName;
            var index = listViewInstalledPlugins.SelectedItems[0].Index;
            if (File.Exists(fileName))
            {
                try
                {
                    if (pluginInfo.IsExternal) ClassicPluginCatalog.Remove(Configuration.PluginsDirectory, fileName);
                    else File.Delete(fileName);
                }
                catch (Exception exception)
                {
                    MessageBox.Show(exception.Message);
                    return;
                }
            }
            listViewInstalledPlugins.Items.RemoveAt(index);
            if (index >= listViewInstalledPlugins.Items.Count)
            {
                index--;
            }

            if (index >= 0)
            {
                listViewInstalledPlugins.Items[index].Selected = true;
                listViewInstalledPlugins.Items[index].Focused = true;
            }
            buttonUpdateAll.Visible = false;
            await GetAndShowAllPluginInfo();
        }

        private async void buttonUpdateAll_Click(object sender, EventArgs e)
        {
            await DownloadPlugins(_pluginUpdates?.ToArray() ?? Array.Empty<PluginInfoItem>(), true);
        }

        private void buttonSearchClear_Click(object sender, EventArgs e)
        {
            textBoxSearch.Text = string.Empty;
        }

        private void textBoxSearch_TextChanged(object sender, EventArgs e)
        {
            listViewGetPlugins.BeginUpdate();
            listViewGetPlugins.Items.Clear();
            ShowAvailablePlugins();
            listViewGetPlugins.EndUpdate();
            buttonSearchClear.Enabled = textBoxSearch.Text.Length > 0;
        }

        private void listViewInstalledPlugins_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            var lv = (ListView)sender;

            if (!(lv.ListViewItemSorter is ListViewSorter sorter))
            {
                sorter = new ListViewSorter
                {
                    ColumnNumber = e.Column,
                    IsNumber = false,
                    Descending = true,
                };
                lv.ListViewItemSorter = sorter;
            }

            if (e.Column == sorter.ColumnNumber)
            {
                sorter.Descending = !sorter.Descending; // inverse sort direction
            }
            else
            {
                sorter.ColumnNumber = e.Column;
                sorter.Descending = false;
                sorter.IsNumber = false;
            }

            lv.Sort();
        }
    }
}
