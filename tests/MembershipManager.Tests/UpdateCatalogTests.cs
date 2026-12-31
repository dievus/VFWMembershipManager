using MembershipManager.Data;

namespace MembershipManager.Tests;

public class UpdateCatalogTests
{
    [Fact]
    public void Parse_FindsNewerPortableWindowsAsset()
    {
        const string json = """
            {
              "tag_name": "v1.5.0",
              "body": "Sponsorship limits and updates.",
              "assets": [
                { "name": "PostManager.exe", "browser_download_url": "https://example.test/PostManager.exe" },
                { "name": "VFW-Post-Manager-Setup.exe", "browser_download_url": "https://example.test/setup.exe" }
              ]
            }
            """;

        var update = UpdateCatalog.Parse(json, new Version(1, 4, 2), "win-portable");
        Assert.NotNull(update);
        Assert.True(update!.IsNewer);
        Assert.Equal("PostManager.exe", update.AssetName);
        Assert.Equal(new Version(1, 5, 0), update.Version);
    }

    [Fact]
    public void Parse_PrefersMacZipOverDiskImage()
    {
        const string json = """
            {
              "tag_name": "v1.5.0",
              "body": "Mac update",
              "assets": [
                { "name": "VFW-Post-Manager-osx-arm64.dmg", "browser_download_url": "https://example.test/arm.dmg" },
                { "name": "VFW-Post-Manager-osx-arm64.zip", "browser_download_url": "https://example.test/arm.zip" }
              ]
            }
            """;

        var update = UpdateCatalog.Parse(json, new Version(1, 5, 0), "osx-arm64");
        Assert.NotNull(update);
        Assert.False(update!.IsNewer);
        Assert.Equal("VFW-Post-Manager-osx-arm64.zip", update.AssetName);
    }

    [Theory]
    [InlineData("v1.5.0", 1, 5, 0)]
    [InlineData("1.4.2", 1, 4, 2)]
    public void ParseVersion_ReadsReleaseTags(string tag, int major, int minor, int build)
    {
        Assert.Equal(new Version(major, minor, build), UpdateCatalog.ParseVersion(tag));
    }
}
