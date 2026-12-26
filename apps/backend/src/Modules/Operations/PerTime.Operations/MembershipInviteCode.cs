using System.Security.Cryptography;
using System.Text;

namespace PerTime.Operations;

/// <summary>Invite codes cannot be confused with the separate check-in QR format.</summary>
public static class MembershipInviteCode
{
    private const string Prefix="pertime:invite:v1:";
    public static string Create()=>Prefix+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static bool Valid(string? code)=>code is not null&&code.Length==Prefix.Length+43&&
        code.StartsWith(Prefix,StringComparison.Ordinal)&&code[Prefix.Length..].All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    public static string Digest(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
}
