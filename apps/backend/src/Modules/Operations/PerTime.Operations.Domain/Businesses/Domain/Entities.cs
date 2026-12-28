namespace PerTime.Operations;

public sealed class Business
{
    public Guid Id { get; set; }
    public Guid OwnerAccountId { get; set; }
    public int BookingCapacity { get; set; } = 1;
    public int BookingSlotMinutes { get; set; } = BookingAvailability.DefaultSlotMinutes;
    public Guid? CreationRequestId { get; set; }
    public string ContactFirstName { get; set; } = "";
    public string ContactLastName { get; set; } = "";
    public Guid? CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Province { get; set; } = "";
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

/// <summary>One current, server-normalized raster cover per business.</summary>
public sealed class BusinessPhoto
{
    public Guid BusinessId { get; set; }
    public byte[] Jpeg { get; set; } = [];
    public DateTimeOffset UpdatedUtc { get; set; }
}

/// <summary>Customer-owned bookmark for a connected business. Removing a bookmark
/// changes state without deleting historical preference data.</summary>
public sealed class CustomerSavedBusiness
{
    public Guid AccountId { get; set; }
    public Guid BusinessId { get; set; }
    public bool IsSaved { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}
