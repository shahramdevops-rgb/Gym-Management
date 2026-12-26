using System.Globalization;
using System.Text.RegularExpressions;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Domain.Subscriptions;

namespace Gym.Api.IntegrationTests.Deployment;

/// <summary>
/// «قیمت‌ها» on the gym's public page and at <c>/plans/</c> (roadmap 17.1, BUSINESS_RULES.md §17).
/// </summary>
/// <remarks>
/// The two are static files, so the sessions and days are written in them by hand, while the rule
/// lives in <see cref="Subscription.DurationTable"/>. A change of the rule would otherwise leave the
/// gym's public address promising the old days.
/// </remarks>
public sealed partial class SitePricesPageTests
{
    private const string PublicPagePath = "web/public-site/index.html";
    private const string PlansPagePath = "web/public-site/plans/index.html";

    [Fact]
    public void PublicPage_TheBoxes_AreTheRulesTable()
    {
        var boxes = Box().Matches(ReadPage(PublicPagePath))
            .Select(match => (Number(match, "from"), Number(match, "to"), Number(match, "days")))
            .ToList();

        var expected = new List<(int, int, int)>();
        var from = Subscription.MinSessionCount;
        foreach (var (maxSessions, days) in Subscription.DurationTable)
        {
            expected.Add((from, maxSessions, days));
            from = maxSessions + 1;
        }

        boxes.ShouldBe(expected);
    }

    [Fact]
    public void PlansPage_EveryRow_HasTheDaysTheRuleGives()
    {
        var rows = Row().Matches(ReadPage(PlansPagePath)).ToList();

        rows.Count.ShouldBeGreaterThan(3);
        foreach (var row in rows)
        {
            var sessions = Number(row, "sessions");
            Number(row, "days").ShouldBe(Subscription.DurationDaysFor(sessions).Value, $"{sessions} sessions");
            // What site.js multiplies by is the row's own number.
            Number(row, "priced").ShouldBe(sessions);
        }

        Number(rows[0], "sessions").ShouldBe(Subscription.MinSessionCount);
        Number(rows[^1], "sessions").ShouldBe(Subscription.MaxSessionCount);
    }

    [Theory]
    [InlineData(PublicPagePath)]
    [InlineData(PlansPagePath)]
    public void Pages_NoPriceIsWrittenInThem(string path) =>
        // Only the API knows the price; one typed here would stay when the Owner changes it.
        ReadPage(path).ShouldNotContain("تومان");

    [Theory]
    [InlineData(PublicPagePath)]
    [InlineData(PlansPagePath)]
    public void Pages_BuyingIsOpen_LeadToTheBuyingPage(string path) =>
        ReadPage(path).ShouldContain("<a class=\"btn btn--bronze\" href=\"/app/buy\">خرید پلن</a>");

    [Theory]
    [InlineData(PublicPagePath)]
    [InlineData(PlansPagePath)]
    [InlineData("web/public-site/terms/index.html")]
    [InlineData("web/public-site/privacy/index.html")]
    public void Pages_BuyingIsOpen_NoneSaysItIsStillToCome(string path) =>
        ReadPage(path).ShouldNotContain("خرید آنلاین به\u200Cزودی");

    private static string ReadPage(string path) =>
        Whitespace().Replace(RepositoryFiles.ReadAllText(path), " ");

    /// <summary>A number of the page, Persian or English digits.</summary>
    private static int Number(Match match, string group) =>
        int.Parse(
            string.Concat(match.Groups[group].Value.Select(digit => (char)('0' + char.GetNumericValue(digit)))),
            CultureInfo.InvariantCulture);

    [GeneratedRegex(@"tier__sessions"">(?<from>\d+) تا (?<to>\d+) جلسه</h3> <p class=""tier__days"">(?<days>\d+) روز")]
    private static partial Regex Box();

    [GeneratedRegex(@"<th scope=""row"">(?<sessions>\d+) جلسه</th> <td>(?<days>\d+) روز</td> <td data-price-line data-price-of=""(?<priced>\d+)""")]
    private static partial Regex Row();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
