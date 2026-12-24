using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class InstalledVersionScannerTests
{
    [Fact]
    public void FindInstalledVersionIds_RequiresBothJsonAndJar()
    {
        using var temp = new TempDirectory();
        CreateVersionFiles(temp.Root, "1.21.4", includeJson: true, includeJar: true);
        CreateVersionFiles(temp.Root, "1.20.6", includeJson: true, includeJar: false);
        CreateVersionFiles(temp.Root, "25w02a", includeJson: false, includeJar: true);

        var installed = new InstalledVersionScanner().FindInstalledVersionIds(temp.Root);

        Assert.Equal(["1.21.4"], installed);
    }

    [Fact]
    public void FindInstalledVersionIds_MissingVersionsDirectory_ReturnsEmptySet()
    {
        using var temp = new TempDirectory();

        var installed = new InstalledVersionScanner().FindInstalledVersionIds(temp.Root);

        Assert.Empty(installed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void FindInstalledVersionIds_BlankGameDirectory_ReturnsEmptySet(string gameDirectory)
    {
        Assert.Empty(new InstalledVersionScanner().FindInstalledVersionIds(gameDirectory));
    }

    [Fact]
    public void FindInstalledVersionIds_IgnoresFilesAndNonVersionEntries()
    {
        using var temp = new TempDirectory();
        var versionsDirectory = Path.Combine(temp.Root, "versions");
        Directory.CreateDirectory(versionsDirectory);
        File.WriteAllText(Path.Combine(versionsDirectory, "stray.txt"), "not-a-directory");

        var installed = new InstalledVersionScanner().FindInstalledVersionIds(temp.Root);

        Assert.Empty(installed);
    }

    [Fact]
    public void FindInstalledVersionIds_EmptyVersionDirectory_IsNotInstalled()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(Path.Combine(temp.Root, "versions", "1.21.4"));

        var installed = new InstalledVersionScanner().FindInstalledVersionIds(temp.Root);

        Assert.Empty(installed);
    }

    [Fact]
    public void FindInstalledVersionIds_DoesNotMatchFilesWithinSubdirectories()
    {
        using var temp = new TempDirectory();
        var nested = Path.Combine(temp.Root, "versions", "1.21.4", "nested");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "1.21.4.json"), "{}");
        File.WriteAllText(Path.Combine(nested, "1.21.4.jar"), "jar");

        var installed = new InstalledVersionScanner().FindInstalledVersionIds(temp.Root);

        Assert.Empty(installed);
    }

    private static void CreateVersionFiles(
        string gameDirectory,
        string versionId,
        bool includeJson,
        bool includeJar)
    {
        var versionDirectory = Path.Combine(gameDirectory, "versions", versionId);
        Directory.CreateDirectory(versionDirectory);
        if (includeJson)
        {
            File.WriteAllText(Path.Combine(versionDirectory, $"{versionId}.json"), "{}");
        }

        if (includeJar)
        {
            File.WriteAllText(Path.Combine(versionDirectory, $"{versionId}.jar"), "jar");
        }
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "UFookLauncher.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }
            }
            catch (IOException)
            {
                // 临时目录清理失败不影响测试结果。
            }
            catch (UnauthorizedAccessException)
            {
                // 临时目录清理失败不影响测试结果。
            }
        }
    }
}
