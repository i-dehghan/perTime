using System.Globalization;

namespace PerTime.Operations;

public sealed class WalletUseCases(ISmsWallet wallet,ISmsTariffs tariffs)
{
    public static bool ValidPage(int page,int size)=>page is >=1 and <=10000&&size is >=1 and <=100;
    public static bool TryTariff(string? input,out long amount)=>
        long.TryParse(input,NumberStyles.None,CultureInfo.InvariantCulture,out amount)&&amount>0;

    public Task<WalletView?> ReadAsync(Guid actor,Guid business,bool admin,int page,int size,CancellationToken ct)=>
        ValidPage(page,size)?wallet.ReadAsync(actor,business,admin,page,size,ct):Task.FromResult<WalletView?>(null);
    public Task<SmsTariffView?> CurrentAsync(CancellationToken ct)=>tariffs.CurrentAsync(ct);
    public Task<SmsTariffView?> SaveAsync(Guid actor,string? amount,CancellationToken ct)=>
        TryTariff(amount,out _)?tariffs.SaveAsync(actor,amount,ct):Task.FromResult<SmsTariffView?>(null);
}
