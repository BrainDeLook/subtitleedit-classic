using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Plugins;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private readonly List<(ClassicBatchPlugin Plugin, ToolStripMenuItem Command)> _classicExternalPluginCommands =
            new List<(ClassicBatchPlugin, ToolStripMenuItem)>();
        private ToolStripMenuItem _classicExternalToolbarSettings;
        private bool _classicExternalPluginRunning;
        private const string ExternalPluginToolbarPrefix = PluginToolbarPrefix + "external_";

        private sealed class PluginToolbarPreference
        {
            public bool Visible { get; set; }
            public string Icon { get; set; }
        }

        private readonly Dictionary<string, PluginToolbarPreference> _classicExternalToolbarPreferences = ReadExternalPluginToolbar();
        private static string ExternalPluginToolbarSettingsFile => Path.Combine(Configuration.DataDirectory, "ClassicPluginToolbar.json");

        private static Dictionary<string, PluginToolbarPreference> ReadExternalPluginToolbar()
        {
            try
            {
                if (File.Exists(ExternalPluginToolbarSettingsFile))
                {
                    var entries = JsonConvert.DeserializeObject<Dictionary<string, PluginToolbarPreference>>(File.ReadAllText(ExternalPluginToolbarSettingsFile));
                    if (entries != null)
                        return entries.Where(entry => entry.Value != null).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                SeLogger.Error(ex, "Read plugin toolbar settings");
            }

            return new Dictionary<string, PluginToolbarPreference>(StringComparer.Ordinal);
        }

        private ToolStripMenuItem CreateExternalPluginToolbarOptions()
        {
            var settings = new ToolStripMenuItem(ClassicLocalization.Text("Кнопки внешних плагинов", "External plugin buttons"));
            foreach (var entry in _classicExternalPluginCommands)
            {
                var name = new ToolStripMenuItem(entry.Plugin.DisplayName);
                name.DropDownOpening += (_, _) => FillExternalPluginToolbarOptions(name, entry.Plugin);
                name.DropDownItems.Add(new ToolStripMenuItem());
                settings.DropDownItems.Add(name);
            }

            return settings;
        }

        private void FillExternalPluginToolbarOptions(ToolStripMenuItem menu, ClassicBatchPlugin plugin)
        {
            foreach (var oldItem in menu.DropDownItems.Cast<ToolStripItem>().ToArray()) oldItem.Dispose();

            _classicExternalToolbarPreferences.TryGetValue(plugin.Manifest.Name, out var saved);
            var icon = saved?.Icon ?? ClassicPluginToolbarIcons.GetDefault(plugin);
            var visible = saved?.Visible == true;
            var visibility = new ToolStripMenuItem(ClassicLocalization.Text("Показывать на панели", "Show on toolbar")) { Checked = visible };
            visibility.Click += (_, _) => SaveExternalPluginToolbarPreference(plugin, !visible, icon);
            menu.DropDownItems.Add(visibility);
            menu.DropDownItems.Add(new ToolStripSeparator());

            foreach (var choice in ClassicPluginToolbarIcons.GetChoices(plugin))
            {
                var image = ClassicPluginToolbarIcons.Draw(plugin, choice.Key, 20, ClassicExternalToolbarColor);
                var item = new ToolStripMenuItem(choice.Label, image) { Checked = choice.Key == icon };
                item.Click += (_, _) => SaveExternalPluginToolbarPreference(plugin, true, choice.Key);
                item.Disposed += (_, _) => image.Dispose();
                menu.DropDownItems.Add(item);
            }
        }

        private void SaveExternalPluginToolbarPreference(ClassicBatchPlugin plugin, bool visible, string icon)
        {
            var settings = ExternalPluginToolbarSettingsFile;
            var staged = settings + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var updated = new Dictionary<string, PluginToolbarPreference>(_classicExternalToolbarPreferences, StringComparer.Ordinal)
            {
                [plugin.Manifest.Name] = new PluginToolbarPreference { Visible = visible, Icon = icon },
            };
            try
            {
                File.WriteAllText(staged, JsonConvert.SerializeObject(updated, Formatting.Indented));
                if (File.Exists(settings)) File.Replace(staged, settings, null);
                else File.Move(staged, settings);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, ex.Message, Text);
                return;
            }
            finally
            {
                if (File.Exists(staged)) File.Delete(staged);
            }

            _classicExternalToolbarPreferences[plugin.Manifest.Name] = updated[plugin.Manifest.Name];
            RefreshClassicExternalToolbarButtons();
        }

        private Color ClassicExternalToolbarColor => _classicEditor55.ThemeForegroundIcons || Configuration.Settings.General.UseDarkTheme
            ? UiUtil.ForeColor : Color.FromArgb(0, 120, 215);

        private void RefreshClassicExternalToolbarButtons()
        {
            foreach (var item in toolStrip1.Items.Cast<ToolStripItem>().Where(item => item.Name.StartsWith(ExternalPluginToolbarPrefix, StringComparison.Ordinal)).ToArray())
            {
                item.Dispose();
            }

            var size = toolStripButtonSave.Image?.Width ?? 24;
            var index = toolStrip1.Items.IndexOf(toolStripSeparatorSubtitleFormat);
            foreach (var entry in _classicExternalPluginCommands)
            {
                var plugin = entry.Plugin;
                if (!_classicExternalToolbarPreferences.TryGetValue(plugin.Manifest.Name, out var preference) || !preference.Visible) continue;

                var image = ClassicPluginToolbarIcons.Draw(plugin, preference.Icon, size, ClassicExternalToolbarColor);
                var button = new ToolStripButton
                {
                    Name = ExternalPluginToolbarPrefix + plugin.Manifest.Name,
                    Text = plugin.DisplayName,
                    AccessibleName = plugin.DisplayName,
                    ToolTipText = plugin.DisplayName,
                    DisplayStyle = ToolStripItemDisplayStyle.Image,
                    Image = image,
                    ImageScaling = ToolStripItemImageScaling.None,
                    Enabled = !_classicExternalPluginRunning,
                };
                button.Click += (_, _) => entry.Command.PerformClick();
                button.Disposed += (_, _) => image.Dispose();
                toolStrip1.Items.Insert(index++, button);
                toolStrip1.Visible = true;
            }
        }

        private void SetClassicExternalPluginRunning(bool running)
        {
            _classicExternalPluginRunning = running;
            if (_classicExternalPluginsMenu != null) _classicExternalPluginsMenu.Enabled = !running;
            foreach (ToolStripItem item in toolStrip1.Items)
            {
                if (item.Name.StartsWith(ExternalPluginToolbarPrefix, StringComparison.Ordinal)) item.Enabled = !running;
            }
        }
    }
}
