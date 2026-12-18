using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Softprime.Framework.Common.Security;
using Xunit;

namespace Softprime.Framework.Common.Tests
{
    public class ModernSecurityTests
    {
        private const string UnicodeText = "ação – teste";

        [Fact]
        public void AesCryptoString_GoldenVectorAndRoundTrip_ShouldEncryptAndDecrypt()
        {
            var key = Encoding.UTF8.GetBytes("softprime-test-key-32-bytes-long");
            var fixedIv = new byte[]
            {
                0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07,
                0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F
            };

            byte[] encKey;
            byte[] macKey;
            using (var kdf = new HMACSHA256(key))
            {
                encKey = kdf.ComputeHash(Encoding.UTF8.GetBytes("softprime-aes256-enc-v1"));
                macKey = kdf.ComputeHash(Encoding.UTF8.GetBytes("softprime-aes256-mac-v1"));
            }

            byte[] cipherBytes;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = fixedIv;
                using var encryptor = aes.CreateEncryptor();
                byte[] plainBytes = Encoding.UTF8.GetBytes(UnicodeText);
                cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
            }

            var envelope = new byte[fixedIv.Length + cipherBytes.Length + 32];
            Buffer.BlockCopy(fixedIv, 0, envelope, 0, fixedIv.Length);
            Buffer.BlockCopy(cipherBytes, 0, envelope, fixedIv.Length, cipherBytes.Length);
            using (var hmac = new HMACSHA256(macKey))
            {
                byte[] tag = hmac.ComputeHash(envelope, 0, fixedIv.Length + cipherBytes.Length);
                Buffer.BlockCopy(tag, 0, envelope, fixedIv.Length + cipherBytes.Length, tag.Length);
            }

            string goldenVector = AesCryptoString.EnvelopePrefix + Convert.ToBase64String(envelope);
            AesCryptoString.Decrypt(goldenVector, key).Should().Be(UnicodeText);

            // Round-trip com chave byte[] e string e IV único por chamada
            string encrypted1 = AesCryptoString.Encrypt(UnicodeText, key);
            string encrypted2 = AesCryptoString.Encrypt(UnicodeText, key);

            encrypted1.Should().StartWith(AesCryptoString.EnvelopePrefix);
            encrypted2.Should().StartWith(AesCryptoString.EnvelopePrefix);
            encrypted1.Should().NotBe(encrypted2);

            AesCryptoString.IsModernPayload(encrypted1).Should().BeTrue();
            AesCryptoString.Decrypt(encrypted1, key).Should().Be(UnicodeText);
            AesCryptoString.Decrypt(encrypted2, "softprime-test-key-32-bytes-long").Should().Be(UnicodeText);

            string emptyEncrypted = AesCryptoString.Encrypt(string.Empty, key);
            AesCryptoString.Decrypt(emptyEncrypted, key).Should().BeEmpty();
        }

        [Fact]
        public void AesCryptoString_TamperedPayloadOrWrongKey_ShouldThrowCryptographicException()
        {
            byte[] key = AesCryptoString.GenerateKey();
            byte[] wrongKey = AesCryptoString.GenerateKey();
            key.Length.Should().Be(32);

            string payload = AesCryptoString.Encrypt("dados sensíveis", key);
            byte[] raw = Convert.FromBase64String(payload.Substring(AesCryptoString.EnvelopePrefix.Length));

            // Adultera 1o byte (IV), byte do meio (ciphertext) e último byte (HMAC)
            foreach (int index in new[] { 0, 20, raw.Length - 1 })
            {
                var tampered = (byte[])raw.Clone();
                tampered[index] ^= 0xFF;
                string tamperedPayload = AesCryptoString.EnvelopePrefix + Convert.ToBase64String(tampered);

                Action decryptTampered = () => AesCryptoString.Decrypt(tamperedPayload, key);
                decryptTampered.Should().Throw<CryptographicException>();
            }

            Action decryptWrongKey = () => AesCryptoString.Decrypt(payload, wrongKey);
            decryptWrongKey.Should().Throw<CryptographicException>();

            Action decryptWithoutPrefix = () => AesCryptoString.Decrypt("HC1BbXjDQGkZKiSHjD/yLX3p0vWjFMfJ", key);
            decryptWithoutPrefix.Should().Throw<CryptographicException>();
        }

        [Fact]
        public void AesCryptoString_DecryptOrLegacy_ShouldRouteModernAndLegacyPayloads()
        {
            byte[] key = AesCryptoString.GenerateKey();
            string modernPayload = AesCryptoString.Encrypt(UnicodeText, key);
            string legacyPayload = CryptoString.Encrypt(UnicodeText);

            AesCryptoString.IsModernPayload(legacyPayload).Should().BeFalse();
            AesCryptoString.DecryptOrLegacy(modernPayload, key).Should().Be(UnicodeText);
            AesCryptoString.DecryptOrLegacy(legacyPayload, key).Should().Be(UnicodeText);
            AesCryptoString.DecryptOrLegacy(legacyPayload, "qualquer-chave").Should().Be(UnicodeText);
        }

