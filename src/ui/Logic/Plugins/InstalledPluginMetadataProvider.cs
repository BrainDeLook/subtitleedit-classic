using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Logic.Plugins
{
    public class InstalledPluginMetadataProvider : IPluginMetadataProvider
    {
        public IReadOnlyCollection<PluginInfoItem> GetPlugins()
        {
            var installedPlugins = new List<PluginInfoItem>();
            foreach (var pluginFileName in Configuration.GetPlugins())
            {
                Main.GetPropertiesAndDoAction(pluginFileName, out var name, out var text, out var version,
                    out var description, out var actionType, out _, out var mi);
                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(actionType) && mi != null)
                {
                    installedPlugins.Add(new PluginInfoItem
                    {
                        Text = text.Trim('.', ' '),
                        Name = name.Trim('.', ' '),
                        Description = description,
                        Version = version.ToString(CultureInfo.InvariantCulture),
                        ActionType = actionType,
                        FileName = pluginFileName,
                    });
                }
            }

            foreach (var plugin in ClassicBatchPlugin.InstalledForEditor())
            {
                installedPlugins.Add(new PluginInfoItem
                {
                    Name = plugin.Manifest.Name,
                    Text = plugin.DisplayName,
                    Description = plugin.DisplayDescription,
                    Version = plugin.Manifest.Version,
                    ActionType = ClassicLocalization.Text("Внешний", "External"),
                    FileName = Path.Combine(plugin.Folder, PluginConstants.ManifestFileName),
                    IsExternal = true,
                });
            }

            return installedPlugins;
        }
    }
}
