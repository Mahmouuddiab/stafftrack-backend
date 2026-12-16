using System.Security.Cryptography;
using System.Text;

namespace AttendanceApi.Services;

public static class Crypto
{
    /// <summary>Returns true if the string is a valid base64 ECDSA P-256 SubjectPublicKeyInfo.</summary>
    public static bool IsValidPublicKey(string publicKeyBase64)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64), out _);
            return ecdsa.KeySize == 256;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Verifies that <paramref name="signatureBase64"/> is an ECDSA/SHA-256 signature of the UTF-8 bytes of
    /// <paramref name="nonce"/> made by the private key that matches <paramref name="publicKeyBase64"/>.
    /// Accepts both DER (Android / iOS default) and raw r||s (P1363) signature encodings.
    /// </summary>
    public static bool VerifySignature(string publicKeyBase64, string nonce, string signatureBase64)
    {
        try
        {
            var publicKey = Convert.FromBase64String(publicKeyBase64);
            var signature = Convert.FromBase64String(signatureBase64);
            var data = Encoding.UTF8.GetBytes(nonce);

            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);

            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)
                || ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string RandomToken(int bytes = 32)
    {
        var b = RandomNumberGenerator.GetBytes(bytes);
        return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Random temporary password that is easy to read out loud (no 0/O/1/l/I).</summary>
    public static string TemporaryPassword(int length = 8)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var sb = new StringBuilder(length);
        for (var i = 0; i < length; i++)
            sb.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);
        return sb.ToString();
    }
}

public static class Geo
{
    /// <summary>Haversine distance in meters.</summary>
    public static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double R = 6371000;
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
