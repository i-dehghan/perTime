using PerTime.Api;
using PerTime.Operations.LocalAcceptance;

internal sealed class WorkspaceBookingChangePublisher(BookingRealtimeBus realtime) : ILocalBookingChangePublisher
{
    public void Publish(LocalBookingCommitted change)=>realtime.Publish(change.Customer,change.Provider);
}
