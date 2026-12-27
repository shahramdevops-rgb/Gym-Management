using Gym.Application.Common;
using Gym.Domain.Discounts;
using Gym.Infrastructure.Persistence;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Infrastructure;

/// <summary>
/// A discount code set up as a precondition for testing a sale (BUSINESS_RULES.md §3 <i>Discount codes</i>,
/// roadmap 17.8). Making one through the API is <c>DiscountCodesEndpointTests</c>' own subject.
/// </summary>
internal static class TestDiscounts
{
    internal static async Task<DiscountCode> AddAsync(
        DatabaseFixture fixture, string code = "YALDA", DiscountKind kind = DiscountKind.Percent, decimal value = 20m,
        int? maxUses = null, Guid? memberId = null)
    {
        await using var scope = fixture.CreateScope();
        var today = scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var created = DiscountCode.Create(code, kind, value, today.AddDays(7), maxUses, memberId, today).Value;
        db.DiscountCodes.Add(created);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return created;
    }
}
