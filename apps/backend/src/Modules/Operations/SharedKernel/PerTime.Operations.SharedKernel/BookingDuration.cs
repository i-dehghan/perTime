namespace PerTime.Operations;

/// <summary>Shared, pure appointment-duration value constraints; both business setup and booking use these bounds.</summary>
public static class BookingDuration
{
    public const int DefaultMinutes = 60;
    public static bool IsValid(int minutes) => minutes is >= 5 and <= 240;
}
