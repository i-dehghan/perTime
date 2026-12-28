namespace PerTime.Operations;

public sealed class Business
{
    public static bool ValidText(string? value,int max)=>value?.Trim() is {Length:>0} text&&text.Length<=max&&!text.Any(char.IsControl);
    public static bool ValidProfile(string? first,string? last,string? name,string? province,string? city,string? address,double? latitude,double? longitude)=>
        ValidText(first,120)&&ValidText(last,120)&&ValidText(name,120)&&ValidText(province,120)&&ValidText(city,120)&&ValidText(address,500)&&
        latitude.HasValue==longitude.HasValue&&(!latitude.HasValue||double.IsFinite(latitude.Value)&&latitude.Value is >=-90 and <=90)&&
        (!longitude.HasValue||double.IsFinite(longitude.Value)&&longitude.Value is >=-180 and <=180);
    public bool UpdateProfile(string first,string last,string name,string province,string city,string address,double? latitude,double? longitude)
    {
        if(!ValidProfile(first,last,name,province,city,address,latitude,longitude))return false;
        ContactFirstName=first.Trim();ContactLastName=last.Trim();Name=name.Trim();Province=province.Trim();City=city.Trim();Address=address.Trim();
        Latitude=latitude;Longitude=longitude;return true;
    }


    public Guid Id { get; internal set; }
    public Guid OwnerAccountId { get; internal set; }
    public int BookingCapacity { get; internal set; } = 1;
    public int BookingSlotMinutes { get; internal set; } = BookingDuration.DefaultMinutes;
    public Guid? CreationRequestId { get; internal set; }
    public string ContactFirstName { get; internal set; } = "";
    public string ContactLastName { get; internal set; } = "";
    public Guid? CategoryId { get; internal set; }
    public string Name { get; internal set; } = "";
    public string Province { get; internal set; } = "";
    public string City { get; internal set; } = "";
    public string Address { get; internal set; } = "";
    public double? Latitude { get; internal set; }
    public double? Longitude { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

/// <summary>One current, server-normalized raster cover per business.</summary>
public sealed class BusinessPhoto
{
    public Guid BusinessId { get; internal set; }
    public byte[] Jpeg { get; internal set; } = [];
    public DateTimeOffset UpdatedUtc { get; internal set; }
}

/// <summary>Customer-owned bookmark for a connected business. Removing a bookmark
/// changes state without deleting historical preference data.</summary>
public sealed class CustomerSavedBusiness
{
    public Guid AccountId { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public bool IsSaved { get; internal set; }
    public DateTimeOffset UpdatedUtc { get; internal set; }
}
