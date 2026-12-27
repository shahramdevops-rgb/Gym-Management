using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Cafe;
using Gym.Domain.Cafe;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Cafe;

/// <summary>
/// One order sent twice, because the answer to the first was lost, is written once (BUSINESS_RULES.md
/// §8, roadmap 18.4): for every buyer, every way of paying it, and both of them at one moment.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class CafeOrderRequestTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const decimal Price = 60_000m;

    private static int _suffix;

    public enum Buyer
    {
        WalkIn,
        Member,
        MemberInside,
        Guest,
    }

    [Theory]
    [InlineData(Buyer.WalkIn, "Cash")]
    [InlineData(Buyer.Member, "Cash")]
    [InlineData(Buyer.Member, "Wallet")]
    [InlineData(Buyer.Member, null)]
    [InlineData(Buyer.MemberInside, "Card")]
    [InlineData(Buyer.MemberInside, null)]
    [InlineData(Buyer.Guest, "Cash")]
    [InlineData(Buyer.Guest, null)]
    public async Task CreateOrder_SameRequestTwice_Returns409AlreadyEnteredAndWritesOne(Buyer buyer, string? method)
    {
        var (client, token) = await SignInAsync();
        // The wallet holds this one order and no more: the second must hear that it is entered, not
        // that the money is short.
        var who = await BuyerAsync(client, token, buyer, balance: method == "Wallet" ? Price : 0m);
        var order = new Order(who.MemberId, who.AttendanceId, await AddProductAsync(client, token), Method: method);

        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();
        using var second = await SendAsync(client, token, order);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEntered");
        (await CountAsync()).ShouldBe((1, method is null ? 0 : 1));
    }

    /// <summary>
    /// A member's order at the till joins their open visit by itself, so the one sent again from the
    /// locker's box, which names the visit, is still the same order.
    /// </summary>
    [Fact]
    public async Task CreateOrder_SentFromTheTillThenFromTheLocker_IsTheSameOrder()
    {
        var (client, token) = await SignInAsync();
        var inside = await BuyerAsync(client, token, Buyer.MemberInside);
        var fromTheTill = new Order(inside.MemberId, AttendanceId: null, await AddProductAsync(client, token), Method: null);

        (await SendAsync(client, token, fromTheTill)).EnsureSuccessStatusCode().Dispose();
        using var second = await SendAsync(client, token, fromTheTill with { AttendanceId = inside.AttendanceId });

        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEntered");
        (await CountAsync()).Orders.ShouldBe(1);
    }

    [Theory]
    [InlineData("Cash")]
    [InlineData("Wallet")]
    [InlineData(null)]
    public async Task CreateOrder_SameRequestSeveralTimesAtOnce_WritesOneAndTellsTheRest(string? method)
    {
        var (client, token) = await SignInAsync();
        var member = await BuyerAsync(client, token, Buyer.Member, balance: Price);
        var order = new Order(member.MemberId, AttendanceId: null, await AddProductAsync(client, token), Method: method);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SendAsync(client, token, order)));

        try
        {
            responses.Count(response => response.StatusCode == HttpStatusCode.Created).ShouldBe(1);
            foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.Created))
            {
                (await refused.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEntered");
            }
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        // Left unpaid at the till, it came off the wallet by itself (§18), once as well.
        (await CountAsync()).ShouldBe((1, 1));
        (await TestWallets.BalanceAsync(client, token, member.MemberId!.Value)).ShouldBe(method == "Cash" ? Price : 0m);
    }

    [Theory]
    [InlineData("quantity")]
    [InlineData("product")]
    [InlineData("more")]
    [InlineData("method")]
    [InlineData("unpaid")]
    [InlineData("buyer")]
    public async Task CreateOrder_SameRequestWithSomethingChanged_SaysItIsAnotherOrderAndWritesNothing(string change)
    {
        var (client, token) = await SignInAsync();
        var member = await BuyerAsync(client, token, Buyer.Member);
        var first = new Order(member.MemberId, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash");
        var other = await AddProductAsync(client, token);
        var changed = change switch
        {
            "quantity" => first with { Quantity = 2 },
            "product" => first with { ProductId = other },
            "more" => first with { AlsoProductId = other },
            "method" => first with { Method = "Card" },
            "unpaid" => first with { Method = null },
            "buyer" => first with { MemberId = null },
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };

        (await SendAsync(client, token, first)).EnsureSuccessStatusCode().Dispose();
        using var second = await SendAsync(client, token, changed);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEnteredDifferently");
        (await CountAsync()).ShouldBe((1, 1));
    }

    /// <summary>Since the first was written its product may have run out, and the desk still has to hear of it.</summary>
    [Fact]
    public async Task CreateOrder_ProductSwitchedOffBeforeTheSecondTry_StillSaysItIsEntered()
    {
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash");
        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();
        await ExecuteAsync("UPDATE products SET is_active = false");

        using var second = await SendAsync(client, token, order);

        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEntered");
    }

    [Fact]
    public async Task CreateOrder_FirstOneCancelledMeanwhile_IsNotTakenForThisOne()
    {
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash");
        using var first = await SendAsync(client, token, order);
        var saved = await ReadAsync<CafeOrderResponse>(first);
        (await SendAsync(client, token, HttpMethod.Post, $"/api/cafe/orders/{saved.Id}/cancel", new { reason = "اشتباه" }))
            .EnsureSuccessStatusCode().Dispose();

        using var second = await SendAsync(client, token, order);

        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEnteredDifferently");
        (await CountAsync()).Orders.ShouldBe(1);
    }

    /// <summary>A refused order wrote nothing, so its key is still free for the corrected one.</summary>
    [Fact]
    public async Task CreateOrder_RefusedThenCorrected_IsWritten()
    {
        var (client, token) = await SignInAsync();
        var unpaid = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: null);

        using var refused = await SendAsync(client, token, unpaid);
        using var corrected = await SendAsync(client, token, unpaid with { Method = "Cash" });

        (await refused.ReadErrorCodeAsync()).ShouldBe("CafeOrders.WalkInMustBePaidInFull");
        corrected.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CountAsync()).ShouldBe((1, 1));
    }

    [Fact]
    public async Task CreateOrder_TwoAlikeWithTheirOwnRequests_WritesBoth()
    {
        // Two people buy the same bottle of water within a minute: nothing but the key tells them apart.
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash");

        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();
        (await SendAsync(client, token, order with { RequestId = Guid.CreateVersion7() })).EnsureSuccessStatusCode().Dispose();

        (await CountAsync()).ShouldBe((2, 2));
    }

    [Fact]
    public async Task CreateOrder_FromAPageWithoutTheKey_IsTakenAsBefore()
    {
        // A till left open over a release sends none; it goes on selling.
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash")
        {
            RequestId = null,
        };

        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();
        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();

        (await CountAsync()).ShouldBe((2, 2));
    }

    [Fact]
    public async Task CreateOrder_EmptyRequestId_Returns400()
    {
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash")
        {
            RequestId = Guid.Empty,
        };

        using var response = await SendAsync(client, token, order);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CountAsync()).Orders.ShouldBe(0);
    }

    [Fact]
    public async Task Database_TwoOrdersWithOneRequest_AreRefused()
    {
        var (client, token) = await SignInAsync();
        var order = new Order(MemberId: null, AttendanceId: null, await AddProductAsync(client, token), Method: "Cash");
        (await SendAsync(client, token, order)).EnsureSuccessStatusCode().Dispose();
        (await SendAsync(client, token, order with { RequestId = Guid.CreateVersion7() })).EnsureSuccessStatusCode().Dispose();

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync("UPDATE cafe_orders SET request_id = '0199a000-0000-7000-8000-000000000001'"));

        exception.ConstraintName.ShouldBe("ix_cafe_orders_request_id");
    }

    // ---- Helpers ----

    /// <summary>One order as the desk sends it. A copy keeps its key, as sending it again does.</summary>
    private sealed record Order(Guid? MemberId, Guid? AttendanceId, Guid ProductId, string? Method)
    {
        public int Quantity { get; init; } = 1;

        public Guid? AlsoProductId { get; init; }

        public Guid? RequestId { get; init; } = Guid.CreateVersion7();

        public object Body()
        {
            var items = new List<CafeOrderLineBody> { new(ProductId, Quantity) };
            if (AlsoProductId is { } also)
            {
                items.Add(new CafeOrderLineBody(also, 1));
            }

            var total = Price * items.Sum(item => item.Quantity);

            return new
            {
                MemberId,
                AttendanceId,
                items,
                payment = Method is null ? null : new { amount = total, method = Method },
                RequestId,
            };
        }
    }

    private sealed record CafeOrderLineBody(Guid ProductId, int Quantity);

    private async Task<(HttpClient Client, string Token)> SignInAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "desk", role: Roles.Staff);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("desk", TestUsers.Password));
    }

    private async Task<(Guid? MemberId, Guid? AttendanceId)> BuyerAsync(
        HttpClient client, string token, Buyer buyer, decimal balance = 0m)
    {
        switch (buyer)
        {
            case Buyer.WalkIn:
                return (null, null);
            case Buyer.Guest:
                return (null, (await TestGuests.CheckInOkAsync(client, token)).Id);
        }

        var suffix = Interlocked.Increment(ref _suffix);
        var member = TestMembers.Seed($"عضو {suffix}", $"+98917{suffix:D7}");
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Members.Add(member);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        if (balance > 0)
        {
            await TestWallets.ConfigureAsync(Fixture);
            await TestWallets.ChargeOkAsync(client, token, member.Id, balance);
        }

        if (buyer == Buyer.Member)
        {
            return (member.Id, null);
        }

        var plan = await TestPlans.AddAsync(Fixture);
        (await SendAsync(client, token, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions", plan.Body))
            .EnsureSuccessStatusCode().Dispose();

        return (member.Id, (await TestLockers.CheckInOkAsync(client, token, member.Id)).Id);
    }

    private static async Task<Guid> AddProductAsync(HttpClient client, string token)
    {
        var suffix = Interlocked.Increment(ref _suffix);
        using var added = await SendAsync(
            client, token, HttpMethod.Post, "/api/cafe/categories", new { name = $"نوشیدنی {suffix}" });
        var category = await ReadAsync<ProductCategoryResponse>(added);
        using var product = await SendAsync(
            client, token, HttpMethod.Post, "/api/cafe/products", new { name = $"آب {suffix}", categoryId = category.Id, price = Price });

        return (await ReadAsync<ProductResponse>(product)).Id;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, Order order) =>
        SendAsync(client, token, HttpMethod.Post, "/api/cafe/orders", order.Body());

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string token, HttpMethod method, string path, object body) =>
            client.SendAsync(
                new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) }.WithBearer(token),
                TestContext.Current.CancellationToken);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    /// <summary>How many orders there are, and how many payments of one.</summary>
    private async Task<(int Orders, int Payments)> CountAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return (
            await db.Set<CafeOrder>().CountAsync(TestContext.Current.CancellationToken),
            await db.Payments.CountAsync(payment => payment.CafeOrderId != null, TestContext.Current.CancellationToken));
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = Fixture.CreateScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }
}
