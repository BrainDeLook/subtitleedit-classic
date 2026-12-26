using System;
using System.Diagnostics;
using System.IO;

namespace Classic54Tests;

public sealed class Classic55Beta20CliStagingTests
{
    private const string ChildFolder = "CLASSIC_TEST_CLI_EXIT_FOLDER";

    [Fact]
    public void ProcessExitCleansInFlightFilesAndPreservesRecoveryData()
    {
        var fixtureFolder = Environment.GetEnvironmentVariable(ChildFolder);
        if (fixtureFolder != null)
        {
            var stagingType = Type.GetType("Nikse.SubtitleEdit.ClassicConsole.ClassicCliStaging, seconv", true);
            var textStage = Path.Combine(fixtureFolder, "subtitle.srt.example.tmp");
            var supFolder = Directory.CreateDirectory(Path.Combine(fixtureFolder, ".seconv-sup")).FullName;
            var sup = Path.Combine(supFolder, "subtitle.sup");
            var vobFolder = Directory.CreateDirectory(Path.Combine(fixtureFolder, ".seconv-vob")).FullName;
            var sub = Path.Combine(vobFolder, "subtitle.sub");
            var idx = Path.ChangeExtension(sub, ".idx");
            var committingFolder = Directory.CreateDirectory(Path.Combine(fixtureFolder, ".seconv-committing")).FullName;
            var committingIdx = Path.Combine(committingFolder, "movie.idx");
            Activator.CreateInstance(stagingType, textStage);
            Activator.CreateInstance(stagingType, supFolder, new[] { sup });
            Activator.CreateInstance(stagingType, vobFolder, new[] { sub, idx });
            var committing = Activator.CreateInstance(stagingType, committingFolder, new[] { committingIdx });
            stagingType.GetMethod("BeginBinaryCommit").Invoke(committing, null);
            File.WriteAllText(Path.Combine(vobFolder, "0.previous"), "previous SUB");
            File.WriteAllText(committingIdx, "new IDX belongs to commit");
            using var text = new FileStream(textStage, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);
            using var supOutput = new FileStream(sup, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);
            using var subOutput = new FileStream(sub, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);
            using var idxOutput = new FileStream(idx, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);
            Environment.Exit(17);
            return;
        }

        var folder = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cli-exit-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var target = Path.Combine(folder, "subtitle.srt");
            File.WriteAllText(target, "previous SRT");
            var start = new ProcessStartInfo(typeof(Classic55Beta20CliStagingTests).Assembly.Location, nameof(Classic55Beta20CliStagingTests))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            start.EnvironmentVariables[ChildFolder] = folder;
            using var child = Process.Start(start);
            if (!child.WaitForExit(15000))
            {
                child.Kill();
                throw new TimeoutException("Timed out waiting for the staging cleanup fixture.");
            }

            Assert.Equal(17, child.ExitCode);
            Assert.Equal("previous SRT", File.ReadAllText(target));
            Assert.False(File.Exists(Path.Combine(folder, "subtitle.srt.example.tmp")));
            Assert.False(File.Exists(Path.Combine(folder, ".seconv-sup", "subtitle.sup")));
            var vobRecovery = Assert.Single(Directory.GetFiles(Path.Combine(folder, ".seconv-vob")));
            Assert.Equal("0.previous", Path.GetFileName(vobRecovery));
            Assert.Equal("previous SUB", File.ReadAllText(vobRecovery));
            Assert.Equal("new IDX belongs to commit", File.ReadAllText(Path.Combine(folder, ".seconv-committing", "movie.idx")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
