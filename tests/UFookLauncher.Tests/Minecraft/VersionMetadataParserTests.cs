using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class VersionMetadataParserTests
{
    private const string MinimalMetadata = """
        {
          "id": "1.21.4",
          "type": "release",
          "mainClass": "net.minecraft.client.main.Main",
          "assets": "19",
          "assetIndex": {
            "id": "19",
            "sha1": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "size": 10,
            "url": "https://piston-meta.mojang.com/v1/packages/abc/19.json"
          },
          "downloads": {
            "client": {
              "sha1": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
              "size": 20,
              "url": "https://piston-data.mojang.com/v1/objects/abc/client.jar"
            }
          },
          "libraries": []
        }
        """;

    private const string FullMetadata = """
        {
          "id": "1.21.4",
          "type": "release",
          "mainClass": "net.minecraft.client.main.Main",
          "assets": "19",
          "assetIndex": {
            "id": "19",
            "sha1": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "size": 10,
            "totalSize": 30,
            "url": "https://piston-meta.mojang.com/v1/packages/abc/19.json"
          },
          "downloads": {
            "client": {
              "sha1": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
              "size": 20,
              "url": "https://piston-data.mojang.com/v1/objects/abc/client.jar"
            },
            "server": {
              "sha1": "ignored",
              "size": 1,
              "url": "https://example.com/server.jar"
            }
          },
          "javaVersion": { "component": "java-runtime-delta", "majorVersion": 21 },
          "libraries": [
            {
              "name": "com.example:demo:1.0",
              "downloads": {
                "artifact": {
                  "path": "com/example/demo/1.0/demo-1.0.jar",
                  "sha1": "cccccccccccccccccccccccccccccccccccccccc",
                  "size": 15,
                  "url": "https://libraries.minecraft.net/com/example/demo/1.0/demo-1.0.jar"
                }
              }
            },
            {
              "name": "org.lwjgl:lwjgl-platform:2.9.4",
              "rules": [
                { "action": "allow", "os": { "name": "windows", "arch": "x86" } },
                { "action": "deny", "os": { "name": "osx", "version": "^10\\.", "arch": "x64" } },
                { "action": "allow", "features": { "is_demo_user": true } }
              ],
              "downloads": {
                "artifact": {
                  "path": "org/lwjgl/lwjgl-platform/2.9.4/lwjgl-platform-2.9.4.jar",
                  "sha1": "dddddddddddddddddddddddddddddddddddddddd",
                  "size": 22,
                  "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-platform/2.9.4/lwjgl-platform-2.9.4.jar"
                },
                "classifiers": {
                  "natives-windows": {
                    "path": "org/lwjgl/lwjgl-platform/2.9.4/lwjgl-platform-2.9.4-natives-windows.jar",
                    "sha1": "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee",
                    "size": 578680,
                    "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-platform/2.9.4/lwjgl-platform-2.9.4-natives-windows.jar"
                  }
                }
              },
              "natives": { "windows": "natives-windows" },
              "extract": { "exclude": ["META-INF/"] }
            }
          ],
          "unknownTopLevel": { "nested": [1, 2, 3] }
        }
        """;

    private const string LibraryMetadata = """
        {
          "id": "1.21.4",
          "type": "release",
          "mainClass": "net.minecraft.client.main.Main",
          "assets": "19",
          "assetIndex": {
            "id": "19",
            "sha1": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "size": 10,
            "url": "https://example.com/19.json"
          },
          "downloads": {
            "client": {
              "sha1": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
              "size": 20,
              "url": "https://example.com/client.jar"
            }
          },
          "libraries": [
            {
              "name": "com.example:demo:1.0",
              "rules": [ { "action": "allow", "os": { "name": "windows" } } ],
              "downloads": {
                "artifact": {
                  "path": "com/example/demo/1.0/demo-1.0.jar",
                  "sha1": "cccccccccccccccccccccccccccccccccccccccc",
                  "size": 10,
                  "url": "https://example.com/demo.jar"
                }
              }
            }
          ]
        }
        """;

    public static IEnumerable<object[]> InvalidMetadata()
    {
        yield return [""];
        yield return ["   "];
        yield return ["null"];
        yield return ["not json"];
        yield return [MinimalMetadata.Replace("\"id\": \"1.21.4\",", string.Empty, StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"mainClass\": \"net.minecraft.client.main.Main\",", string.Empty, StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"assets\": \"19\",", string.Empty, StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"downloads\":", "\"ignoredDownloads\":", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"client\":", "\"ignoredClient\":", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"assetIndex\":", "\"ignoredAssetIndex\":", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("https://piston-data.mojang.com/v1/objects/abc/client.jar", "client.jar", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("https://piston-data.mojang.com/v1/objects/abc/client.jar", "ftp://example.com/client.jar", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "xyz", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"size\": 20", "\"size\": -1", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"libraries\": []", "\"libraries\": null", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"libraries\": []", "\"ignoredLibraries\": []", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"libraries\": []", "\"libraries\": {}", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"libraries\": []", "\"libraries\": [null]", StringComparison.Ordinal)];
        yield return [MinimalMetadata.Replace("\"libraries\": []", "\"libraries\": [{ \"name\": \"com.example:demo:1.0\", \"downloads\": { \"artifact\": { \"path\": \"../evil.jar\", \"sha1\": \"cccccccccccccccccccccccccccccccccccccccc\", \"size\": 10, \"url\": \"https://example.com/demo.jar\" } } }]", StringComparison.Ordinal)];
        yield return [LibraryMetadata.Replace("\"allow\"", "\"maybe\"", StringComparison.Ordinal)];
        yield return [LibraryMetadata.Replace("com/example/demo/1.0/demo-1.0.jar", "../evil.jar", StringComparison.Ordinal)];
        yield return [LibraryMetadata.Replace("com/example/demo/1.0/demo-1.0.jar", "/absolute/demo.jar", StringComparison.Ordinal)];
        yield return [LibraryMetadata.Replace("com/example/demo/1.0/demo-1.0.jar", "com\\\\example\\\\demo.jar", StringComparison.Ordinal)];
        yield return [LibraryMetadata.Replace("https://example.com/demo.jar", "not-a-url", StringComparison.Ordinal)];
    }

    [Fact]
    public void Parse_MinimalMetadata_ReturnsExpectedValues()
    {
        var metadata = VersionMetadataParser.Parse(MinimalMetadata);

        Assert.Equal("1.21.4", metadata.Id);
        Assert.Equal("release", metadata.Type);
        Assert.Equal("net.minecraft.client.main.Main", metadata.MainClass);
        Assert.Equal("19", metadata.Assets);
        Assert.Equal("19", metadata.AssetIndex.Id);
        Assert.Equal(
            new Uri("https://piston-meta.mojang.com/v1/packages/abc/19.json"),
            metadata.AssetIndex.Url);
        Assert.Equal("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", metadata.AssetIndex.Sha1);
        Assert.Equal(10, metadata.AssetIndex.Size);
        Assert.Null(metadata.AssetIndex.TotalSize);
        Assert.Equal("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", metadata.Client.Sha1);
        Assert.Equal(20, metadata.Client.Size);
        Assert.Null(metadata.Client.Path);
        Assert.Null(metadata.JavaVersion);
        Assert.Empty(metadata.Libraries);
    }

    [Fact]
    public void Parse_FullMetadata_ParsesLibrariesRulesNativesAndClassifiers()
    {
        var metadata = VersionMetadataParser.Parse(FullMetadata);

        Assert.Equal(new JavaVersionInfo("java-runtime-delta", 21), metadata.JavaVersion);
        Assert.Equal(30, metadata.AssetIndex.TotalSize);
        Assert.Equal(2, metadata.Libraries.Count);

        var demo = metadata.Libraries[0];
        Assert.Equal("com.example:demo:1.0", demo.Name);
        Assert.Empty(demo.Rules);
        Assert.Empty(demo.Natives);
        Assert.Empty(demo.ExtractExclude);
        Assert.NotNull(demo.Downloads.Artifact);
        Assert.Equal("com/example/demo/1.0/demo-1.0.jar", demo.Downloads.Artifact.Path);
        Assert.Empty(demo.Downloads.Classifiers);

        var nativeLibrary = metadata.Libraries[1];
        Assert.Equal(3, nativeLibrary.Rules.Count);

        var firstRule = nativeLibrary.Rules[0];
        Assert.Equal(RuleAction.Allow, firstRule.Action);
        Assert.Equal(new OsCondition("windows", null, "x86"), firstRule.Os);
        Assert.Null(firstRule.Features);

        var secondRule = nativeLibrary.Rules[1];
        Assert.Equal(RuleAction.Deny, secondRule.Action);
        Assert.Equal(new OsCondition("osx", "^10\\.", "x64"), secondRule.Os);

        var thirdRule = nativeLibrary.Rules[2];
        Assert.Equal(RuleAction.Allow, thirdRule.Action);
        Assert.Null(thirdRule.Os);
        Assert.NotNull(thirdRule.Features);
        Assert.True(thirdRule.Features["is_demo_user"]);

        Assert.Equal("natives-windows", nativeLibrary.Natives["windows"]);
        Assert.Equal(["META-INF/"], nativeLibrary.ExtractExclude);
        Assert.True(nativeLibrary.Downloads.Classifiers.TryGetValue("natives-windows", out var classifier));
        Assert.Equal(
            "org/lwjgl/lwjgl-platform/2.9.4/lwjgl-platform-2.9.4-natives-windows.jar",
            classifier.Path);
        Assert.Equal(578680, classifier.Size);
    }

    [Fact]
    public void Parse_LibraryWithoutDownloads_ReturnsEmptyDownloads()
    {
        var json = MinimalMetadata.Replace(
            "\"libraries\": []",
            "\"libraries\": [ { \"name\": \"com.example:empty:1.0\" } ]",
            StringComparison.Ordinal);

        var metadata = VersionMetadataParser.Parse(json);

        var library = Assert.Single(metadata.Libraries);
        Assert.Null(library.Downloads.Artifact);
        Assert.Empty(library.Downloads.Classifiers);
        Assert.Empty(library.Rules);
    }

    [Fact]
    public void Parse_LegacyDisallowAction_IsParsedAsDeny()
    {
        var json = LibraryMetadata.Replace(
            "\"action\": \"allow\"",
            "\"action\": \"disallow\"",
            StringComparison.Ordinal);

        var metadata = VersionMetadataParser.Parse(json);

        var rule = Assert.Single(Assert.Single(metadata.Libraries).Rules);
        Assert.Equal(RuleAction.Deny, rule.Action);
    }

    [Theory]
    [MemberData(nameof(InvalidMetadata))]
    public void Parse_InvalidMetadata_ThrowsFormatException(string json)
    {
        Assert.Throws<FormatException>(() => VersionMetadataParser.Parse(json));
    }

    [Fact]
    public void Parse_InvalidArtifactUrl_MessageIncludesFieldPath()
    {
        var json = LibraryMetadata.Replace(
            "https://example.com/demo.jar",
            "not-a-url",
            StringComparison.Ordinal);

        var ex = Assert.Throws<FormatException>(() => VersionMetadataParser.Parse(json));

        Assert.Contains("libraries[0].downloads.artifact.url", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_UnsafeArtifactPath_MessageIncludesFieldPath()
    {
        var json = LibraryMetadata.Replace(
            "com/example/demo/1.0/demo-1.0.jar",
            "../evil.jar",
            StringComparison.Ordinal);

        var ex = Assert.Throws<FormatException>(() => VersionMetadataParser.Parse(json));

        Assert.Contains("libraries[0].downloads.artifact.path", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_ArgumentsAndLogging_ParsesEntriesAndLogConfig()
    {
        const string arguments = """
            {
              "jvm": [
                "-Djava.library.path=${natives_directory}",
                { "rules": [ { "action": "allow", "os": { "name": "windows" } } ], "value": "-Xss1M" },
                { "rules": [ { "action": "allow", "os": { "name": "osx" } } ], "value": ["-XstartOnFirstThread", "-Xmx2G"] }
              ],
              "game": [
                "--username", "${auth_player_name}",
                { "rules": [ { "action": "allow", "features": { "is_demo_user": true } } ], "value": "--demo" }
              ]
            }
            """;
        const string logging = """
            {
              "client": {
                "argument": "-Dlog4j.configurationFile=${path}",
                "file": {
                  "id": "client-1.21.2.xml",
                  "sha1": "dddddddddddddddddddddddddddddddddddddddd",
                  "size": 100,
                  "url": "https://example.test/log4j.xml"
                },
                "type": "log4j2-xml"
              }
            }
            """;
        var json = MinimalMetadata.Replace(
            "\"libraries\": []",
            $"\"arguments\": {arguments},\n  \"logging\": {logging},\n  \"libraries\": []",
            StringComparison.Ordinal);

        var metadata = VersionMetadataParser.Parse(json);

        Assert.Null(metadata.MinecraftArguments);
        Assert.NotNull(metadata.Arguments);
        Assert.Equal(3, metadata.Arguments.Jvm.Count);

        var firstJvm = metadata.Arguments.Jvm[0];
        Assert.Empty(firstJvm.Rules);
        Assert.Equal(["-Djava.library.path=${natives_directory}"], firstJvm.Values);

        var secondJvm = metadata.Arguments.Jvm[1];
        var windowsRule = Assert.Single(secondJvm.Rules);
        Assert.Equal(RuleAction.Allow, windowsRule.Action);
        Assert.Equal("windows", windowsRule.Os?.Name);
        Assert.Equal(["-Xss1M"], secondJvm.Values);

        Assert.Equal(["-XstartOnFirstThread", "-Xmx2G"], metadata.Arguments.Jvm[2].Values);

        Assert.Equal(3, metadata.Arguments.Game.Count);
        Assert.Equal(["--username"], metadata.Arguments.Game[0].Values);
        Assert.Equal(["${auth_player_name}"], metadata.Arguments.Game[1].Values);
        var demoArgument = metadata.Arguments.Game[2];
        Assert.Equal(["--demo"], demoArgument.Values);
        Assert.True(demoArgument.Rules[0].Features?["is_demo_user"]);

        Assert.NotNull(metadata.Logging);
        Assert.Equal("-Dlog4j.configurationFile=${path}", metadata.Logging.Client.Argument);
        Assert.Equal("client-1.21.2.xml", metadata.Logging.Client.File.Id);
        Assert.Equal(new Uri("https://example.test/log4j.xml"), metadata.Logging.Client.File.Url);
        Assert.Equal("dddddddddddddddddddddddddddddddddddddddd", metadata.Logging.Client.File.Sha1);
        Assert.Equal(100, metadata.Logging.Client.File.Size);
    }

    [Fact]
    public void Parse_LegacyMinecraftArguments_KeepsTemplateString()
    {
        var json = MinimalMetadata.Replace(
            "\"libraries\": []",
            "\"minecraftArguments\": \"--username ${auth_player_name} --version ${version_name}\",\n  \"libraries\": []",
            StringComparison.Ordinal);

        var metadata = VersionMetadataParser.Parse(json);

        Assert.Null(metadata.Arguments);
        Assert.Equal("--username ${auth_player_name} --version ${version_name}", metadata.MinecraftArguments);
        Assert.Null(metadata.Logging);
    }

    [Theory]
    [InlineData("[]", "arguments")]
    [InlineData("{ \"game\": [ 123 ] }", "arguments.game[0]")]
    [InlineData("{ \"jvm\": [ { \"value\": 123 } ] }", "arguments.jvm[0].value")]
    [InlineData("{ \"jvm\": [ { \"rules\": [ { \"action\": \"allow\" } ] } ] }", "arguments.jvm[0].value")]
    [InlineData("{ \"game\": [ { \"value\": [] } ] }", "arguments.game[0].value")]
    [InlineData("{ \"game\": [ { \"value\": [\"ok\", 1] } ] }", "arguments.game[0].value")]
    [InlineData("{ \"game\": [ { \"value\": \"  \" } ] }", "arguments.game[0].value")]
    [InlineData("{ \"jvm\": [ { \"rules\": [ { \"action\": \"maybe\" } ], \"value\": \"-X\" } ] }", "arguments.jvm[0].rules[0].action")]
    public void Parse_InvalidArguments_ThrowsFormatExceptionWithFieldPath(string argumentsJson, string expectedField)
    {
        var json = MinimalMetadata.Replace(
            "\"libraries\": []",
            $"\"arguments\": {argumentsJson},\n  \"libraries\": []",
            StringComparison.Ordinal);

        var ex = Assert.Throws<FormatException>(() => VersionMetadataParser.Parse(json));

        Assert.Contains(expectedField, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{ }", "logging.client")]
    [InlineData("{ \"client\": { \"argument\": \"-Dlog4j.configurationFile=${path}\" } }", "logging.client.file")]
    [InlineData("{ \"client\": { \"argument\": \"\", \"file\": { \"id\": \"client.xml\", \"sha1\": \"dddddddddddddddddddddddddddddddddddddddd\", \"size\": 1, \"url\": \"https://example.test/log.xml\" } } }", "logging.client.argument")]
    [InlineData("{ \"client\": { \"argument\": \"-Dlog4j.configurationFile=${path}\", \"file\": { \"id\": \"../client.xml\", \"sha1\": \"dddddddddddddddddddddddddddddddddddddddd\", \"size\": 1, \"url\": \"https://example.test/log.xml\" } } }", "logging.client.file.id")]
    [InlineData("{ \"client\": { \"argument\": \"-Dlog4j.configurationFile=${path}\", \"file\": { \"id\": \"client.xml\", \"sha1\": \"dddddddddddddddddddddddddddddddddddddddd\", \"size\": 1, \"url\": \"not-a-url\" } } }", "logging.client.file.url")]
    [InlineData("{ \"client\": { \"argument\": \"-Dlog4j.configurationFile=${path}\", \"file\": { \"id\": \"client.xml\", \"sha1\": \"xyz\", \"size\": 1, \"url\": \"https://example.test/log.xml\" } } }", "logging.client.file.sha1")]
    [InlineData("{ \"client\": { \"argument\": \"-Dlog4j.configurationFile=${path}\", \"file\": { \"id\": \"client.xml\", \"sha1\": \"dddddddddddddddddddddddddddddddddddddddd\", \"size\": -1, \"url\": \"https://example.test/log.xml\" } } }", "logging.client.file.size")]
    public void Parse_InvalidLogging_ThrowsFormatExceptionWithFieldPath(string loggingJson, string expectedField)
    {
        var json = MinimalMetadata.Replace(
            "\"libraries\": []",
            $"\"logging\": {loggingJson},\n  \"libraries\": []",
            StringComparison.Ordinal);

        var ex = Assert.Throws<FormatException>(() => VersionMetadataParser.Parse(json));

        Assert.Contains(expectedField, ex.Message, StringComparison.Ordinal);
    }
}
