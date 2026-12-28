using System.Diagnostics.Metrics;

namespace PerTime.Api;

/// <summary>Operational measurements only: counts, duration and timestamp; no user or
/// business identifiers, payloads, destination, credentials or message contents.</summary>
public sealed class ReminderWorkerMetrics : IDisposable
{
    private readonly Meter meter=new("PerTime.Operations","1.0");
    private readonly Counter<long> generated;
    private readonly Counter<long> completed;
    private readonly Counter<long> failed;
    private readonly Histogram<double> duration;
    private long lastSuccess;
    public ReminderWorkerMetrics()
    {
        generated=meter.CreateCounter<long>("pertime.reminders.generated","{notification}");
        completed=meter.CreateCounter<long>("pertime.reminders.passes.completed","{pass}");
        failed=meter.CreateCounter<long>("pertime.reminders.passes.failed","{pass}");
        duration=meter.CreateHistogram<double>("pertime.reminders.pass.duration","ms");
        meter.CreateObservableGauge<long>("pertime.reminders.last_success.unix_seconds",()=>Interlocked.Read(ref lastSuccess),"s");
    }
    public void RecordSuccess(int count,double elapsedMs)
    {
        generated.Add(count);completed.Add(1);duration.Record(elapsedMs);
        Interlocked.Exchange(ref lastSuccess,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }
    public void RecordFailure(double elapsedMs){failed.Add(1);duration.Record(elapsedMs);}
    public void Dispose()=>meter.Dispose();
}