        [Fact]
        public void AesCryptoFile_MultiMegabyteStreaming_ShouldRoundTripExactBytes()
        {
            using var directory = new TemporaryDirectory();
            string inputPath = directory.PathFor("large-input.bin");
            string encryptedPath = directory.PathFor("large-input.enc");
            string decryptedPath = directory.PathFor("large-output.bin");

            // 3,2 MB (> 50 buffers de 64 KB) com conteúdo não alinhado a bloco de 16 bytes
            const int totalBytes = (3 * 1024 * 1024) + 12345;
            var sourceData = new byte[totalBytes];
            for (int i = 0; i < sourceData.Length; i++)
            {
                sourceData[i] = (byte)((i * 31 + 7) & 0xFF);
            }

            File.WriteAllBytes(inputPath, sourceData);
            byte[] key = AesCryptoFile.GenerateKey();

            AesCryptoFile.EncryptFile(inputPath, encryptedPath, key);
            AesCryptoFile.DecryptFile(encryptedPath, decryptedPath, key);

            byte[] roundTripped = File.ReadAllBytes(decryptedPath);
            roundTripped.Should().Equal(sourceData);
        }

        [Fact]
        public void AesCryptoFile_EmptyFileAndStringKey_ShouldRoundTrip()
        {
            using var directory = new TemporaryDirectory();
            string inputPath = directory.PathFor("empty.bin");
            string encryptedPath = directory.PathFor("empty.enc");
            string decryptedPath = directory.PathFor("empty.out");

            File.WriteAllBytes(inputPath, Array.Empty<byte>());

            AesCryptoFile.EncryptFile(inputPath, encryptedPath, "chave-de-arquivo-utf8");
            AesCryptoFile.DecryptFile(encryptedPath, decryptedPath, "chave-de-arquivo-utf8");

            File.ReadAllBytes(decryptedPath).Should().BeEmpty();
        }

        [Fact]
        public void AesCryptoFile_TamperedOrWrongKey_ShouldThrowAndNotLeavePartialOutput()
        {
            using var directory = new TemporaryDirectory();
            string inputPath = directory.PathFor("doc.txt");
            string encryptedPath = directory.PathFor("doc.enc");
            string decryptedPath = directory.PathFor("doc.out");

            File.WriteAllText(inputPath, "Conteúdo confidencial para validação de integridade.", Encoding.UTF8);
            byte[] key = AesCryptoFile.GenerateKey();
            byte[] wrongKey = AesCryptoFile.GenerateKey();

            AesCryptoFile.EncryptFile(inputPath, encryptedPath, key);

            // Chave errada
            Action wrongKeyAction = () => AesCryptoFile.DecryptFile(encryptedPath, decryptedPath, wrongKey);
            wrongKeyAction.Should().Throw<CryptographicException>();
            File.Exists(decryptedPath).Should().BeFalse();

            // Adultera um byte do ciphertext no meio do arquivo
            byte[] fileBytes = File.ReadAllBytes(encryptedPath);
            fileBytes[fileBytes.Length / 2] ^= 0x01;
            string tamperedPath = directory.PathFor("doc-tampered.enc");
            File.WriteAllBytes(tamperedPath, fileBytes);

            Action tamperedAction = () => AesCryptoFile.DecryptFile(tamperedPath, decryptedPath, key);
            tamperedAction.Should().Throw<CryptographicException>();
            File.Exists(decryptedPath).Should().BeFalse();
        }

