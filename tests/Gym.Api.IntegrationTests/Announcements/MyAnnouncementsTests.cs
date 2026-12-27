using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Application.Announcements;
using Gym.Application.Common;
using Gym.Domain.Announcements;
using Gym.Domain.Discounts;
using Gym.Domain.Members;
using Gym.Infrastructure.Persistence;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Announcements;

/// <summary>«اعلان‌ها» in the member's app: <c>/api/site/me/announcements</c> (BUSINESS_RULES.md §19, roadmap 17.9).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class MyAnnouncementsTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string Path = "/api/site/me/announcements";
    private const string SeenPath = $"{Path}/seen";

    [Fact]
    public async Task Get_EveryKindOfAudience_ShowsWhatIsForThisMember()
    {
        var (member, client, token) = await BuyerAsync();
        var other = await AddMemberAsync("+989121234568");
        await AddAsync("همه");
        await AddAsync("پلن تمام‌شده", AnnouncementAudience.PlanEnded, days: 90);
        await AddAsync("فقط من", AnnouncementAudience.OneMember, memberId: member.Id);
        await AddAsync("دیگری", AnnouncementAudience.OneMember, memberId: other.Id);

        // Never had a plan, so none of theirs has ended.
        (await TitlesAsync(client, token)).ShouldBe(["فقط من", "همه"]);
    }

    [Fact]
    public async Task Get_PlanEnded_FollowsTheMembersPlans()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await AddAsync("برگردید", AnnouncementAudience.PlanEnded, days: 90);

        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        (await TitlesAsync(client, token)).ShouldBeEmpty();

        // 10 sessions are 30 days: moved back by 40, it ended 11 days ago.
        await ExecuteAsync("UPDATE subscriptions SET start_date = start_date - 40, end_date = end_date - 40");
        (await TitlesAsync(client, token)).ShouldBe(["برگردید"]);

        await ExecuteAsync("UPDATE subscriptions SET start_date = start_date - 80, end_date = end_date - 80");
        (await TitlesAsync(client, token)).ShouldBeEmpty();

        // One bought again, and they are nobody's lost member any more.
        await ExecuteAsync("UPDATE subscriptions SET start_date = start_date + 80, end_date = end_date + 80");
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        (await TitlesAsync(client, token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_OverOrTakenBack_IsGone()
    {
        var (_, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var over = await AddAsync("دیروز");
        var takenBack = await AddAsync("برداشته");
        await AddAsync("مانده");
        await ExecuteAsync($"UPDATE announcements SET last_day = last_day - 8 WHERE id = '{over}'");

        using (var response = await SendAsync(desk, deskToken, HttpMethod.Post, $"/api/announcements/{takenBack}/take-back"))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await TitlesAsync(client, token)).ShouldBe(["مانده"]);
    }

    [Fact]
    public async Task Get_ASiteUser_IsInNoGroup()
    {
        await AddSiteUserAsync();
        using var client = Fixture.CreateClient();
        var token = await SignInAsync(client);
        await AddAsync("همه");

        (await TitlesAsync(client, token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAndSeen_AMemberDeactivatedSinceSigningIn_Returns403()
    {
        var (member, client, token) = await BuyerAsync();
        var id = await AddAsync("همه");
        await DeactivateAsync(member.Id);

        using var get = await SendAsync(client, token, HttpMethod.Get, Path);
        using var seen = await SendAsync(client, token, HttpMethod.Post, SeenPath, new { ids = new[] { id } });

        get.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        seen.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SeenAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Seen_WhatWasOnThePage_IsNewNoMoreAndIsCounted()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var read = await AddAsync("خوانده");
        var foreign = await AddAsync("دیگری", AnnouncementAudience.OneMember, memberId: (await AddMemberAsync("+989121234568")).Id);
        await AddAsync("تازه‌تر");
        (await ItemsAsync(client, token)).ShouldAllBe(item => item.GetProperty("isNew").GetBoolean());

        var after = await PostOkAsync(client, token, SeenPath, new { ids = new[] { read, foreign, Guid.CreateVersion7() } });

        NewOnes(after).ShouldBe(["تازه‌تر"]);
        (await SeenAsync()).ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            row => row.AnnouncementId.ShouldBe(read),
            row => row.MemberId.ShouldBe(member.Id));
        var listed = (await GetOkAsync(desk, deskToken, "/api/announcements")).GetProperty("items").EnumerateArray();
        listed.ToDictionary(item => item.GetProperty("id").GetGuid(), item => item.GetProperty("seenCount").GetInt32())[read].ShouldBe(1);
    }

    [Fact]
    public async Task Seen_ManyTabsAtOnce_CountsTheMemberOnce()
    {
        var (_, client, token) = await BuyerAsync();
        var id = await AddAsync("همه");

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => SendAsync(client, token, HttpMethod.Post, SeenPath, new { ids = new[] { id } })));

        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.OK);
        (await SeenAsync()).Count.ShouldBe(1);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Seen_NoIds_ChangesNothing()
    {
        var (_, client, token) = await BuyerAsync();
        await AddAsync("همه");

        NewOnes(await PostOkAsync(client, token, SeenPath, new { })).ShouldBe(["همه"]);
    }

    /// <summary>The member's lock already keeps two tabs apart, so the database's own word is proved without it.</summary>
    [Fact]
    public async Task Seen_ASecondRowForTheSameMember_IsRefusedByTheDatabase()
    {
        var member = await AddMemberAsync();
        var id = await AddAsync("همه");
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SeenAnnouncements.AddRange(new SeenAnnouncement(id, member.Id), new SeenAnnouncement(id, member.Id));

        var exception = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        exception.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe(AnnouncementConstraints.SeenOncePerMember);
    }

    [Fact]
    public async Task AuditLog_WhatIsOneMembers_NamesThemAndIsFoundByThem()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var theirs = await AddAsync("فقط من", AnnouncementAudience.OneMember, memberId: member.Id);
        var everyones = await AddAsync("همه");
        await PostOkAsync(client, token, SeenPath, new { ids = new[] { everyones } });

        var found = await RowsAsync($"/api/audit-logs?pageSize=100&includeSignIns=true&memberId={member.Id}");
        var all = await RowsAsync("/api/audit-logs?pageSize=100&entityType=Announcement");

        found.Count(row => row.GetProperty("entityType").GetString() == "SeenAnnouncement").ShouldBe(1);
        found.Where(row => row.GetProperty("entityType").GetString() == "Announcement")
            .ShouldHaveSingleItem().GetProperty("entityId").GetString().ShouldBe(theirs.ToString());
        found.ShouldAllBe(row => row.GetProperty("memberFullName").GetString() == member.FullName);
        all.Single(row => row.GetProperty("entityId").GetString() == everyones.ToString())
            .GetProperty("memberId").ValueKind.ShouldBe(JsonValueKind.Null);

        async Task<List<JsonElement>> RowsAsync(string path) =>
            [.. (await GetOkAsync(desk, deskToken, path)).GetProperty("items").EnumerateArray()];
    }

    /// <summary>A row for each member who saw one would fill a day of the log (§11 <i>The audit screen</i>).</summary>
    [Fact]
    public async Task Seen_InTheAuditLog_IsHiddenUnlessAskedFor()
    {
        var (_, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var id = await AddAsync("همه");
        await PostOkAsync(client, token, SeenPath, new { ids = new[] { id } });

        (await AuditedTypesAsync("/api/audit-logs?pageSize=100")).ShouldContain("Announcement");
        (await AuditedTypesAsync("/api/audit-logs?pageSize=100")).ShouldNotContain("SeenAnnouncement");
        (await AuditedTypesAsync("/api/audit-logs?pageSize=100&includeSignIns=true")).ShouldContain("SeenAnnouncement");

        async Task<List<string?>> AuditedTypesAsync(string path) =>
            [.. (await GetOkAsync(desk, deskToken, path)).GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("entityType").GetString())];
    }

    [Fact]
    public async Task Get_ACode_ComesWithWhatItTakesOffAndWhyItDoesNotWork()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var open = await TestDiscounts.AddAsync(Fixture, "OPEN");
        var used = await TestDiscounts.AddAsync(Fixture, "USED", DiscountKind.Amount, 100_000m);
        var full = await TestDiscounts.AddAsync(Fixture, "FULL", maxUses: 1);
        var stopped = await TestDiscounts.AddAsync(Fixture, "STOPPED");
        foreach (var code in new[] { open, used, full, stopped })
        {
            await AddAsync(code.Code, code: code);
        }

        await AddAsync("بی‌کد");
        var other = await AddMemberAsync("+989121234568");
        await PostOkAsync(desk, deskToken, $"/api/members/{member.Id}/subscriptions", new { sessionCount = 10, discountCode = "USED" });
        await PostOkAsync(desk, deskToken, $"/api/members/{other.Id}/subscriptions", new { sessionCount = 10, discountCode = "FULL" });
        await PostOkAsync(desk, deskToken, $"/api/discount-codes/{stopped.Id}/stop", new { });

        var codes = (await ItemsAsync(client, token))
            .ToDictionary(item => item.GetProperty("title").GetString()!, item => item.GetProperty("discountCode"));

        codes["بی‌کد"].ValueKind.ShouldBe(JsonValueKind.Null);
        codes["OPEN"].GetProperty("code").GetString().ShouldBe("OPEN");
        codes["OPEN"].GetProperty("kind").GetString().ShouldBe("Percent");
        codes["OPEN"].GetProperty("value").GetDecimal().ShouldBe(20m);
        Refusal("OPEN").ShouldBeNull();
        Refusal("USED").ShouldBe("Discounts.AlreadyUsed");
        Refusal("FULL").ShouldBe("Discounts.UsedUp");
        Refusal("STOPPED").ShouldBe("Discounts.Stopped");

        string? Refusal(string title) => codes[title].GetProperty("refusal").GetString();
    }

    /// <summary>The bell asks on every opening of the app, so its cost must not grow with the list.</summary>
    [Fact]
    public async Task Get_ManyWithCodesInsteadOfOne_SendsNoMoreQueries()
    {
        QueryCounter? counter = null;
        await using var host = Fixture.CreateHost(services =>
        {
            services.AddSingleton(provider => counter = new QueryCounter(provider.GetRequiredService<IHttpContextAccessor>()));
            services.ConfigureDbContext<AppDbContext>((provider, options) => options.AddInterceptors(provider.GetRequiredService<QueryCounter>()));
        });
        var (_, _, token) = await BuyerAsync();
        using var client = DatabaseFixture.CreateClient(host);

        await AddAsync("یک", code: await TestDiscounts.AddAsync(Fixture, "CODE0", maxUses: 5));
        var withOne = await CountAsync();
        for (var number = 1; number <= 8; number++)
        {
            await AddAsync("باز هم", code: await TestDiscounts.AddAsync(Fixture, $"CODE{number}", maxUses: 5));
        }

        (await CountAsync()).ShouldBe(withOne);

        async Task<int> CountAsync()
        {
            var key = Guid.CreateVersion7().ToString();
            var request = new HttpRequestMessage(HttpMethod.Get, Path).WithBearer(token);
            request.Headers.Add(QueryCounter.HeaderName, key);
            using var response = await client.SendAsync(request, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);

            return counter.ShouldNotBeNull().CountFor(key);
        }
    }

    [Fact]
    public async Task Database_AGroupWithoutWhatItNeeds_IsRefused()
    {
        var id = await AddAsync("همه");

        foreach (var change in new[] { "audience = 'PlanEnded'", "ended_within_days = 5", "audience = 'OneMember'" })
        {
            var exception = await Should.ThrowAsync<PostgresException>(() =>
                ExecuteAsync($"UPDATE announcements SET {change} WHERE id = '{id}'"));
            exception.ConstraintName.ShouldBe("ck_announcements_audience", change);
        }
    }

    /// <summary>One set up as a precondition; writing one through the API is <c>AnnouncementsEndpointTests</c>' own subject.</summary>
    private async Task<Guid> AddAsync(
        string title, AnnouncementAudience audience = AnnouncementAudience.ActiveMembers, int? days = null, Guid? memberId = null,
        DiscountCode? code = null)
    {
        await using var scope = Fixture.CreateScope();
        var today = scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var announcement = Announcement.Create(title, "متن", audience, days, memberId, today.AddDays(7), code, today).Value;
        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(Ct);

        return announcement.Id;
    }

    private async Task<List<SeenAnnouncement>> SeenAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SeenAnnouncements.AsNoTracking().ToListAsync(Ct);
    }

    private static async Task<List<JsonElement>> ItemsAsync(HttpClient client, string token) =>
        [.. (await GetOkAsync(client, token, Path)).GetProperty("items").EnumerateArray()];

    private static async Task<List<string?>> TitlesAsync(HttpClient client, string token) =>
        [.. (await ItemsAsync(client, token)).Select(item => item.GetProperty("title").GetString())];

    private static List<string?> NewOnes(JsonElement response) =>
        [.. response.GetProperty("items").EnumerateArray()
            .Where(item => item.GetProperty("isNew").GetBoolean())
            .Select(item => item.GetProperty("title").GetString())];
}
