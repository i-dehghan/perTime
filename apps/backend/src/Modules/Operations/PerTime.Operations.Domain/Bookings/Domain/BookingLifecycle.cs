namespace PerTime.Operations;

public enum BookingTransitionOutcome { Invalid, Conflict, Unchanged, Change }
public readonly record struct BookingTransition(BookingTransitionOutcome Outcome,string? NextStatus = null,bool RequiresAvailability = false);

/// <summary>One authoritative state-transition policy for both booking stores.
/// Tenant ownership and capacity are still enforced by the application and its transaction.</summary>
public static class BookingLifecycle
{
    public static bool IsActive(string status) => status is "pending" or "accepted";
    public static bool ValidAction(bool provider,string? action,bool hasRescheduleSlot) =>
        provider ? action is "accepted" or "rejected" or "cancelled" :
        action=="cancelled" || action=="rescheduled" && hasRescheduleSlot;

    public static BookingTransition Evaluate(string current,bool provider,string? action,bool hasRescheduleSlot=false)
    {
        if(!ValidAction(provider,action,hasRescheduleSlot))return new(BookingTransitionOutcome.Invalid);
        if(current==action)return new(BookingTransitionOutcome.Unchanged,current);
        if(!IsActive(current)||provider&&action!="cancelled"&&current!="pending")return new(BookingTransitionOutcome.Conflict);
        return new(BookingTransitionOutcome.Change,action=="rescheduled"?"pending":action,action is "rescheduled" or "accepted");
    }
}
