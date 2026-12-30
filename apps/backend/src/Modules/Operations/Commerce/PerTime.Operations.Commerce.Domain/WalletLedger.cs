namespace PerTime.Operations;

public enum LedgerAppendOutcome { Appended, Insufficient, Invalid }
public sealed record LedgerAppend(LedgerAppendOutcome Outcome, SmsWalletEntry? Entry = null);

/// <summary>Append policy over a transaction-consistent stream head and durable holds.
/// Infrastructure owns acquiring the business lock and persisting the returned entry.
/// </summary>
public static class WalletLedger
{
    public static bool ValidMovement(Guid source, string kind, long amount, Guid? receipt) =>
        source != Guid.Empty && amount > 0 &&
        (kind == "credit" && receipt == source || kind == "debit" && receipt is null);

    public static LedgerAppend Append(Guid business, Guid source, string kind, long amount,
        Guid? receipt, SmsWalletEntry? head, long reserved, DateTimeOffset now)
    {
        if (!ValidMovement(source, kind, amount, receipt) || reserved < 0 ||
            head is not null && (head.BusinessId != business || head.Sequence <= 0 || head.BalanceAfterRial < 0))
            return new(LedgerAppendOutcome.Invalid);
        var previous = head?.BalanceAfterRial ?? 0;
        if (kind == "debit" && (reserved > previous || amount > previous - reserved))
            return new(LedgerAppendOutcome.Insufficient);
        try
        {
            var sequence = checked((head?.Sequence ?? 0) + 1);
            var balance = checked(kind == "credit" ? previous + amount : previous - amount);
            return new(LedgerAppendOutcome.Appended, new SmsWalletEntry
            {
                Id = Guid.NewGuid(), BusinessId = business, SourceId = source, Kind = kind,
                AmountRial = amount, VerifiedPaymentId = receipt, Sequence = sequence,
                BalanceAfterRial = balance, CreatedUtc = now
            });
        }
        catch (OverflowException) { return new(LedgerAppendOutcome.Invalid); }
    }
}
