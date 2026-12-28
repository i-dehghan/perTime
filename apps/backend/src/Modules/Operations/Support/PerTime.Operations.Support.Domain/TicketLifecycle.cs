namespace PerTime.Operations;

/// <summary>Central support ticket lifecycle, independent of account/tenant lookup.
/// The adapter must first authorize the actor and lock the current ticket.</summary>
public static class TicketLifecycle
{
    public static bool ValidText(string? input,int max)=>input?.Trim() is {Length:>0} text&&text.Length<=max;
    public static bool CanOpen(string role)=>role is "customer" or "provider";
    public static bool CanReply(string status)=>status is not ("closed" or "resolved");
    public static string ReplyStatus(string role,string current)=>role=="admin"&&current=="open"?"in_progress":current;
    public static bool CanRequestStatus(string role,string target)=>role=="admin"?target is "in_progress" or "resolved" or "closed":target=="closed";
    public static bool CanTransition(string current,string target)=>current==target||current!="closed"&&(current!="resolved"||target=="closed");
}
