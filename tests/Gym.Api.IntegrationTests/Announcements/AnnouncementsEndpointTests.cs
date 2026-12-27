using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Infrastructure.Identity;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Announcements;

/// <summary>The Owner's page «اعلان‌ها»: <c>/api/announcements</c> (BUSINESS_RULES.md §19, roadmap 17.9).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AnnouncementsEndpointTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string Path = "/api/announcements";

    [Fact]
    public async Task Create_TheOwner_KeepsItAndListsItTheNewestFirst()
    {
        var (owner, token, _) = await DeskAsync();
        var member = await AddMemberAsync();
        var code = await TestDiscounts.AddAsync(Fixture, memberId: member.Id);
        await PostOkAsync(owner, token, Path, Body(title: "اولی"));

        using var response = await SendAsync(
            owner, token, HttpMethod.Post, Path, Body(title: " هدیهٔ شما ", audience: "OneMember", memberId: member.Id, codeId: code.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var list = await ListAsync(owner, token);
        list.Select(item => item.GetProperty("title").GetString()).ShouldBe(["هدیهٔ شما", "اولی"]);
        list[0].GetProperty("audience").GetString().ShouldBe("OneMember");
        list[0].GetProperty("memberFullName").GetString().ShouldBe(member.FullName);
        list[0].GetProperty("discountCode").GetString().ShouldBe("YALDA");
        list[0].GetProperty("state").GetString().ShouldBe("Shown");
        list[0].GetProperty("seenCount").GetInt32().ShouldBe(0);
        list[1].GetProperty("discountCode").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("", "متن", "ActiveMembers", null, "title", "Announcements.TitleRequired")]
    [InlineData("عنوان", "  ", "ActiveMembers", null, "text", "Announcements.TextRequired")]
    [InlineData("عنوان", "متن", "PlanEnded", null, "endedWithinDays", "Announcements.EndedWithinDaysInvalid")]
    [InlineData("عنوان", "متن", "PlanEnded", 0, "endedWithinDays", "Announcements.EndedWithinDaysInvalid")]
    [InlineData("عنوان", "متن", "OneMember", null, "memberId", "Announcements.MemberRequired")]
    public async Task Create_WhatNoAnnouncementMayBe_SaysWhichField(
        string title, string text, string audience, int? days, string field, string error)
    {
        var (owner, token, _) = await DeskAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body(title, text, audience, days));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadJsonAsync()).GetProperty("errors").GetProperty(field)[0].GetProperty("code").GetString().ShouldBe(error);
        (await ListAsync(owner, token)).ShouldBeEmpty();
    }

    /// <summary>Left out, it must not mean every member: the one it was for would be dropped in silence.</summary>
    [Fact]
    public async Task Create_WithoutWhoItIsFor_IsRefused()
    {
        var (owner, token, _) = await DeskAsync();
        var lastDay = Fixture.Services.GetRequiredService<IGymCalendar>().Today().AddDays(7);

        using var response = await SendAsync(
            owner, token, HttpMethod.Post, Path, new { title = "عنوان", text = "متن", lastDay, memberId = Guid.CreateVersion7() });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ListAsync(owner, token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Create_ALastDayThatCannotBe_IsRefused()
    {
        var (owner, token, _) = await DeskAsync();
        var code = await TestDiscounts.AddAsync(Fixture);

        using var past = await SendAsync(owner, token, HttpMethod.Post, Path, Body(days: -1));
        using var afterTheCode = await SendAsync(owner, token, HttpMethod.Post, Path, Body(days: 8, codeId: code.Id));

        await ShouldFailAsync(past, HttpStatusCode.BadRequest, "Announcements.LastDayInPast");
        await ShouldFailAsync(afterTheCode, HttpStatusCode.BadRequest, "Announcements.LastDayAfterCode");
    }

    [Fact]
    public async Task Create_OneMembersCodeForEveryone_IsRefused()
    {
        var (owner, token, _) = await DeskAsync();
        var member = await AddMemberAsync();
        var code = await TestDiscounts.AddAsync(Fixture, memberId: member.Id);

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body(codeId: code.Id));

        await ShouldFailAsync(response, HttpStatusCode.BadRequest, "Announcements.CodeIsOneMembers");
    }

    [Fact]
    public async Task Create_ForWhoOrWithWhatIsNotThere_IsRefused()
    {
        var (owner, token, _) = await DeskAsync();
        var gone = await AddMemberAsync();
        await DeactivateAsync(gone.Id);

        using var nobody = await SendAsync(
            owner, token, HttpMethod.Post, Path, Body(audience: "OneMember", memberId: Guid.CreateVersion7()));
        using var inactive = await SendAsync(owner, token, HttpMethod.Post, Path, Body(audience: "OneMember", memberId: gone.Id));
        using var noCode = await SendAsync(owner, token, HttpMethod.Post, Path, Body(codeId: Guid.CreateVersion7()));

        await ShouldFailAsync(nobody, HttpStatusCode.NotFound, "Members.NotFound");
        await ShouldFailAsync(inactive, HttpStatusCode.UnprocessableEntity, "Members.Inactive");
        await ShouldFailAsync(noCode, HttpStatusCode.NotFound, "Discounts.CodeNotFound");
    }

    [Fact]
    public async Task TakeBack_TwiceAtOnce_BothGetAnAnswer()
    {
        var (owner, token, _) = await DeskAsync();
        var id = (await PostOkAsync(owner, token, Path, Body())).GetProperty("id").GetGuid();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => SendAsync(owner, token, HttpMethod.Post, $"{Path}/{id}/take-back")));

        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.OK);
        (await ListAsync(owner, token)).ShouldHaveSingleItem().GetProperty("state").GetString().ShouldBe("TakenBack");
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task TakeBack_OneThatIsNotThere_Returns404()
    {
        var (owner, token, _) = await DeskAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, $"{Path}/{Guid.CreateVersion7()}/take-back");

        await ShouldFailAsync(response, HttpStatusCode.NotFound, "Announcements.NotFound");
    }

    [Fact]
    public async Task Everything_Staff_Returns403()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        using var client = Fixture.CreateClient();
        var token = await client.LoginForAccessTokenAsync("staff", TestUsers.Password);

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, Path, null),
            (HttpMethod.Post, Path, Body()),
            (HttpMethod.Post, $"{Path}/{Guid.CreateVersion7()}/take-back", null),
        })
        {
            using var response = await SendAsync(client, token, method, path, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
        }
    }

    private object Body(
        string title = "تخفیف یلدا", string text = "تا جمعه", string audience = "ActiveMembers", int? endedWithinDays = null,
        Guid? memberId = null, int days = 7, Guid? codeId = null) =>
        new
        {
            title,
            text,
            audience,
            endedWithinDays,
            memberId,
            lastDay = Fixture.Services.GetRequiredService<IGymCalendar>().Today().AddDays(days),
            discountCodeId = codeId,
        };

    private static async Task<List<JsonElement>> ListAsync(HttpClient client, string token) =>
        [.. (await GetOkAsync(client, token, Path)).GetProperty("items").EnumerateArray()];
}
