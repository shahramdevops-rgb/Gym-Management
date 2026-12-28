using System.Text.RegularExpressions;

using Gym.Api.IntegrationTests.Infrastructure;

namespace Gym.Api.IntegrationTests.Deployment;

/// <summary>
/// The eNamad's mark at the foot of the gym's public page (roadmap 17.5). The eNamad forbids any
/// change to the code it gives, and only production sends the Content-Security-Policy that could
/// keep its picture out, so neither slip would show in development.
/// </summary>
public sealed partial class EnamadMarkTests
{
    // As enamad.ir gave it on 1405/10/06, letter for letter.
    private const string Mark =
        "<a referrerpolicy='origin' target='_blank' href='https://trustseal.enamad.ir/?id=9455262&Code=6pr9NYDmYiZeFyoA8GiU41i5OhiX7irH'>"
        + "<img referrerpolicy='origin' src='https://trustseal.enamad.ir/logo.aspx?id=9455262&Code=6pr9NYDmYiZeFyoA8GiU41i5OhiX7irH' alt='' style='cursor:pointer' code='6pr9NYDmYiZeFyoA8GiU41i5OhiX7irH'></a>";

    [Fact]
    public void FirstPage_TheMark_IsExactlyWhatTheEnamadGave() =>
        RepositoryFiles.ReadAllText("web/public-site/index.html").ShouldContain(Mark);

    [Fact]
    public void PublicHostPolicy_Pictures_ComeFromTheSiteAndTheEnamadOnly() =>
        PublicPolicy().ShouldContain("img-src 'self' https://trustseal.enamad.ir;");

    [Fact]
    public void PublicHostPolicy_EverythingElse_StaysTheSitesOwn()
    {
        var policy = PublicPolicy();

        policy.ShouldContain("default-src 'self';");
        policy.ShouldContain("script-src 'self';");
        Regex.Count(policy, "https://").ShouldBe(1);
    }

    /// <summary>The first policy after the public host's block opens.</summary>
    private static string PublicPolicy()
    {
        var caddyfile = RepositoryFiles.ReadAllText("deploy/Caddyfile");
        var start = caddyfile.IndexOf("{$PUBLIC_DOMAIN:no-public-site} {", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);

        var match = PolicyHeader().Match(caddyfile, start);
        match.Success.ShouldBeTrue();

        return match.Groups["policy"].Value;
    }

    [GeneratedRegex("""Content-Security-Policy "(?<policy>[^"]+)"\s""")]
    private static partial Regex PolicyHeader();
}
