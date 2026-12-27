using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Infrastructure.Identity;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Discounts;

/// <summary>The Owner's page «کدهای تخفیف»: <c>/api/discount-codes</c> (BUSINESS_RULES.md §3 <i>Discount codes</i>, roadmap 17.8).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class DiscountCodesEndpointTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string Path = "/api/discount-codes";

    [Fact]
    public async Task Create_TheOwner_KeepsTheCodeAndListsIt()
    {
        var (owner, token, _) = await DeskAsync();
        var member = await AddMemberAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body(" yalda۵ ", maxUses: 10, memberId: member.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var code = (await ListAsync(owner, token)).ShouldHaveSingleItem();
        code.GetProperty("code").GetString().ShouldBe("YALDA5");
        code.GetProperty("kind").GetString().ShouldBe("Percent");
        code.GetProperty("value").GetDecimal().ShouldBe(20m);
        code.GetProperty("maxUses").GetInt32().ShouldBe(10);
        code.GetProperty("memberFullName").GetString().ShouldBe(member.FullName);
        code.GetProperty("state").GetString().ShouldBe("Active");
        code.GetProperty("uses").GetInt32().ShouldBe(0);
    }

    [Theory]
    [InlineData("ab", "Percent", 20, 7, "code", "Discounts.CodeInvalid")]
    [InlineData("YALDA", "Percent", 100, 7, "value", "Discounts.PercentInvalid")]
    [InlineData("YALDA", "Amount", 0, 7, "value", "Discounts.AmountInvalid")]
    [InlineData("YALDA", "Percent", 20, -1, null, "Discounts.LastDayInPast")]
    public async Task Create_WhatNoCodeMayBe_IsRefused(string code, string kind, int value, int days, string? field, string error)
    {
        var (owner, token, _) = await DeskAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body(code, kind, value, days));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.ReadJsonAsync();
        var found = field is null
            ? body.GetProperty("code").GetString()
            : body.GetProperty("errors").GetProperty(field)[0].GetProperty("code").GetString();
        found.ShouldBe(error);
        (await ListAsync(owner, token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Create_TheSameLettersInAnotherSpelling_IsRefusedThoughTheFirstIsStopped()
    {
        var (owner, token, _) = await DeskAsync();
        var first = await CreateAsync(owner, token, "YALDA");
        await PostAsync(owner, token, $"{Path}/{first}/stop");

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body("yalda"));

        await ShouldFailAsync(response, HttpStatusCode.Conflict, "Discounts.CodeAlreadyExists");
    }

    [Fact]
    public async Task Create_ForAMemberWhoIsNotThere_IsRefused()
    {
        var (owner, token, _) = await DeskAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, Path, Body("YALDA", memberId: Guid.CreateVersion7()));

        await ShouldFailAsync(response, HttpStatusCode.NotFound, "Members.NotFound");
    }

    [Fact]
    public async Task Everything_Staff_Returns403()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        using var client = Fixture.CreateClient();
        var token = await client.LoginForAccessTokenAsync("staff", TestUsers.Password);
        var code = await TestDiscounts.AddAsync(Fixture);

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, Path, null),
            (HttpMethod.Post, Path, Body("NOROOZ")),
            (HttpMethod.Post, $"{Path}/{code.Id}/stop", null),
            (HttpMethod.Post, $"{Path}/{code.Id}/resume", null),
        })
        {
            using var response = await SendAsync(client, token, method, path, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
        }
    }

    [Fact]
    public async Task StopAndResume_ChangeWhetherItMayBeUsed()
    {
        var (_, _, _) = await BuyerAsync();
        var (owner, token, _) = await DeskAsync();
        var member = await AddMemberAsync("+989121234568");
        var id = await CreateAsync(owner, token, "YALDA");
        var preview = $"/api/members/{member.Id}/discounted-price?code=yalda&sessionCount=10";

        (await PostAsync(owner, token, $"{Path}/{id}/stop")).GetProperty("state").GetString().ShouldBe("Stopped");
        using (var stopped = await SendAsync(owner, token, HttpMethod.Get, preview))
        {
            await ShouldFailAsync(stopped, HttpStatusCode.UnprocessableEntity, "Discounts.Stopped");
        }

        (await PostAsync(owner, token, $"{Path}/{id}/resume")).GetProperty("state").GetString().ShouldBe("Active");
        var price = await GetOkAsync(owner, token, preview);
        price.GetProperty("code").GetString().ShouldBe("YALDA");
        price.GetProperty("fullPrice").GetDecimal().ShouldBe(1_500_000m);
        price.GetProperty("discountAmount").GetDecimal().ShouldBe(300_000m);
        price.GetProperty("price").GetDecimal().ShouldBe(1_200_000m);
    }

    [Fact]
    public async Task StopAndResume_ManyAtOnce_AllGetAnAnswer()
    {
        var (owner, token, _) = await DeskAsync();
        var id = await CreateAsync(owner, token, "YALDA");

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => SendAsync(owner, token, HttpMethod.Post, $"{Path}/{id}/stop")));

        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.OK);
        (await ListAsync(owner, token)).ShouldHaveSingleItem().GetProperty("state").GetString().ShouldBe("Stopped");
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Stop_ACodeThatIsNotThere_Returns404()
    {
        var (owner, token, _) = await DeskAsync();

        using var response = await SendAsync(owner, token, HttpMethod.Post, $"{Path}/{Guid.CreateVersion7()}/stop");

        await ShouldFailAsync(response, HttpStatusCode.NotFound, "Discounts.CodeNotFound");
    }

    private object Body(string code, string kind = "Percent", decimal value = 20m, int days = 7, int? maxUses = null, Guid? memberId = null) =>
        new { code, kind, value, lastDay = Fixture.Services.GetRequiredService<IGymCalendar>().Today().AddDays(days), maxUses, memberId };

    private async Task<Guid> CreateAsync(HttpClient client, string token, string code)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, Path, Body(code));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));

        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        return await response.ReadJsonAsync();
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient client, string token) =>
        [.. (await GetOkAsync(client, token, Path)).GetProperty("items").EnumerateArray()];
}
