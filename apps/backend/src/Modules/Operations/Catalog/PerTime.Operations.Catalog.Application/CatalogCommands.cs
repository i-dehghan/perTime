namespace PerTime.Operations;

public sealed class CatalogCommands(IAdminCatalog store)
{
    public Task<CatalogResult> SaveCategoryAsync(Guid actor,Guid? id,string? name,CancellationToken ct,Guid? parent,int? defaultInterval,bool updateDetails)=>
        store.SaveCategoryAsync(actor,id,ServiceCategory.ValidName(name)?name!.Trim():name,ct,parent,defaultInterval,updateDetails);
    public Task<CatalogResult> SaveFieldAsync(Guid actor,Guid? id,FieldInput input,CancellationToken ct)
    {
        if(ServiceCategory.ValidName(input.Label))input=input with{Label=input.Label.Trim()};
        return store.SaveFieldAsync(actor,id,input,ct);
    }
    public Task<CatalogResult> UpdateServiceAsync(Guid actor,Guid id,string? name,int count,CancellationToken ct,string? unit)=>
        store.UpdateServiceAsync(actor,id,ServiceCategory.ValidName(name)?name!.Trim():name,count,ct,unit);
}
