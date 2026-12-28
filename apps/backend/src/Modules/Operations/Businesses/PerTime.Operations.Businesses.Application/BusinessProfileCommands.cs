namespace PerTime.Operations;

public sealed class BusinessProfileCommands(IProviderBusinesses store)
{
    public Task<BusinessResult> SaveAsync(Guid owner,ProfileInput input,CancellationToken ct)
    {
        // Defensive adapter validates the same policy after checking the role. Do not normalize
        // an invalid draft into a valid one; preserve exact validation and replay behavior.
        if(Business.ValidProfile(input.FirstName,input.LastName,input.Name,input.Province,input.City,input.Address,input.Latitude,input.Longitude))
            input=input with{FirstName=input.FirstName.Trim(),LastName=input.LastName.Trim(),Name=input.Name.Trim(),Province=input.Province.Trim(),City=input.City.Trim(),Address=input.Address.Trim()};
        return store.SaveProfileAsync(owner,input,ct);
    }
}
