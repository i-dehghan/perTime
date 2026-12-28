namespace PerTime.Operations;

/// <summary>Domain vocabulary for a committed booking change. Role-specific kinds
/// ensure that one global account with two roles never mixes its notification inboxes.</summary>
public static class BookingNotification
{
    private static readonly string[] Actions = ["created", "rescheduled", "accepted", "rejected", "cancelled"];
    public static string Kind(string role, string action)
    {
        if(role is not ("customer" or "provider") || !Actions.Contains(action))
            throw new ArgumentOutOfRangeException(nameof(action), "Unsupported booking notification.");
        return $"booking_{role}_{action}";
    }
    public static string[] Kinds(string role) => Actions.Select(action => Kind(role, action)).ToArray();
    public static string Message(string business, string action) => action switch
    {
        "created" => $"درخواست نوبت جدید برای {business} ثبت شد.",
        "rescheduled" => $"زمان نوبت {business} تغییر کرد و منتظر تأیید است.",
        "accepted" => $"نوبت {business} تأیید شد.",
        "rejected" => $"درخواست نوبت {business} رد شد.",
        "cancelled" => $"نوبت {business} لغو شد.",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}
