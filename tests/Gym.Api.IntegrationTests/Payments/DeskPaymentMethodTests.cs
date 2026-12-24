using FluentValidation.Results;

using Gym.Application.Attendances.SettleGuestVisit;
using Gym.Application.Cafe.CreateCafeOrder;
using Gym.Application.Payments.RegisterPayment;
using Gym.Application.Payments.SettleMemberDebt;
using Gym.Domain.Payments;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// Every request that takes money at the desk accepts the desk's three methods and refuses the
/// wallet (BUSINESS_RULES.md §18, roadmap 18.1): no handler checks a balance before 18.3. One that
/// forgot the shared rule would let the method through to the entity, which throws. No database:
/// the validators are pure.
/// </summary>
public sealed class DeskPaymentMethodTests
{
    [Theory]
    [InlineData(PaymentMethod.Card, true)]
    [InlineData(PaymentMethod.BankTransfer, true)]
    [InlineData(PaymentMethod.Cash, true)]
    [InlineData(PaymentMethod.Wallet, false)]
    [InlineData((PaymentMethod)99, false)]
    public void Validate_EveryRequestThatTakesMoney_AcceptsOnlyTheDesksMethods(PaymentMethod method, bool accepted)
    {
        var results = new Dictionary<string, ValidationResult>
        {
            ["a payment on an item"] = new RegisterPaymentValidator().Validate(new RegisterPaymentCommand(100_000m, method, null)),
            ["a member's settlement"] = new SettleMemberDebtValidator().Validate(new SettleMemberDebtCommand(
                100_000m, method, null, [new SettleMemberDebtItem(PaymentTargetKind.Subscription, Guid.CreateVersion7(), 100_000m)])),
            ["a guest's settlement"] = new SettleGuestVisitValidator().Validate(new SettleGuestVisitCommand(100_000m, method, null)),
            ["the cafe's till"] = new CreateCafeOrderValidator().Validate(new CreateCafeOrderCommand(
                null, [new CafeOrderLine(Guid.CreateVersion7(), 1)], new CafeOrderPayment(100_000m, method, null))),
        };

        foreach (var (request, result) in results)
        {
            // Everything but the method is right, so the method is the only thing that can be refused.
            result.Errors.Select(error => error.ErrorCode)
                .ShouldBe(accepted ? [] : [PaymentErrors.MethodInvalid.Code], request);
        }
    }
}
