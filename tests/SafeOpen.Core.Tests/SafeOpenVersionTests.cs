using SafeOpen.Core.Versioning;

namespace SafeOpen.Core.Tests;

public sealed class SafeOpenVersionTests
{
    [Fact]
    public void GetDisplayVersion_is_1_0_0()
    {
        Assert.Equal("1.0.0", SafeOpenVersion.GetDisplayVersion());
    }

    [Theory]
    [InlineData("--version", true)]
    [InlineData("--VERSION", true)]
    [InlineData("-V", true)]
    [InlineData("-v", false)]
    [InlineData("--help", false)]
    [InlineData("1.0.0", false)]
    public void IsVersionFlag_recognizes_version_switches(string arg, bool expected)
    {
        Assert.Equal(expected, SafeOpenVersion.IsVersionFlag(arg));
    }
}
