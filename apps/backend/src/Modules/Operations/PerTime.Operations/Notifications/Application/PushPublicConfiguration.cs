namespace PerTime.Operations;

/// <summary>Browser-facing capability. Private signing material belongs only to the delivery adapter.</summary>
public sealed record PushPublicConfiguration(string PublicKey);
