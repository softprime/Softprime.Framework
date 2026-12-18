using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
#if NET10_0_OR_GREATER
using System.Buffers;
#endif

namespace Softprime.Framework.Common.Security
{
    /// <summary>
    /// Provedor moderno de criptografia de textos utilizando AES-256-CBC autenticado via HMAC-SHA256 (Encrypt-then-MAC).
    /// </summary>
    public static class AesCryptoString
    {
        /// <summary>
        /// Prefixo versionado do envelope criptográfico moderno.
        /// </summary>
        public const string EnvelopePrefix = SecurityInternalHelpers.Aes256EnvelopePrefix;

        /// <summary>
        /// Gera uma chave aleatória de 256 bits (32 bytes) para uso com <see cref="AesCryptoString"/>.
        /// </summary>
        /// <returns>Vetor de 32 bytes gerados criptograficamente.</returns>
        public static byte[] GenerateKey()
        {
            return SecurityInternalHelpers.GenerateRandomBytes(SecurityInternalHelpers.AesKeySizeBytes);
        }

        /// <summary>
        /// Indica se o payload informado possui o prefixo do envelope criptográfico moderno.
        /// </summary>
        /// <param name="payload">Texto cifrado ou envelope a ser verificado.</param>
        /// <returns><c>true</c> quando o payload inicia com <see cref="EnvelopePrefix"/>; caso contrário, <c>false</c>.</returns>
        public static bool IsModernPayload(string payload)
        {
            return payload != null && payload.StartsWith(EnvelopePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// Criptografa um texto em claro usando AES-256-CBC com autenticação HMAC-SHA256 e IV aleatório.
        /// </summary>
        /// <param name="plainText">Texto em claro a ser criptografado.</param>
        /// <param name="key">Chave externa utilizada para derivar as subchaves de cifragem e autenticação.</param>
        /// <returns>Envelope versionado contendo IV, texto cifrado e tag HMAC em Base64.</returns>
        public static string Encrypt(string plainText, byte[] key)
        {
            if (plainText == null)
            {
                throw new ArgumentNullException(nameof(plainText));
            }

            byte[] masterKey = SecurityInternalHelpers.NormalizeKey(key, nameof(key));
#if NET10_0_OR_GREATER
            Span<byte> encKey = stackalloc byte[SecurityInternalHelpers.AesKeySizeBytes];
            Span<byte> macKey = stackalloc byte[SecurityInternalHelpers.AesKeySizeBytes];
            Span<byte> iv = stackalloc byte[SecurityInternalHelpers.AesBlockSizeBytes];

            int maxPlainBytes = Encoding.UTF8.GetMaxByteCount(plainText.Length);
            byte[] rentedPlain = maxPlainBytes <= 256 ? null : ArrayPool<byte>.Shared.Rent(maxPlainBytes);
            Span<byte> plainBuffer = rentedPlain != null ? rentedPlain.AsSpan(0, maxPlainBytes) : stackalloc byte[maxPlainBytes];
            byte[] rentedEnvelope = null;

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey.AsSpan(), encKey, macKey);
                RandomNumberGenerator.Fill(iv);

                int plainLength = Encoding.UTF8.GetBytes(plainText.AsSpan(), plainBuffer);
                ReadOnlySpan<byte> plainSpan = plainBuffer.Slice(0, plainLength);

                using (var aes = Aes.Create())
                {
                    if (aes == null)
                    {
                        throw new CryptographicException("Não foi possível instanciar o provedor AES.");
                    }

                    aes.Key = encKey.ToArray();
                    int cipherLength = aes.GetCiphertextLengthCbc(plainLength, PaddingMode.PKCS7);
                    int ivAndCipherLength = iv.Length + cipherLength;
                    int totalLength = ivAndCipherLength + SecurityInternalHelpers.HmacSha256SizeBytes;

                    rentedEnvelope = ArrayPool<byte>.Shared.Rent(totalLength);
                    Span<byte> envelopeSpan = rentedEnvelope.AsSpan(0, totalLength);
                    iv.CopyTo(envelopeSpan);

                    aes.EncryptCbc(plainSpan, iv, envelopeSpan.Slice(iv.Length, cipherLength), PaddingMode.PKCS7);
                    HMACSHA256.HashData(macKey, envelopeSpan.Slice(0, ivAndCipherLength), envelopeSpan.Slice(ivAndCipherLength, SecurityInternalHelpers.HmacSha256SizeBytes));

                    return string.Concat(EnvelopePrefix, Convert.ToBase64String(envelopeSpan));
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(encKey);
                CryptographicOperations.ZeroMemory(macKey);
                CryptographicOperations.ZeroMemory(plainBuffer);
                if (rentedPlain != null)
                {
                    ArrayPool<byte>.Shared.Return(rentedPlain);
                }

                if (rentedEnvelope != null)
                {
                    ArrayPool<byte>.Shared.Return(rentedEnvelope, clearArray: true);
                }
            }
#else
            byte[] encKey = null;
            byte[] macKey = null;

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey, out encKey, out macKey);

                byte[] iv = SecurityInternalHelpers.GenerateRandomBytes(SecurityInternalHelpers.AesBlockSizeBytes);
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] cipherBytes;

