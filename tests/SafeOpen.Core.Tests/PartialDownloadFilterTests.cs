using SafeOpen.Core.Watching;

namespace SafeOpen.Core.Tests;

public sealed class PartialDownloadFilterTests
{
    [Theory]
    [InlineData(@"C:\Downloads\a.crdownload")]
    [InlineData(@"C:\Downloads\a.part")]
    [InlineData(@"C:\Downloads\a.tmp")]
    [InlineData(@"C:\Downloads\a.partial")]
    [InlineData(@"C:\Downloads\A.CRDOWNLOAD")]
    public void IsPartialDownload_true_for_known_suffixes(string path)
    {
        Assert.True(PartialDownloadFilter.IsPartialDownload(path));
    }

    [Theory]
    [InlineData(@"C:\Downloads\report.pdf")]
    [InlineData(@"C:\Downloads\model.stl")]
    [InlineData(@"C:\Downloads\archive.zip")]
    [InlineData("")]
    [InlineData(null)]
    public void IsPartialDownload_false_for_finished_files(string? path)
    {
        Assert.False(PartialDownloadFilter.IsPartialDownload(path));
    }
}
