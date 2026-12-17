using System.Security.Cryptography;
using System.Text;

namespace KHelpDesk.Application.Security;

public class TotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GerarChaveSecretaBase32()
    {
        var bytes = RandomNumberGenerator.GetBytes(20); // 160 bits
        return ToBase32(bytes);
    }

    public string GerarOtpAuthUri(string email, string chaveBase32)
    {
        var issuer = Uri.EscapeDataString("KHelpDesk");
        var account = Uri.EscapeDataString(email);
        return $"otpauth://totp/{issuer}:{account}?secret={chaveBase32}&issuer={issuer}&digits=6&period=30";
    }

    public bool ValidarCodigo(string chaveBase32, string codigoInformado)
    {
        if (string.IsNullOrWhiteSpace(chaveBase32) || string.IsNullOrWhiteSpace(codigoInformado))
            return false;

        var codigoLimpo = codigoInformado.Trim().Replace(" ", "");
        if (codigoLimpo.Length != 6 || !codigoLimpo.All(char.IsDigit))
            return false;

        var chaveBytes = FromBase32(chaveBase32);
        var unixTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var timestepAtual = unixTime / 30;

        // Tolera janela de -1, 0 e +1 (30s para relógios levemente dessincronizados)
        for (long offset = -1; offset <= 1; offset++)
        {
            var esperado = GerarCodigoParaStep(chaveBytes, timestepAtual + offset);
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(esperado),
                Encoding.UTF8.GetBytes(codigoLimpo)))
            {
                return true;
            }
        }

        return false;
    }

    private static string GerarCodigoParaStep(byte[] chave, long timestep)
    {
        var stepBytes = BitConverter.GetBytes(timestep);
        if (BitConverter.IsLittleEndian) Array.Reverse(stepBytes);

        using var hmac = new HMACSHA1(chave);
        var hash = hmac.ComputeHash(stepBytes);

        int offset = hash[^1] & 0x0F;
        int binary = ((hash[offset] & 0x7F) << 24)
                   | ((hash[offset + 1] & 0xFF) << 16)
                   | ((hash[offset + 2] & 0xFF) << 8)
                   | (hash[offset + 3] & 0xFF);

        int otp = binary % 1_000_000;
        return otp.ToString("D6");
    }

    private static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = data[0], next = 1, bitsLeft = 8;
        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer <<= 8;
                    buffer |= data[next++] & 0xFF;
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }
            int index = 0x1F & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[index]);
        }
        return sb.ToString();
    }

    private static byte[] FromBase32(string base32)
    {
        base32 = base32.Trim().ToUpperInvariant().Replace("=", "");
        var bytes = new List<byte>();
        int buffer = 0, bitsLeft = 0;

        foreach (char c in base32)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0) continue;
            buffer <<= 5;
            buffer |= val & 0x1F;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bytes.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }
        return [.. bytes];
    }
}