                using (var aes = SecurityInternalHelpers.CreateAes256Cbc(encKey, iv))
                using (var encryptor = aes.CreateEncryptor())
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                    {
                        cs.Write(plainBytes, 0, plainBytes.Length);
                        cs.FlushFinalBlock();
                    }

                    cipherBytes = ms.ToArray();
                }

                int ivAndCipherLength = iv.Length + cipherBytes.Length;
                var envelopeBytes = new byte[ivAndCipherLength + SecurityInternalHelpers.HmacSha256SizeBytes];
                Buffer.BlockCopy(iv, 0, envelopeBytes, 0, iv.Length);
                Buffer.BlockCopy(cipherBytes, 0, envelopeBytes, iv.Length, cipherBytes.Length);

                using (var hmac = new HMACSHA256(macKey))
                {
                    byte[] tag = hmac.ComputeHash(envelopeBytes, 0, ivAndCipherLength);
                    Buffer.BlockCopy(tag, 0, envelopeBytes, ivAndCipherLength, tag.Length);
                }

                return EnvelopePrefix + Convert.ToBase64String(envelopeBytes);
            }
            finally
            {
                if (encKey != null)
                {
                    Array.Clear(encKey, 0, encKey.Length);
                }

                if (macKey != null)
                {
                    Array.Clear(macKey, 0, macKey.Length);
                }
            }
#endif
        }

        /// <summary>
        /// Criptografa um texto em claro usando AES-256-CBC com autenticação HMAC-SHA256 e chave textual UTF-8.
        /// </summary>
        /// <param name="plainText">Texto em claro a ser criptografado.</param>
        /// <param name="key">Chave externa em texto UTF-8 utilizada para derivar as subchaves.</param>
        /// <returns>Envelope versionado contendo IV, texto cifrado e tag HMAC em Base64.</returns>
        public static string Encrypt(string plainText, string key)
        {
            byte[] keyBytes = SecurityInternalHelpers.NormalizeKey(key, nameof(key));
            try
            {
                return Encrypt(plainText, keyBytes);
            }
            finally
            {
                Array.Clear(keyBytes, 0, keyBytes.Length);
            }
        }

        /// <summary>
        /// Valida a autenticidade via HMAC-SHA256 em tempo constante e decifra um payload moderno AES-256-CBC.
        /// </summary>
        /// <param name="payload">Envelope versionado gerado por <see cref="Encrypt(string, byte[])"/>.</param>
        /// <param name="key">Chave externa utilizada para derivar as subchaves de autenticação e decifragem.</param>
        /// <returns>Texto em claro original.</returns>
        /// <exception cref="CryptographicException">Lançada quando o payload é inválido, está adulterado ou a chave está incorreta.</exception>
        public static string Decrypt(string payload, byte[] key)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            byte[] masterKey = SecurityInternalHelpers.NormalizeKey(key, nameof(key));

            if (!IsModernPayload(payload))
            {
                throw new CryptographicException("O payload informado não possui o prefixo do envelope AES-256 moderno.");
            }

            string base64Part = payload.Substring(EnvelopePrefix.Length);
            byte[] envelopeBytes;
            try
            {
                envelopeBytes = Convert.FromBase64String(base64Part);
            }
            catch (FormatException ex)
            {
                throw new CryptographicException("O payload AES-256 contém Base64 inválido.", ex);
            }

            int minimumLength = SecurityInternalHelpers.AesBlockSizeBytes
                + SecurityInternalHelpers.AesBlockSizeBytes
                + SecurityInternalHelpers.HmacSha256SizeBytes;

            if (envelopeBytes.Length < minimumLength)
            {
                throw new CryptographicException("O payload AES-256 está truncado ou malformado.");
            }

            int ivAndCipherLength = envelopeBytes.Length - SecurityInternalHelpers.HmacSha256SizeBytes;
            int cipherLength = ivAndCipherLength - SecurityInternalHelpers.AesBlockSizeBytes;
            if (cipherLength <= 0 || cipherLength % SecurityInternalHelpers.AesBlockSizeBytes != 0)
            {
                throw new CryptographicException("O tamanho do texto cifrado AES-256 é inválido.");
            }

