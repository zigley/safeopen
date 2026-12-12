using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Tests;

public sealed class ExtensionNormalizerTests
{
    [Theory]
    [InlineData(".PDF", "pdf")]
    [InlineData("STL", "stl")]
    [InlineData(".3mf", "3mf")]
    [InlineData("  .PnG  ", "png")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normalize_strips_dot_and_lowercases(string? input, string expected)
    {
        Assert.Equal(expected, ExtensionNormalizer.Normalize(input));
    }
}