        [Fact]
        public void CryptoFile_ZeroMemory_ShouldClearUnmanagedBufferWithoutNativePInvoke()
        {
            const int length = 64;
            IntPtr ptr = Marshal.AllocHGlobal(length);
            try
            {
                var nonZero = Enumerable.Repeat((byte)0xAB, length).ToArray();
                Marshal.Copy(nonZero, 0, ptr, length);

#pragma warning disable CS0618
                bool result = CryptoFile.ZeroMemory(ptr, length);
#pragma warning restore CS0618

                result.Should().BeTrue();
                var actual = new byte[length];
                Marshal.Copy(ptr, actual, 0, length);
                actual.Should().OnlyContain(b => b == 0);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        [Fact]
        public void Pbkdf2PasswordHasher_HashAndVerify_ShouldUsePbkdf2Sha256Envelope()
        {
            IPasswordHasher hasher = new Pbkdf2PasswordHasher();
            const string password = "S3nha@Forte!2026";

            string hash1 = hasher.HashPassword(password);
            string hash2 = hasher.HashPassword(password);

            hash1.Should().StartWith(Pbkdf2PasswordHasher.EnvelopePrefix);
            hash1.Should().NotBe(hash2);

            string[] parts = hash1.Substring(Pbkdf2PasswordHasher.EnvelopePrefix.Length).Split('$');
            parts.Should().HaveCount(3);
            parts[0].Should().Be("100000");
            Convert.FromBase64String(parts[1]).Should().HaveCount(16);
            Convert.FromBase64String(parts[2]).Should().HaveCount(32);

#if NET10_0_OR_GREATER
            byte[] expectedSubkey = Rfc2898DeriveBytes.Pbkdf2(
                password,
                Convert.FromBase64String(parts[1]),
                100000,
                HashAlgorithmName.SHA256,
                32);
            Convert.FromBase64String(parts[2]).Should().Equal(expectedSubkey);
#endif

            hasher.VerifyHashedPassword(hash1, password).Should().Be(PasswordVerificationResult.Success);
            hasher.VerifyHashedPassword(hash1, password + "!").Should().Be(PasswordVerificationResult.Failed);
            hasher.VerifyHashedPassword("formato-invalido!", password).Should().Be(PasswordVerificationResult.Failed);
        }

        [Fact]
        public void Pbkdf2PasswordHasher_LegacySimpleHashAndIterationUpgrade_ShouldReturnSuccessRehashNeeded()
        {
            const string password = "SenhaUsuarioLegado!99";
            string legacySha256 = SimpleHash.ComputeHash(password, HashAlgorithmType.Sha256, null);

            // Sem fallback legado configurado, deve falhar
            var strictHasher = new Pbkdf2PasswordHasher();
            strictHasher.VerifyHashedPassword(legacySha256, password).Should().Be(PasswordVerificationResult.Failed);

            // Com fallback legado configurado, deve validar e sinalizar rehash transparente
            var migratingHasher = new Pbkdf2PasswordHasher(HashAlgorithmType.Sha256, HashAlgorithmType.Md5);
            migratingHasher.VerifyHashedPassword(legacySha256, password).Should().Be(PasswordVerificationResult.SuccessRehashNeeded);
            migratingHasher.VerifyHashedPassword(legacySha256, "senha-errada").Should().Be(PasswordVerificationResult.Failed);

            // Após rehash transparente, novo hash retorna Success
            string rehashed = migratingHasher.HashPassword(password);
            migratingHasher.VerifyHashedPassword(rehashed, password).Should().Be(PasswordVerificationResult.Success);

            // Quando política aumenta iterações, hash com 100k também sinaliza SuccessRehashNeeded
            var strongerHasher = new Pbkdf2PasswordHasher(120000);
            strongerHasher.VerifyHashedPassword(rehashed, password).Should().Be(PasswordVerificationResult.SuccessRehashNeeded);
        }

        [Fact]
        public void RandomPassword_ShouldSatisfyCharacterGroupsLengthAndUniqueness()
        {
            const string lower = "abcdefgijkmnopqrstwxyz";
            const string upper = "ABCDEFGHJKLMNPQRSTWXYZ";
            const string numeric = "23456789";
            const string special = "*$-+?_&=!%{}/";
            string allAllowed = lower + upper + numeric + special;

            RandomPassword.Generate(0).Should().BeNull();
            RandomPassword.Generate(10, 8).Should().BeNull();

            var generated = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                string defaultPwd = RandomPassword.Generate();
                defaultPwd.Length.Should().BeInRange(8, 10);

                string exactPwd = RandomPassword.Generate(16);
                exactPwd.Length.Should().Be(16);
                exactPwd.ToCharArray().Should().OnlyContain(c => allAllowed.Contains(c));
                special.IndexOf(exactPwd[0]).Should().Be(-1);
                exactPwd.Any(c => lower.Contains(c)).Should().BeTrue();
                exactPwd.Any(c => upper.Contains(c)).Should().BeTrue();
                exactPwd.Any(c => numeric.Contains(c)).Should().BeTrue();
                exactPwd.Any(c => special.Contains(c)).Should().BeTrue();

                generated.Add(exactPwd);
            }

            generated.Count.Should().Be(100);
        }

        [Fact]
        public void TargetSlice_MatchesExpectedTargetFramework()
        {
            var tfm = typeof(AesCryptoString).Assembly
                .GetCustomAttribute<TargetFrameworkAttribute>()?
                .FrameworkName;

#if NET10_0_OR_GREATER
            tfm.Should().Be(".NETCoreApp,Version=v10.0");
#else
            tfm.Should().Be(".NETStandard,Version=v2.0");
#endif
        }

        private sealed class TemporaryDirectory : IDisposable
        {
            private readonly string _path = Path.Combine(Path.GetTempPath(), "softprime-modern-crypto-" + Guid.NewGuid());

            public TemporaryDirectory() => Directory.CreateDirectory(_path);

            public string PathFor(string name) => Path.Combine(_path, name);

            public void Dispose()
            {
                if (Directory.Exists(_path))
                {
                    Directory.Delete(_path, recursive: true);
                }
            }
        }
    }
}