#if NET10_0_OR_GREATER
            Span<byte> encKey = stackalloc byte[SecurityInternalHelpers.AesKeySizeBytes];
            Span<byte> macKey = stackalloc byte[SecurityInternalHelpers.AesKeySizeBytes];
            Span<byte> actualTag = stackalloc byte[SecurityInternalHelpers.HmacSha256SizeBytes];
            byte[] rentedPlain = ArrayPool<byte>.Shared.Rent(cipherLength);

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey.AsSpan(), encKey, macKey);

                ReadOnlySpan<byte> ivAndCipher = envelopeBytes.AsSpan(0, ivAndCipherLength);
                ReadOnlySpan<byte> expectedTag = envelopeBytes.AsSpan(ivAndCipherLength, SecurityInternalHelpers.HmacSha256SizeBytes);
                HMACSHA256.HashData(macKey, ivAndCipher, actualTag);

                if (!CryptographicOperations.FixedTimeEquals(actualTag, expectedTag))
                {
                    throw new CryptographicException("Falha na verificação de integridade HMAC-SHA256 do payload.");
                }

                ReadOnlySpan<byte> ivSpan = envelopeBytes.AsSpan(0, SecurityInternalHelpers.AesBlockSizeBytes);
                ReadOnlySpan<byte> cipherSpan = envelopeBytes.AsSpan(SecurityInternalHelpers.AesBlockSizeBytes, cipherLength);
                using (var aes = Aes.Create())
                {
                    if (aes == null)
                    {
                        throw new CryptographicException("Não foi possível instanciar o provedor AES.");
                    }

                    aes.Key = encKey.ToArray();
                    if (!aes.TryDecryptCbc(cipherSpan, ivSpan, rentedPlain.AsSpan(0, cipherLength), out int bytesWritten, PaddingMode.PKCS7))
                    {
                        throw new CryptographicException("Falha ao decifrar o payload AES-256.");
                    }

                    return Encoding.UTF8.GetString(rentedPlain.AsSpan(0, bytesWritten));
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(encKey);
                CryptographicOperations.ZeroMemory(macKey);
                CryptographicOperations.ZeroMemory(actualTag);
                ArrayPool<byte>.Shared.Return(rentedPlain, clearArray: true);
            }
#else
            byte[] encKey = null;
            byte[] macKey = null;

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey, out encKey, out macKey);

                var expectedTag = new byte[SecurityInternalHelpers.HmacSha256SizeBytes];
                Buffer.BlockCopy(envelopeBytes, ivAndCipherLength, expectedTag, 0, expectedTag.Length);

                byte[] actualTag;
                using (var hmac = new HMACSHA256(macKey))
                {
                    actualTag = hmac.ComputeHash(envelopeBytes, 0, ivAndCipherLength);
                }

                if (!SecurityInternalHelpers.FixedTimeEquals(actualTag, expectedTag))
                {
                    throw new CryptographicException("Falha na verificação de integridade HMAC-SHA256 do payload.");
                }

                var iv = new byte[SecurityInternalHelpers.AesBlockSizeBytes];
                Buffer.BlockCopy(envelopeBytes, 0, iv, 0, iv.Length);

                using (var aes = SecurityInternalHelpers.CreateAes256Cbc(encKey, iv))
                using (var decryptor = aes.CreateDecryptor())
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Write))
                    {
                        cs.Write(envelopeBytes, iv.Length, cipherLength);
                        cs.FlushFinalBlock();
                    }

                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
            finally
            {
                if (encKey != null)
                {
                    Array.Clear(encKey, 0, encKey.Length);
                }

                if (macKey != null)
                {
                    Array.Clear(macKey, 0, macKey.Length);
                }
            }
#endif
        }

        /// <summary>
        /// Valida a autenticidade via HMAC-SHA256 em tempo constante e decifra um payload moderno AES-256-CBC usando chave textual UTF-8.
        /// </summary>
        /// <param name="payload">Envelope versionado gerado por <see cref="Encrypt(string, string)"/>.</param>
        /// <param name="key">Chave externa em texto UTF-8.</param>
        /// <returns>Texto em claro original.</returns>
        /// <exception cref="CryptographicException">Lançada quando o payload é inválido, está adulterado ou a chave está incorreta.</exception>
        public static string Decrypt(string payload, string key)
        {
            byte[] keyBytes = SecurityInternalHelpers.NormalizeKey(key, nameof(key));
            try
            {
                return Decrypt(payload, keyBytes);
            }
            finally
            {
                Array.Clear(keyBytes, 0, keyBytes.Length);
            }
        }

        /// <summary>
        /// Decifra um payload moderno AES-256 ou, na ausência do prefixo moderno, realiza fallback para <see cref="CryptoString.Decrypt(string)"/>.
        /// </summary>
        /// <param name="payload">Envelope moderno ou texto cifrado legado em DES.</param>
        /// <param name="key">Chave externa utilizada quando o payload possui o envelope moderno.</param>
        /// <returns>Texto em claro decifrado.</returns>
        public static string DecryptOrLegacy(string payload, byte[] key)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (IsModernPayload(payload))
            {
                return Decrypt(payload, key);
            }

            return CryptoString.Decrypt(payload);
        }

        /// <summary>
        /// Decifra um payload moderno AES-256 ou, na ausência do prefixo moderno, realiza fallback para <see cref="CryptoString.Decrypt(string)"/>.
        /// </summary>
        /// <param name="payload">Envelope moderno ou texto cifrado legado em DES.</param>
        /// <param name="key">Chave externa em texto UTF-8 utilizada quando o payload possui o envelope moderno.</param>
        /// <returns>Texto em claro decifrado.</returns>
        public static string DecryptOrLegacy(string payload, string key)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (IsModernPayload(payload))
            {
                return Decrypt(payload, key);
            }

            return CryptoString.Decrypt(payload);
        }
    }
}
