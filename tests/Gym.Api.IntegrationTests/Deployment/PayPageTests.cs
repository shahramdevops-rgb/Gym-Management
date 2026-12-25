using System.Text.RegularExpressions;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Infrastructure.OnlinePayments;

namespace Gym.Api.IntegrationTests.Deployment;

/// <summary>
/// The way to the bank and back through the gym's public domain (roadmap 17.3, ADR 0012): a static
/// page, a script and settings that only production reads, so a slip in one of them would first show
/// to a member who is paying.
/// </summary>
public sealed partial class PayPageTests
{
    private const string PagePath = "web/public-site/pay/index.html";
    private const string ScriptPath = "web/public-site/pay/pay.js";
    private const string ComposePath = "docker-compose.prod.yml";

    [Fact]
    public void Script_SendsTheMember_ToZarinpalAndNowhereElse()
    {
        var addresses = Address().Matches(RepositoryFiles.ReadAllText(ScriptPath)).Select(match => match.Value).ToList();

        // The hosts the server itself asks about the payment, by the first letter of its authority.
        addresses.ShouldBe(
        [
            $"https://{ZarinpalGateway.RealAddress.Host}/pg/StartPay/",
            $"https://{ZarinpalGateway.SandboxAddress.Host}/pg/StartPay/",
        ]);
    }

    [Theory]
    [InlineData("A0000000000000000000000000000wwOGYpd", true)]
    [InlineData("S000000000000000000000000000000nn7jp", true)]
    [InlineData("F0000000000000000000000000000wwOGYpd", false)]
    [InlineData("A/../../evil.example/0000000000000000", false)]
    [InlineData("A0000000000000000000000000000wwOGYpd?x=1", false)]
    [InlineData("//evil.example/00000000000000000000", false)]
    [InlineData("", false)]
    public void Script_TakesAnAuthority_OnlyInZarinpalsShape(string authority, bool taken)
    {
        // The pattern as the script has it: what a stranger puts in a link never becomes an address.
        var pattern = AuthorityPattern().Match(RepositoryFiles.ReadAllText(ScriptPath)).Groups["pattern"].Value;
        pattern.ShouldNotBeEmpty();

        Regex.IsMatch(authority, pattern, RegexOptions.ECMAScript).ShouldBe(taken);
    }

    [Fact]
    public void Page_IsKeptOutOfSearch_AndRunsNoInlineScript()
    {
        var page = RepositoryFiles.ReadAllText(PagePath);

        page.ShouldContain("<meta name=\"robots\" content=\"noindex\" />");
        // The public host's Content-Security-Policy refuses an inline script without a word on the page.
        Script().Matches(page).ShouldAllBe(match => match.Groups["attributes"].Value.Contains("src=", StringComparison.Ordinal));
        RepositoryFiles.ReadAllText("web/public-site/sitemap.xml").ShouldNotContain("/pay/");
    }

    [Fact]
    public void Compose_TheAddresses_AreThePublicHostsAndTheApps()
    {
        var compose = RepositoryFiles.ReadAllText(ComposePath);

        compose.ShouldContain("OnlinePayments__PayUrl: https://${PUBLIC_DOMAIN:-no-public-site}/pay/\n");
        compose.ShouldContain("OnlinePayments__ReturnUrl: https://${PUBLIC_DOMAIN:-no-public-site}/pay/return\n");
        compose.ShouldContain("OnlinePayments__ResultUrl: https://${SITE_DOMAIN}/purchases\n");
        RepositoryFiles.ReadAllText("web/src/site/paths.ts").ShouldContain("purchases: \"/purchases\"");
    }

    [Fact]
    public void Compose_LeftOutOfTheServersSettings_BuyingIsClosed() =>
        RepositoryFiles.ReadAllText(ComposePath)
            .ShouldContain("OnlinePayments__Enabled: ${ONLINE_PAYMENTS_ENABLED:-false}\n");

    [GeneratedRegex(@"https://[^""]+")]
    private static partial Regex Address();

    [GeneratedRegex(@"/(?<pattern>\^[^/]+\$)/\.test\(authority\)")]
    private static partial Regex AuthorityPattern();

    [GeneratedRegex(@"<script(?<attributes>[^>]*)>")]
    private static partial Regex Script();
}
