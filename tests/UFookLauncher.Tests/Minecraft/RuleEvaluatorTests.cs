using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class RuleEvaluatorTests
{
    private static readonly PlatformInfo WindowsX64 = new("windows", "x64", "10.0.22631");

    [Fact]
    public void IsAllowed_EmptyRules_ReturnsTrue()
    {
        Assert.True(RuleEvaluator.IsAllowed([], WindowsX64));
    }

    [Fact]
    public void IsAllowed_AllowWindowsRule_OnlyMatchesWindows()
    {
        LibraryRule[] rules =
        [
            new(RuleAction.Allow, new OsCondition("windows", null, null), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(rules, WindowsX64));
        Assert.False(RuleEvaluator.IsAllowed(rules, new PlatformInfo("linux", "x64")));
        Assert.False(RuleEvaluator.IsAllowed(rules, new PlatformInfo("osx", "arm64")));
    }

    [Fact]
    public void IsAllowed_LastMatchingRuleWins()
    {
        LibraryRule[] allowWindowsDenyOsx =
        [
            new(RuleAction.Allow, null, null),
            new(RuleAction.Deny, new OsCondition("osx", null, null), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(allowWindowsDenyOsx, WindowsX64));
        Assert.False(RuleEvaluator.IsAllowed(allowWindowsDenyOsx, new PlatformInfo("osx", "arm64")));

        LibraryRule[] denyAllThenAllowWindows =
        [
            new(RuleAction.Deny, null, null),
            new(RuleAction.Allow, new OsCondition("windows", null, null), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(denyAllThenAllowWindows, WindowsX64));
        Assert.False(RuleEvaluator.IsAllowed(denyAllThenAllowWindows, new PlatformInfo("linux", "x64")));
    }

    [Fact]
    public void IsAllowed_ArchCondition_MatchesNormalizedArchitecture()
    {
        LibraryRule[] allowX86 =
        [
            new(RuleAction.Allow, new OsCondition("windows", null, "x86"), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(allowX86, new PlatformInfo("windows", "x86")));
        Assert.False(RuleEvaluator.IsAllowed(allowX86, WindowsX64));

        LibraryRule[] allowX64 =
        [
            new(RuleAction.Allow, new OsCondition("windows", null, "x64"), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(allowX64, new PlatformInfo("windows", "amd64")));
        Assert.False(RuleEvaluator.IsAllowed(allowX64, new PlatformInfo("windows", "arm64")));
    }

    [Fact]
    public void IsAllowed_OsVersionCondition_UsesRegularExpression()
    {
        LibraryRule[] allowWindows10 =
        [
            new(RuleAction.Allow, new OsCondition("windows", @"^10\.", null), null),
        ];

        Assert.True(RuleEvaluator.IsAllowed(allowWindows10, WindowsX64));
        Assert.False(RuleEvaluator.IsAllowed(allowWindows10, new PlatformInfo("windows", "x64", "6.1.7601")));
        Assert.False(RuleEvaluator.IsAllowed(allowWindows10, new PlatformInfo("windows", "x64")));
    }

    [Fact]
    public void IsAllowed_InvalidVersionPattern_DoesNotMatch()
    {
        LibraryRule[] invalidPattern =
        [
            new(RuleAction.Allow, new OsCondition("windows", "[", null), null),
        ];

        Assert.False(RuleEvaluator.IsAllowed(invalidPattern, WindowsX64));
    }

    [Fact]
    public void IsAllowed_FeatureRule_UsesFalseAsDefault()
    {
        LibraryRule[] allowDemo =
        [
            new(RuleAction.Allow, null, new Dictionary<string, bool> { ["is_demo_user"] = true }),
        ];
        LibraryRule[] allowNonDemo =
        [
            new(RuleAction.Allow, null, new Dictionary<string, bool> { ["is_demo_user"] = false }),
        ];

        Assert.False(RuleEvaluator.IsAllowed(allowDemo, WindowsX64));
        Assert.True(RuleEvaluator.IsAllowed(allowDemo, WindowsX64, new Dictionary<string, bool> { ["is_demo_user"] = true }));
        Assert.True(RuleEvaluator.IsAllowed(allowNonDemo, WindowsX64));
    }
}
