using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Softprime.Framework.Common.Security
{
    /// <summary>
    /// Implementação de <see cref="IPasswordHasher"/> utilizando PBKDF2-HMAC-SHA256 com suporte opcional a verificação em cascata de hashes legados do <see cref="SimpleHash"/>.
    /// </summary>
    public sealed class Pbkdf2PasswordHasher : IPasswordHasher
    {
        /// <summary>
        /// Prefixo versionado do envelope PBKDF2-HMAC-SHA256.
        /// </summary>
        public const string EnvelopePrefix = "$sp$pbkdf2-sha256$v1$";

        /// <summary>
        /// Quantidade padrão mínima recomendada de iterações PBKDF2.
        /// </summary>
        public const int DefaultIterations = 100000;

        /// <summary>
        /// Tamanho padrão do salt aleatório em bytes (128 bits).
        /// </summary>
        public const int SaltSizeBytes = 16;

        /// <summary>
        /// Tamanho padrão da chave derivada em bytes (256 bits).
        /// </summary>
        public const int SubkeySizeBytes = 32;

        private readonly HashAlgorithmType[] _legacyAlgorithms;

        /// <summary>
        /// Inicializa uma instância com <see cref="DefaultIterations"/> iterações e sem fallback legado.
        /// </summary>
        public Pbkdf2PasswordHasher()
            : this(DefaultIterations)
        {
        }

        /// <summary>
        /// Inicializa uma instância com <see cref="DefaultIterations"/> iterações e fallback para algoritmos legados do <see cref="SimpleHash"/>.
        /// </summary>
        /// <param name="legacyAlgorithms">Algoritmos do <see cref="SimpleHash"/> verificados em cascata caso o hash não esteja no formato moderno.</param>
        public Pbkdf2PasswordHasher(params HashAlgorithmType[] legacyAlgorithms)
            : this(DefaultIterations, legacyAlgorithms)
        {
        }

        /// <summary>
        /// Inicializa uma instância configurando iterações e algoritmos legados opcionais para rehash transparente.
        /// </summary>
        /// <param name="iterations">Quantidade de iterações PBKDF2-HMAC-SHA256 (mínimo de 100.000).</param>
        /// <param name="legacyAlgorithms">Algoritmos do <see cref="SimpleHash"/> verificados em cascata caso o hash não esteja no formato moderno.</param>
        public Pbkdf2PasswordHasher(int iterations, params HashAlgorithmType[] legacyAlgorithms)
        {
            if (iterations < DefaultIterations)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(iterations),
                    "A quantidade de iterações deve ser de pelo menos 100.000.");
            }

            Iterations = iterations;
            _legacyAlgorithms = legacyAlgorithms != null
                ? (HashAlgorithmType[])legacyAlgorithms.Clone()
                : new HashAlgorithmType[0];
        }

        /// <summary>
        /// Quantidade de iterações PBKDF2 configurada para novos hashes e validação de atualização.
        /// </summary>
        public int Iterations { get; }

        /// <summary>
        /// Algoritmos legados do <see cref="SimpleHash"/> habilitados para verificação em cascata.
        /// </summary>
        public IReadOnlyList<HashAlgorithmType> LegacyAlgorithms => Array.AsReadOnly(_legacyAlgorithms);

        /// <summary>
        /// Gera um hash PBKDF2-HMAC-SHA256 com salt aleatório de 16 bytes em envelope versionado.
        /// </summary>
        /// <param name="password">Senha em claro a ser protegida.</param>
        /// <returns>Envelope no formato <c>$sp$pbkdf2-sha256$v1$&lt;iterations&gt;$&lt;salt&gt;$&lt;hash&gt;</c>.</returns>
        public string HashPassword(string password)
        {
            if (password == null)
            {
                throw new ArgumentNullException(nameof(password));
            }

            byte[] salt = SecurityInternalHelpers.GenerateRandomBytes(SaltSizeBytes);
            byte[] subkey = DeriveKey(password, salt, Iterations, SubkeySizeBytes);

            try
            {
                return string.Concat(
                    EnvelopePrefix,
                    Iterations.ToString(CultureInfo.InvariantCulture),
                    "$",
                    Convert.ToBase64String(salt),
                    "$",
                    Convert.ToBase64String(subkey));
            }
            finally
            {
                Array.Clear(subkey, 0, subkey.Length);
            }
        }

        /// <summary>
        /// Verifica uma senha em claro contra um hash moderno PBKDF2-HMAC-SHA256 ou, se configurado, contra hashes legados do <see cref="SimpleHash"/>.
        /// </summary>
        /// <param name="hashedPassword">Hash armazenado.</param>
        /// <param name="providedPassword">Senha em claro fornecida pelo usuário.</param>
        /// <returns>
        /// <see cref="PasswordVerificationResult.Success"/> para hash moderno válido,
        /// <see cref="PasswordVerificationResult.SuccessRehashNeeded"/> para hash legado válido ou com iterações abaixo do configurado,
        /// ou <see cref="PasswordVerificationResult.Failed"/> quando inválido.
        /// </returns>
        public PasswordVerificationResult VerifyHashedPassword(string hashedPassword, string providedPassword)
        {
            if (providedPassword == null)
            {
                throw new ArgumentNullException(nameof(providedPassword));
            }

            if (string.IsNullOrEmpty(hashedPassword))
            {
                return PasswordVerificationResult.Failed;
            }

            if (hashedPassword.StartsWith(EnvelopePrefix, StringComparison.Ordinal))
            {
                return VerifyModernHash(hashedPassword, providedPassword);
            }

            if (_legacyAlgorithms.Length > 0)
            {
                try
                {
                    foreach (HashAlgorithmType algorithm in _legacyAlgorithms)
                    {
                        if (SimpleHash.VerifyHash(providedPassword, algorithm, hashedPassword))
                        {
                            return PasswordVerificationResult.SuccessRehashNeeded;
                        }
                    }
                }
                catch (FormatException)
                {
                    return PasswordVerificationResult.Failed;
                }
            }

            return PasswordVerificationResult.Failed;
        }

        private PasswordVerificationResult VerifyModernHash(string hashedPassword, string providedPassword)
        {
            string remainder = hashedPassword.Substring(EnvelopePrefix.Length);
            string[] parts = remainder.Split('$');
            if (parts.Length != 3)
            {
                return PasswordVerificationResult.Failed;
            }

            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int parsedIterations) || parsedIterations <= 0)
            {
                return PasswordVerificationResult.Failed;
            }

            byte[] salt;
            byte[] expectedSubkey;
            try
            {
                salt = Convert.FromBase64String(parts[1]);
                expectedSubkey = Convert.FromBase64String(parts[2]);
            }
            catch (FormatException)
            {
                return PasswordVerificationResult.Failed;
            }

            if (salt.Length == 0 || expectedSubkey.Length == 0)
            {
                return PasswordVerificationResult.Failed;
            }

            byte[] actualSubkey = DeriveKey(providedPassword, salt, parsedIterations, expectedSubkey.Length);
            try
            {
                if (!SecurityInternalHelpers.FixedTimeEquals(actualSubkey, expectedSubkey))
                {
                    return PasswordVerificationResult.Failed;
                }

                return parsedIterations < Iterations || expectedSubkey.Length < SubkeySizeBytes
                    ? PasswordVerificationResult.SuccessRehashNeeded
                    : PasswordVerificationResult.Success;
            }
            finally
            {
                Array.Clear(actualSubkey, 0, actualSubkey.Length);
            }
        }

        private static byte[] DeriveKey(string password, byte[] salt, int iterations, int keyLength)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            try
            {
#if NET10_0_OR_GREATER
                var derived = new byte[keyLength];
                Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, derived, iterations, HashAlgorithmName.SHA256);
                return derived;
