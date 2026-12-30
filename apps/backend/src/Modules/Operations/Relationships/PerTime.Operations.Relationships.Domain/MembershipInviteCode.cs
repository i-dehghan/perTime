using System.Security.Cryptography;
using System.Text;

namespace PerTime.Operations;

/// <summary>One-time QR purpose and wire shape. Authorization and atomic redemption remain in the adapter.</summary>
public static class RelationshipQrCode
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(2);
    internal const string CheckInPrefix="pertime:v1:";
    internal const string InvitePrefix="pertime:invite:v1:";
    internal static string Create(string prefix)=>prefix+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
    internal static bool Valid(string? code,string prefix)=>code is not null&&code.Length==prefix.Length+43&&
        code.StartsWith(prefix,StringComparison.Ordinal)&&code[prefix.Length..].All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    public static string Digest(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
    internal static bool ValidDigest(string digest)=>digest is {Length:64}&&digest.All(c=>c is >= '0' and <= '9' or >= 'A' and <= 'F');
}
public static class MembershipInviteCode
{
    public static string Create()=>RelationshipQrCode.Create(RelationshipQrCode.InvitePrefix);
    public static bool Valid(string? code)=>RelationshipQrCode.Valid(code,RelationshipQrCode.InvitePrefix);
    public static string Digest(string code)=>RelationshipQrCode.Digest(code);
}
public static class CheckInCode
{
    public static string Create()=>RelationshipQrCode.Create(RelationshipQrCode.CheckInPrefix);
    public static bool Valid(string? code)=>RelationshipQrCode.Valid(code,RelationshipQrCode.CheckInPrefix);
    public static string Digest(string code)=>RelationshipQrCode.Digest(code);
}
