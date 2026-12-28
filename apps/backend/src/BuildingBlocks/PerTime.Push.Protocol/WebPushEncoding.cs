using PerTime.Operations;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PerTime.Notifications.Transport;

/// <summary>Single-record Web Push aes128gcm per RFC 8291 / RFC 8188; VAPID RFC 8292.
/// Uses OS-backed P-256, HKDF-SHA256 and AES-GCM; never logs a subscription or secret.</summary>
public static class WebPushEncoding
{
    private static readonly string[] Hosts=["fcm.googleapis.com","updates.push.services.mozilla.com","web.push.apple.com"];
    public static bool ValidEndpoint(string endpoint)=>endpoint is {Length:>0 and <=2048}&&
        Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.IsDefaultPort&&
        uri.UserInfo.Length==0&&uri.Fragment.Length==0&&uri.Query.Length==0&&uri.AbsolutePath.Length>1&&Hosts.Contains(uri.IdnHost,StringComparer.OrdinalIgnoreCase);
    public static string Encode(byte[] bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static byte[] Decode(string value)
    {
        if(string.IsNullOrEmpty(value)||value.Length>1024||value.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not ('-' or '_')))throw new FormatException("Invalid base64url.");
        return Convert.FromBase64String(value.Replace('-','+').Replace('_','/')+new string('=',(4-value.Length%4)%4));
    }
    private static ECPoint Point(byte[] publicKey)
    {
        if(publicKey.Length!=65||publicKey[0]!=4)throw new CryptographicException("Invalid P-256 point.");
        return new ECPoint{X=publicKey[1..33],Y=publicKey[33..65]};
    }
    private static byte[] Public(ECPoint q)=>[4,..q.X!,..q.Y!];
    public static bool ValidDestination(PushDestination destination)
    {
        try
        {
            if(destination is null||!ValidEndpoint(destination.Endpoint)||destination.PublicKey is not {Length:87}||destination.AuthSecret is not {Length:22}||
               Decode(destination.AuthSecret).Length!=16)return false;
            using var key=ECDiffieHellman.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=Point(Decode(destination.PublicKey))});
            using var sender=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            return sender.DeriveRawSecretAgreement(key.PublicKey).Length==32;
        }
        catch(FormatException){return false;}catch(CryptographicException){return false;}catch(ArgumentException){return false;}
    }
    // HKDF SHA-256 with output size < one hash block. The counter is 1.
    private static byte[] Expand(byte[] prk,byte[] info,int size)
    {
        byte[] block=[..info,1];
        return HMACSHA256.HashData(prk,block)[..size];
    }

    public static byte[] Encrypt(PushDestination destination,byte[] payload)
    {
        if(!ValidDestination(destination)||payload.Length>3993)throw new ArgumentException("Invalid web push message.");
        var receiverPublic=Decode(destination.PublicKey);
        using var receiver=ECDiffieHellman.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=Point(receiverPublic)});
        using var sender=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var senderPublic=Public(sender.ExportParameters(false).Q);
        var salt=RandomNumberGenerator.GetBytes(16);
        var shared=sender.DeriveRawSecretAgreement(receiver.PublicKey);
        var auth=Decode(destination.AuthSecret);
        var ikm=Expand(HMACSHA256.HashData(auth,shared),[..Encoding.ASCII.GetBytes("WebPush: info"),0,..receiverPublic,..senderPublic],32);
        var prk=HMACSHA256.HashData(salt,ikm);
        var key=Expand(prk,Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"),16);
        var nonce=Expand(prk,Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"),12);
        byte[] plaintext=[..payload,2];
        var ciphertext=new byte[plaintext.Length];var tag=new byte[16];
        using(var aes=new AesGcm(key,16))aes.Encrypt(nonce,plaintext,ciphertext,tag);
        byte[] header=new byte[86];salt.CopyTo(header,0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16,4),4096);header[20]=65;senderPublic.CopyTo(header,21);
        return [..header,..ciphertext,..tag];
    }
    public static string Vapid(string endpoint,string publicKey,string privateKey,string subject,DateTimeOffset now)
    {
        if(!ValidEndpoint(endpoint)||!ValidSubject(subject))throw new ArgumentException("Invalid web push configuration.");
        var publicBytes=Decode(publicKey);var privateBytes=Decode(privateKey);
        if(privateBytes.Length!=32)throw new ArgumentException("Invalid private key.");
        using var key=ECDsa.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=Point(publicBytes),D=privateBytes});
        var audience=new Uri(endpoint).GetLeftPart(UriPartial.Authority);
        var header=Encode(Encoding.UTF8.GetBytes("""{"typ":"JWT","alg":"ES256"}"""));
        var claims=Encode(JsonSerializer.SerializeToUtf8Bytes(new {aud=audience,exp=now.AddHours(1).ToUnixTimeSeconds(),sub=subject}));
        var body=header+"."+claims;
        var signature=key.SignData(Encoding.ASCII.GetBytes(body),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        using var verifier=ECDsa.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=Point(publicBytes)});
        if(!verifier.VerifyData(Encoding.ASCII.GetBytes(body),signature,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new CryptographicException("VAPID key mismatch.");
        return "vapid t="+body+"."+Encode(signature)+", k="+publicKey;
    }
    public static bool ValidSubject(string subject)=>subject is {Length:>0 and <=512}&&Uri.TryCreate(subject,UriKind.Absolute,out var uri)&&
        (uri.Scheme=="mailto"&&uri.OriginalString.Contains('@')||uri.Scheme=="https"&&uri.UserInfo.Length==0)&&!subject.Any(char.IsControl);
}
