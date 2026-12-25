using Gym.Domain.Common;

namespace Gym.Domain.Cafe;

public static class CafeOrderErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "CafeOrders.NotFound",
        "No cafe order has that id.");

    public static readonly Error NoItems = Error.Validation(
        "CafeOrders.NoItems",
        "An order must have at least one item.");

    public static readonly Error TooManyItems = Error.Validation(
        "CafeOrders.TooManyItems",
        $"An order can have at most {CafeOrder.MaxItems} lines.");

    public static readonly Error QuantityInvalid = Error.Validation(
        "CafeOrders.QuantityInvalid",
        $"Quantity must be between 1 and {CafeOrderItem.MaxQuantity}.");

    public static readonly Error DuplicateProduct = Error.Validation(
        "CafeOrders.DuplicateProduct",
        "The same product appears on the order twice; combine it into one line.");

    public static readonly Error ProductNotFound = Error.NotFound(
        "CafeOrders.ProductNotFound",
        "One of the products on the order no longer exists.");

    /// <summary>
    /// BUSINESS_RULES.md §8: a walk-in order names no member, so there is no account to leave a
    /// balance on and it is paid in full at creation.
    /// </summary>
    public static readonly Error WalkInMustBePaidInFull = Error.BusinessRule(
        "CafeOrders.WalkInMustBePaidInFull",
        "An order with no member must be paid in full when it is created.");

    /// <summary>The payment taken at creation is more than the order is worth.</summary>
    public static readonly Error PaidMoreThanTheOrder = Error.BusinessRule(
        "CafeOrders.PaidMoreThanTheOrder",
        "The amount paid is more than the order total.");

    /// <summary>
    /// The same order sent twice, because the answer to the first was lost: it is written already, and
    /// only once (BUSINESS_RULES.md §8).
    /// </summary>
    public static readonly Error AlreadyEntered = Error.Conflict(
        "CafeOrders.AlreadyEntered",
        "This order was already entered; it was not written again.");

    /// <summary>
    /// The same request sent again after its cart, buyer or payment was changed: what is written is the
    /// first one, and the desk must not take it for this one.
    /// </summary>
    public static readonly Error AlreadyEnteredDifferently = Error.Conflict(
        "CafeOrders.AlreadyEnteredDifferently",
        "This request was already entered as another order; nothing was written now.");

    /// <summary>An empty key is nobody's: every order that carried it would be taken for the first one.</summary>
    public static readonly Error RequestIdInvalid = Error.Validation(
        "CafeOrders.RequestIdInvalid",
        "The request id must not be empty.");

    public static readonly Error AlreadyCancelled = Error.BusinessRule(
        "CafeOrders.AlreadyCancelled",
        "The order is already cancelled.");

    public static readonly Error CancelReasonRequired = Error.Validation(
        "CafeOrders.CancelReasonRequired",
        "A reason is required to cancel an order.");

    public static readonly Error CancelReasonTooLong = Error.Validation(
        "CafeOrders.CancelReasonTooLong",
        $"The cancellation reason can be at most {CafeOrder.CancelReasonMaxLength} characters.");

    /// <summary>
    /// A purchase can be added to a visit only while the member is inside, the same rule as a
    /// هوازی charge (BUSINESS_RULES.md §7, §8).
    /// </summary>
    public static readonly Error VisitNotOpen = Error.BusinessRule(
        "CafeOrders.VisitNotOpen",
        "Purchases can only be added to a visit while the member is inside.");

    /// <summary>The visit named on the order is not the member's the order is for.</summary>
    public static readonly Error VisitOfAnotherMember = Error.BusinessRule(
        "CafeOrders.VisitOfAnotherMember",
        "The visit belongs to a different member than the order.");

    /// <summary>The order history was asked for a range that ends before it starts.</summary>
    public static readonly Error InvalidDateRange = Error.Validation(
        "CafeOrders.InvalidDateRange",
        "The start date must be on or before the end date.");

    /// <summary>Two people changed the same order at the same moment; the second save is refused.</summary>
    public static readonly Error ChangedConcurrently = Error.Conflict(
        "CafeOrders.ChangedConcurrently",
        "The order was changed by someone else at the same moment. Reload and try again.");
}
