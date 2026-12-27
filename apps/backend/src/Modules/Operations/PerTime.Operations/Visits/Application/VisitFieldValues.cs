using System.Globalization;

namespace PerTime.Operations;

/// <summary>Versioned field snapshots are the authority for validation, including historic visits.
/// The provider adapter preserves those snapshots and transactionally stores normalized values.</summary>
public static class VisitFieldValues
{
    private static string Normalize(string value)=>new(value.Select(c=>c is >= '۰' and <= '۹'?(char)('0'+c-'۰'):c is >= '٠' and <= '٩'?(char)('0'+c-'٠'):c=='٫'?'.':c).ToArray());
    public static bool TryNormalize(VisitSnapshot field,string input,out string value)
    {
        value=input.Trim();if(value.Length==0)return !field.Required;
        if(value.Length>200)return false;
        if(field.Type=="number")
        {
            value=Normalize(value);
            return decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out _);
        }
        return field.Type=="text"||field.Type=="select"&&field.Options.Contains(value,StringComparer.Ordinal);
    }

    public static Dictionary<Guid,string>? NormalizeAll(IReadOnlyCollection<VisitSnapshot> snapshots,IReadOnlyCollection<VisitValue> values)
    {
        if(values.Any(f=>f is null)||values.GroupBy(f=>f.Id).Any(g=>g.Count()!=1)||values.Any(f=>!snapshots.Any(d=>d.Id==f.Id)))return null;
        var normalized=new Dictionary<Guid,string>();
        foreach(var field in snapshots)
            if(!TryNormalize(field,values.SingleOrDefault(x=>x.Id==field.Id)?.Value??"",out var value)||!normalized.TryAdd(field.Id,value))return null;
        return normalized;
    }
}
