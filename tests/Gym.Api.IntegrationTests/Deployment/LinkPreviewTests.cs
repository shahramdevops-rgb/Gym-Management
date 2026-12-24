using System.Buffers.Binary;
using System.Globalization;
using System.Text.RegularExpressions;

using Gym.Api.IntegrationTests.Infrastructure;

namespace Gym.Api.IntegrationTests.Deployment;

/// <summary>
/// The card a link to the gym's public pages shows in Telegram, WhatsApp and the like (roadmap 17.1).
/// </summary>
/// <remarks>
/// Nothing on the page shows these tags, so a wrong one is only noticed once the link has been sent.
/// </remarks>
public sealed partial class LinkPreviewTests
{
    private const string PublicSite = "web/public-site";

    [Theory]
    [InlineData("index.html")]
    [InlineData("about/index.html")]
    [InlineData("contact/index.html")]
    [InlineData("plans/index.html")]
    [InlineData("privacy/index.html")]
    [InlineData("returns/index.html")]
    [InlineData("terms/index.html")]
    public void Page_ItsCard_SaysWhatThePageSays(string page)
    {
        var html = RepositoryFiles.ReadAllText($"{PublicSite}/{page}");
        var card = Property().Matches(html)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["content"].Value);

        card["title"].ShouldBe(Title().Match(html).Groups["text"].Value);
        card["description"].ShouldBe(Description().Match(html).Groups["text"].Value);
        var address = Canonical().Match(html).Groups["address"].Value;
        card["url"].ShouldBe(address);

        // An app that draws the card knows no page to be relative to: the picture's address is whole.
        var picture = new Uri(card["image"]);
        picture.Host.ShouldBe(new Uri(address).Host);
        var (width, height) = PngSize(RepositoryFiles.ReadAllBytes(PublicSite + picture.AbsolutePath));
        card["image:width"].ShouldBe(width.ToString(CultureInfo.InvariantCulture));
        card["image:height"].ShouldBe(height.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A PNG's width and height are the first two numbers of its first chunk, at byte 16.</summary>
    private static (int Width, int Height) PngSize(byte[] png) =>
        (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));

    [GeneratedRegex(@"<meta\s+property=""og:(?<name>[a-z_:]+)""\s+content=""(?<content>[^""]*)""")]
    private static partial Regex Property();

    [GeneratedRegex(@"<title>(?<text>[^<]*)</title>")]
    private static partial Regex Title();

    [GeneratedRegex(@"<meta\s+name=""description""\s+content=""(?<text>[^""]*)""")]
    private static partial Regex Description();

    [GeneratedRegex(@"<link rel=""canonical"" href=""(?<address>[^""]*)""")]
    private static partial Regex Canonical();
}
