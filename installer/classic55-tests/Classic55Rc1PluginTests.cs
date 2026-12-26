using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.Plugins;

namespace Classic54Tests;

public sealed class Classic55Rc1PluginTests
{
    private static readonly Assembly Assembly = typeof(ClassicBatchPlugin).Assembly;
    private static readonly Type Catalog = Assembly.GetType("Nikse.SubtitleEdit.Logic.Plugins.ClassicPluginCatalog", true);
    private static readonly Type Icons = Assembly.GetType("Nikse.SubtitleEdit.Logic.Plugins.ClassicPluginToolbarIcons", true);

    [Fact]
    public void CatalogUsesLocalizedDisplayNamesWithPerFieldFallback()
    {
        var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugin-catalog-" + Guid.NewGuid().ToString("N"));
        var language = Configuration.Settings.General.Language;
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "se5-plugins.json"), """
                {"plugins":[{"name":"Lyrics importer","description":"Catalog description","version":"2.0.0",
                "translations":{"japanese":{"name":"歌詞"}, "Russian":{"description":"Описание"}}}]}
                """);
            var catalog = (IDictionary)Catalog.GetMethod("Load").Invoke(null, new object[] { root });
            var entry = catalog["LYRICS IMPORTER"];
            Assert.NotNull(entry);
            var name = entry.GetType().GetMethod("DisplayName");
            var description = entry.GetType().GetMethod("DisplayDescription");
            Configuration.Settings.General.Language = "ja-JP";
            Assert.Equal("歌詞", name.Invoke(entry, new object[] { "Lyrics importer" }));
            Assert.Equal("Manifest description", description.Invoke(entry, new object[] { "Manifest description" }));
            Configuration.Settings.General.Language = "ru-RU";
            Assert.Equal("Lyrics importer", name.Invoke(entry, new object[] { "Lyrics importer" }));
            Assert.Equal("Описание", description.Invoke(entry, new object[] { "Manifest description" }));
        }
        finally
        {
            Configuration.Settings.General.Language = language;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void PackageUpgradePreservesOldInstallUntilValidatedAndRemovesItsPayload()
    {
        var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugin-install-" + Guid.NewGuid().ToString("N"));
        try
        {
            var entry = Activator.CreateInstance(Assembly.GetType("Nikse.SubtitleEdit.Logic.Plugins.ClassicPluginCatalogEntry", true));
            entry.GetType().GetProperty("Name").SetValue(entry, "Lyrics importer");
            var install = Catalog.GetMethod("Install");
            using (var original = MakeZip("Lyrics importer", "1.0", false, false))
                install.Invoke(null, new[] { root, original, entry, CancellationToken.None });
            var target = Directory.GetDirectories(root).Single();
            var manifest = Path.Combine(target, "plugin.json");
            var load = typeof(ClassicBatchPlugin).GetMethod("Load", BindingFlags.Static | BindingFlags.NonPublic);
            var first = (ClassicBatchPlugin)load.Invoke(null, new object[] { manifest, false });
            Assert.False(first.Manifest.AllowEmptySubtitle);
            using (var invalid = MakeZip("Lyrics importer", "2.0", true, true))
            {
                var error = Assert.Throws<TargetInvocationException>(() => install.Invoke(null, new[] { root, invalid, entry, CancellationToken.None }));
                Assert.True(error.InnerException is InvalidDataException);
            }

            Assert.Equal("1.0", File.ReadAllText(Path.Combine(target, "content", "version.txt")));
            using (var replacement = MakeZip("Lyrics importer", "2.0", true, false))
                install.Invoke(null, new[] { root, replacement, entry, CancellationToken.None });
            Assert.Equal(target, Directory.GetDirectories(root).Single());
            Assert.Equal("2.0", File.ReadAllText(Path.Combine(target, "content", "version.txt")));
            var imported = (ClassicBatchPlugin)load.Invoke(null, new object[] { manifest, false });
            Assert.True(imported.Manifest.AllowEmptySubtitle);
            Catalog.GetMethod("Remove").Invoke(null, new object[] { root, manifest });
            Assert.Empty(Directory.GetDirectories(root));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ToolbarIconSelectionRendersThemeAndCustomSvgAndRejectsAnOutsideIcon()
    {
        var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugin-icons-" + Guid.NewGuid().ToString("N"));
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "plugin")).FullName;
            var manifest = Path.Combine(folder, "plugin.json");
            File.WriteAllText(manifest, """{"name":"Test","batch":true,"icon":"icon.svg","executables":{"windows":"test.exe"}}""");
            File.WriteAllText(Path.Combine(folder, "test.exe"), "fixture");
            File.WriteAllText(Path.Combine(folder, "icon.svg"), """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32"><rect x="4" y="4" width="24" height="24" fill="#FF00FF"/></svg>""");
            var plugin = ClassicBatchPlugin.Load(manifest);
            var draw = Icons.GetMethod("Draw");
            var defaultIcon = Icons.GetMethod("GetDefault");
            Assert.Equal("Custom", defaultIcon.Invoke(null, new object[] { plugin }));
            using var custom = (Bitmap)draw.Invoke(null, new object[] { plugin, "Custom", 32, Color.Blue });
            Assert.Equal(Color.Magenta.ToArgb(), custom.GetPixel(16, 16).ToArgb());
            using var blue = (Bitmap)draw.Invoke(null, new object[] { plugin, "PluginBolt", 32, Color.Blue });
            using var gold = (Bitmap)draw.Invoke(null, new object[] { plugin, "PluginBolt", 32, Color.Gold });
            Assert.True(Enumerable.Range(0, 32).SelectMany(x => Enumerable.Range(0, 32), (x, y) => (x, y))
                .Any(pixel => blue.GetPixel(pixel.x, pixel.y).A == 255 && gold.GetPixel(pixel.x, pixel.y).ToArgb() == Color.Gold.ToArgb()));
            File.Copy(Path.Combine(folder, "icon.svg"), Path.Combine(root, "outside.svg"));
            plugin.Manifest.Icon = "../outside.svg";
            Assert.Equal("PluginPuzzle", defaultIcon.Invoke(null, new object[] { plugin }));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void PackageInstallKeepsUnrelatedFoldersAndHonorsCancellation()
    {
        var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugin-collision-" + Guid.NewGuid().ToString("N"));
        try
        {
            var unrelated = Directory.CreateDirectory(Path.Combine(root, "se5-Lyrics importer")).FullName;
            var existing = Path.Combine(unrelated, "user.txt");
            File.WriteAllText(existing, "keep");
            var entry = Activator.CreateInstance(Assembly.GetType("Nikse.SubtitleEdit.Logic.Plugins.ClassicPluginCatalogEntry", true));
            entry.GetType().GetProperty("Name").SetValue(entry, "Lyrics importer");
            var install = Catalog.GetMethod("Install");
            using (var canceled = MakeZip("Lyrics importer", "1.0", false, false))
            {
                var error = Assert.Throws<TargetInvocationException>(() =>
                    install.Invoke(null, new[] { root, canceled, entry, new CancellationToken(true) }));
                Assert.True(error.InnerException is OperationCanceledException);
            }
            Assert.Equal(unrelated, Assert.Single(Directory.GetDirectories(root)));
            using (var package = MakeZip("Lyrics importer", "2.0", false, false))
                install.Invoke(null, new[] { root, package, entry, CancellationToken.None });
            Assert.Equal("keep", File.ReadAllText(existing));
            Assert.Equal("2.0", File.ReadAllText(Path.Combine(root, "se5-Lyrics importer (2)", "content", "version.txt")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static MemoryStream MakeZip(string name, string version, bool allowEmptySubtitle, bool outside)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Write("Lyrics/plugin.json", JsonConvert.SerializeObject(new
            {
                name,
                version,
                allowEmptySubtitle,
                executables = new { windows = "test.exe" },
            }));
            Write("Lyrics/test.exe", "fixture");
            Write("Lyrics/content/version.txt", version);
            if (outside) Write("../outside.txt", "unexpected");

            void Write(string path, string content)
            {
                using var writer = new StreamWriter(archive.CreateEntry(path).Open());
                writer.Write(content);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
