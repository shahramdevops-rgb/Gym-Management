using System.Text.RegularExpressions;

using Gym.Api.Endpoints;
using Gym.Api.IntegrationTests.Infrastructure;

namespace Gym.Api.IntegrationTests.Deployment;

/// <summary>
/// The gym's public address and the shop (roadmap 16.4, 17.1, 17.3 and 14.1): the public host hands the
/// API the price of a session, the trainers' cards and photos and the return from the bank and nothing else, and the shop's showcase is
/// hidden from it until there is a shop (the developer, 1405/10/03, BUSINESS_RULES.md §17).
/// </summary>
/// <remarks>
/// Only production reads deploy/Caddyfile, so a slip shows nowhere before the server: a wider
/// <c>/api/*</c> here would put the staff's login and the app's sign-in on the gym's public
/// address. The files are checked here, as <see cref="PanelInstallTests"/> and SearchIndexingTests do for theirs.
/// </remarks>
public sealed partial class PublicHostShopTests
{
    private const string CaddyfilePath = "deploy/Caddyfile";
    private const string PublicBlockOpening = "{$PUBLIC_DOMAIN:no-public-site} {";
    private const string AppBlockOpening = "{$SITE_DOMAIN:no-site-app} {";

    [Fact]
    public void PublicHost_OfTheApi_ProxiesThePriceTheTrainersAndTheReturnFromTheBankOnly()
    {
        var block = SiteBlock(PublicBlockOpening);

        var proxied = ProxiedPath().Matches(block).Select(match => match.Groups["path"].Value).ToList();

        proxied.ShouldBe(
            ["/api/site/prices", "/api/site/trainers", "/api/site/coaching/trainers/photos/*", "/pay/return"]);
        ReverseProxy().Count(block).ShouldBe(proxied.Count, "every proxy rule on the public host names its path.");
    }

    [Fact]
    public void PublicHost_TheReturnFromTheBank_ReachesItsOneEndpointWithItsQuery() =>
        // A rewrite that names only a path keeps the query, which carries the payment's authority.
        SiteBlock(PublicBlockOpening)
            .ShouldContain($"handle /pay/return {{\n\t\trewrite * {SitePurchaseEndpoints.ReturnPath}\n\t\treverse_proxy api:8080 {{");

    [Fact]
    public void PublicHost_AnErrorOnTheReturnFromTheBank_IsTheGymsOwnPage()
    {
        // Someone who has just paid must not read the API's JSON, nor an empty 502.
        var block = SiteBlock(PublicBlockOpening);

        block.ShouldContain("@failed status 429 5xx\n\t\t\thandle_response @failed {\n\t\t\t\terror 503\n");
        block.ShouldContain("handle_errors 502 503 504 {\n\t\troot * /srv-public\n\t\trewrite * /pay/index.html\n");
    }

    [Fact]
    public void PublicHost_ATrainersAddress_LeadsToThatTrainersPageAndNowhereElse()
    {
        // Only an id goes on to the app's address: whatever else follows /app/trainers/ is no address.
        SiteBlock(PublicBlockOpening).ShouldContain(
            "@trainer path_regexp trainer ^/app/trainers/([0-9a-f-]{36})$\n"
            + "\tredir @trainer https://{$SITE_DOMAIN:no-site-app}/trainers/{re.trainer.1} 302\n");
        // The page's script makes that address (site.js, trainerCard).
        RepositoryFiles.ReadAllText("web/public-site/site.js").ShouldContain("`/app/trainers/${encodeURIComponent(trainer.trainerId)}`");
    }

    [Fact]
    public void PublicHost_TheRestOfTheApi_IsNotFound()
    {
        var block = SiteBlock(PublicBlockOpening);

        block.ShouldContain("handle /api/* {\n\t\trespond 404\n\t}");
        // The more specific path is written first only for the reader: Caddy sorts handle blocks
        // by how specific their path is, so the price's wins either way.
        block.IndexOf("handle /api/site/prices", StringComparison.Ordinal)
            .ShouldBeLessThan(block.IndexOf("handle /api/* {", StringComparison.Ordinal));
    }

    [Fact]
    public void PublicHost_ItsApiRequests_GoOnUnderTheAppsHostName()
    {
        // The API answers to the panel's and the app's hosts only (AllowedHosts): under the public
        // host's own name every one of these requests would be refused with 400.
        var block = SiteBlock(PublicBlockOpening);
        Regex.Count(block, Regex.Escape("header_up Host {$SITE_DOMAIN:no-site-app}"))
            .ShouldBe(ReverseProxy().Count(block));
        RepositoryFiles.ReadAllText("docker-compose.prod.yml")
            .ShouldContain("AllowedHosts: ${DOMAIN:?set DOMAIN in .env};${SITE_DOMAIN:?set SITE_DOMAIN in .env}\n");
    }

    [Fact]
    public void PublicHost_WhileTheShopIsHidden_ItsAddressesLeadToThePage()
    {
        var block = SiteBlock(PublicBlockOpening);

        block.ShouldContain("@shop path /shop /shop/*\n\tredir @shop / 302");
        block.ShouldNotContain("/srv-site");
    }

    [Theory]
    [InlineData("index.html")]
    [InlineData("about/index.html")]
    [InlineData("contact/index.html")]
    [InlineData("plans/index.html")]
    [InlineData("privacy/index.html")]
    [InlineData("returns/index.html")]
    [InlineData("terms/index.html")]
    [InlineData("sitemap.xml")]
    public void PublicPages_WhileTheShopIsHidden_NeverLeadToIt(string page)
    {
        var text = RepositoryFiles.ReadAllText($"web/public-site/{page}");

        text.ShouldNotContain("/shop/");
        text.ShouldNotContain("#shop");
    }

    [Fact]
    public void AppHost_TheShop_IsSentToThePublicHost() =>
        SiteBlock(AppBlockOpening)
            .ShouldContain("@shop path /shop /shop/*\n\tredir @shop https://{$PUBLIC_DOMAIN:no-public-site}{uri} 302");

    /// <summary>One site block of the Caddyfile: from its opening line to the next site's.</summary>
    private static string SiteBlock(string openingLine)
    {
        var caddyfile = RepositoryFiles.ReadAllText(CaddyfilePath).ReplaceLineEndings("\n");
        var start = caddyfile.IndexOf("\n" + openingLine, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"{CaddyfilePath} has no site block '{openingLine}'");

        var end = NextSiteBlock().Match(caddyfile, start + 1);
        return end.Success ? caddyfile[start..end.Index] : caddyfile[start..];
    }

    /// <summary>A <c>handle</c> block that is a reverse proxy, rewritten first or not, with its path.</summary>
    [GeneratedRegex(@"handle (?<path>\S+) \{\s*(?:rewrite [^\n]*\n\s*)?reverse_proxy ")]
    private static partial Regex ProxiedPath();

    [GeneratedRegex(@"^\s*reverse_proxy ", RegexOptions.Multiline)]
    private static partial Regex ReverseProxy();

    /// <summary>A site block starts at the beginning of a line, outside any other block.</summary>
    [GeneratedRegex(@"\n(?=[^\s#}][^\n]*\{\s*\n)")]
    private static partial Regex NextSiteBlock();
}