#else
                using (var hmac = new HMACSHA256(passwordBytes))
                {
                    const int hashSize = 32;
                    int blockCount = (keyLength + hashSize - 1) / hashSize;
                    var derived = new byte[keyLength];
                    var saltWithIndex = new byte[salt.Length + 4];
                    Buffer.BlockCopy(salt, 0, saltWithIndex, 0, salt.Length);

                    for (int block = 1; block <= blockCount; block++)
                    {
                        saltWithIndex[salt.Length] = (byte)(block >> 24);
                        saltWithIndex[salt.Length + 1] = (byte)(block >> 16);
                        saltWithIndex[salt.Length + 2] = (byte)(block >> 8);
                        saltWithIndex[salt.Length + 3] = (byte)block;

                        byte[] u = hmac.ComputeHash(saltWithIndex);
                        var t = new byte[hashSize];
                        Buffer.BlockCopy(u, 0, t, 0, hashSize);

                        for (int iter = 2; iter <= iterations; iter++)
                        {
                            u = hmac.ComputeHash(u);
                            for (int j = 0; j < hashSize; j++)
                            {
                                t[j] ^= u[j];
                            }
                        }

                        int offset = (block - 1) * hashSize;
                        int bytesToCopy = Math.Min(hashSize, keyLength - offset);
                        Buffer.BlockCopy(t, 0, derived, offset, bytesToCopy);
                    }

                    return derived;
                }
#endif
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
            }
        }
    }
}
