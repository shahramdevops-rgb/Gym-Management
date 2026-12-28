namespace Gym.Application.Payments.UndoPayment;

/// <param name="Reason">
/// Why the Owner says that this money never came. Required: with who wrote it, it is all that is left to read
/// afterwards (BUSINESS_RULES.md §18).
/// </param>
/// <param name="Amount">
/// The whole handover as the Owner read it (<see cref="HandoverResponse.Amount"/>). When a part of it was
/// cancelled or undone since, nothing is undone.
/// </param>
public sealed record UndoPaymentCommand(string Reason, decimal Amount);
