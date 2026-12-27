namespace Gym.Application.Payments.UndoPayment;

/// <param name="Reason">
/// Why the Owner says that this money never came. Required: with who wrote it, it is all that is left to read
/// afterwards (BUSINESS_RULES.md §18).
/// </param>
public sealed record UndoPaymentCommand(string Reason);
