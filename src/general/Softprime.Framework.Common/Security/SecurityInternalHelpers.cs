using System;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace Softprime.Framework.Common.Security
{
    internal static class SecurityInternalHelpers
    {
        internal const string Aes256EnvelopePrefix = "$sp$aes256$v1$";
        internal const int AesKeySizeBytes = 32;
        internal const int AesBlockSizeBytes = 16;
        internal const int HmacSha256SizeBytes = 32;

        internal static readonly byte[] Aes256FileHeaderBytes = Encoding.ASCII.GetBytes(Aes256EnvelopePrefix);
        private static readonly byte[] EncDomainLabel = Encoding.UTF8.GetBytes("softprime-aes256-enc-v1");
        private static readonly byte[] MacDomainLabel = Encoding.UTF8.GetBytes("softprime-aes256-mac-v1");

        internal static byte[] NormalizeKey(byte[] key, string paramName)
        {
            if (key == null)
            {
                throw new ArgumentNullException(paramName);
            }

            if (key.Length == 0)
            {
                throw new ArgumentException("A chave criptográfica não pode ser vazia.", paramName);
            }

            return key;
        }

        internal static byte[] NormalizeKey(string key, string paramName)
        {
            if (key == null)
            {
                throw new ArgumentNullException(paramName);
            }

            if (key.Length == 0)
            {
                throw new ArgumentException("A chave criptográfica não pode ser vazia.", paramName);
            }

            return Encoding.UTF8.GetBytes(key);
        }

        internal static void DeriveAesSubkeys(byte[] masterKey, out byte[] encKey, out byte[] macKey)
        {
            using (var kdf = new HMACSHA256(masterKey))
            {
                encKey = kdf.ComputeHash(EncDomainLabel);
                macKey = kdf.ComputeHash(MacDomainLabel);
            }
        }

        internal static byte[] GenerateRandomBytes(int length)
        {
            var bytes = new byte[length];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            return bytes;
        }

        internal static int GetRandomInt(RandomNumberGenerator rng, int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            }

            long diff = (long)maxExclusive - minInclusive;
            if (diff <= 1)
            {
                return minInclusive;
            }

            return (int)((long)minInclusive + (long)GetRandomUInt64(rng, (ulong)diff));
        }

        internal static int GetRandomInt(RandomNumberGenerator rng, int maxExclusive)
        {
            return GetRandomInt(rng, 0, maxExclusive);
        }

        private static ulong GetRandomUInt64(RandomNumberGenerator rng, ulong range)
        {
            const ulong fullRange = 1UL << 32;
            ulong limit = fullRange - (fullRange % range);
            var buffer = new byte[4];

            while (true)
            {
                rng.GetBytes(buffer);
                uint value = ((uint)buffer[0])
                    | ((uint)buffer[1] << 8)
                    | ((uint)buffer[2] << 16)
                    | ((uint)buffer[3] << 24);

                if ((ulong)value < limit)
                {
                    return (ulong)value % range;
                }
            }
        }

        internal static Aes CreateAes256Cbc(byte[] encKey, byte[] iv)
        {
            var aes = Aes.Create();
            if (aes == null)
            {
                throw new CryptographicException("Não foi possível instanciar o provedor AES.");
            }

            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = encKey;
            aes.IV = iv;
            return aes;
        }

        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        internal static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }

            return diff == 0;
        }
    }
}
