using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace KHelpDesk.Application.Security;

public class AesEncryptionService
{
    private readonly byte[] _chave;

    public AesEncryptionService(IConfiguration config)
    {
        var segredo = config["Security:ChatEncryptionKey"];
        if (string.IsNullOrWhiteSpace(segredo))
            throw new InvalidOperationException("A chave de criptografia 'Security:ChatEncryptionKey' não está configurada.");

        _chave = SHA256.HashData(Encoding.UTF8.GetBytes(segredo));
    }

    public string Criptografar(string textoPlano)
    {
        if (string.IsNullOrEmpty(textoPlano)) return string.Empty;

        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize); // 12 bytes
        var tag = new byte[AesGcm.TagByteSizes.MaxSize]; // 16 bytes
        var dadosPlano = Encoding.UTF8.GetBytes(textoPlano);
        var dadosCifrados = new byte[dadosPlano.Length];

        using var aes = new AesGcm(_chave, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, dadosPlano, dadosCifrados, tag);

        // Formato: Base64(Nonce + Tag + Ciphertext)
        var pacote = new byte[nonce.Length + tag.Length + dadosCifrados.Length];
        Buffer.BlockCopy(nonce, 0, pacote, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, pacote, nonce.Length, tag.Length);
        Buffer.BlockCopy(dadosCifrados, 0, pacote, nonce.Length + tag.Length, dadosCifrados.Length);

        return $"ENC::{Convert.ToBase64String(pacote)}";
    }

    public string Descriptografar(string textoArmazenado)
    {
        if (string.IsNullOrEmpty(textoArmazenado)) return string.Empty;
        if (!textoArmazenado.StartsWith("ENC::")) return textoArmazenado; // Retrocompatibilidade com dados antigos

        try
        {
            var pacote = Convert.FromBase64String(textoArmazenado[5..]);
            var nonceSize = AesGcm.NonceByteSizes.MaxSize;
            var tagSize = AesGcm.TagByteSizes.MaxSize;

            if (pacote.Length < nonceSize + tagSize)
                return "[Erro de integridade na descriptografia]";

            var nonce = pacote[..nonceSize];
            var tag = pacote[nonceSize..(nonceSize + tagSize)];
            var dadosCifrados = pacote[(nonceSize + tagSize)..];
            var dadosPlano = new byte[dadosCifrados.Length];

            using var aes = new AesGcm(_chave, tagSize);
            aes.Decrypt(nonce, dadosCifrados, tag, dadosPlano);

            return Encoding.UTF8.GetString(dadosPlano);
        }
        catch
        {
            return "[Erro de integridade na descriptografia]";
        }
    }
}