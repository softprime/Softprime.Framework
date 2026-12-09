using System;
using System.IO;
using System.Security.Cryptography;

namespace Softprime.Framework.Common.Security
{
    /// <summary>
    /// Provedor moderno de criptografia de arquivos em streaming (buffers de 64 KB) utilizando AES-256-CBC autenticado via HMAC-SHA256.
    /// </summary>
    public static class AesCryptoFile
    {
        private const int BufferSize = 65536;

        /// <summary>
        /// Gera uma chave aleatória de 256 bits (32 bytes) para uso com <see cref="AesCryptoFile"/>.
        /// </summary>
        /// <returns>Vetor de 32 bytes gerados criptograficamente.</returns>
        public static byte[] GenerateKey()
        {
            return SecurityInternalHelpers.GenerateRandomBytes(SecurityInternalHelpers.AesKeySizeBytes);
        }

        /// <summary>
        /// Criptografa um arquivo em streaming usando AES-256-CBC com autenticação HMAC-SHA256 (Encrypt-then-MAC).
        /// </summary>
        /// <param name="inputFilename">Caminho do arquivo de entrada em claro.</param>
        /// <param name="outputFilename">Caminho do arquivo cifrado de saída.</param>
        /// <param name="key">Chave externa utilizada para derivar as subchaves de cifragem e autenticação.</param>
        public static void EncryptFile(string inputFilename, string outputFilename, byte[] key)
        {
            ValidateFilePaths(inputFilename, outputFilename);
            byte[] masterKey = SecurityInternalHelpers.NormalizeKey(key, nameof(key));

            byte[] encKey = null;
            byte[] macKey = null;
            bool outputCreated = false;

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey, out encKey, out macKey);
                byte[] iv = SecurityInternalHelpers.GenerateRandomBytes(SecurityInternalHelpers.AesBlockSizeBytes);

                using (var inputStream = new FileStream(inputFilename, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
                using (var outputStream = new FileStream(outputFilename, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
                {
                    outputCreated = true;

                    using (var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, macKey))
                    using (var aes = SecurityInternalHelpers.CreateAes256Cbc(encKey, iv))
                    using (var encryptor = aes.CreateEncryptor())
                    {
                        byte[] header = SecurityInternalHelpers.Aes256FileHeaderBytes;
                        outputStream.Write(header, 0, header.Length);
                        mac.AppendData(header);

                        outputStream.Write(iv, 0, iv.Length);
                        mac.AppendData(iv);

                        var macStream = new MacWriteStream(outputStream, mac);
                        using (var cryptoStream = new CryptoStream(macStream, encryptor, CryptoStreamMode.Write))
                        {
                            var buffer = new byte[BufferSize];
                            int bytesRead;
                            while ((bytesRead = inputStream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                cryptoStream.Write(buffer, 0, bytesRead);
                            }

                            cryptoStream.FlushFinalBlock();
                        }

                        byte[] tag = mac.GetHashAndReset();
                        outputStream.Write(tag, 0, tag.Length);
                        outputStream.Flush();
                    }
                }
            }
            catch
            {
                if (outputCreated)
                {
                    TryDeleteFile(outputFilename);
                }

                throw;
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
        }

        /// <summary>
        /// Criptografa um arquivo em streaming usando AES-256-CBC com autenticação HMAC-SHA256 e chave textual UTF-8.
        /// </summary>
        /// <param name="inputFilename">Caminho do arquivo de entrada em claro.</param>
        /// <param name="outputFilename">Caminho do arquivo cifrado de saída.</param>
        /// <param name="key">Chave externa em texto UTF-8.</param>
        public static void EncryptFile(string inputFilename, string outputFilename, string key)
        {
            byte[] keyBytes = SecurityInternalHelpers.NormalizeKey(key, nameof(key));
            try
            {
                EncryptFile(inputFilename, outputFilename, keyBytes);
            }
            finally
            {
                Array.Clear(keyBytes, 0, keyBytes.Length);
            }
        }

        /// <summary>
        /// Autentica via HMAC-SHA256 em tempo constante e decifra em streaming um arquivo gerado por <see cref="EncryptFile(string, string, byte[])"/>.
        /// </summary>
        /// <param name="inputFilename">Caminho do arquivo cifrado de entrada.</param>
        /// <param name="outputFilename">Caminho do arquivo decifrado de saída.</param>
        /// <param name="key">Chave externa utilizada para derivar as subchaves de autenticação e decifragem.</param>
        /// <exception cref="CryptographicException">Lançada quando o arquivo está adulterado, truncado ou a chave é inválida.</exception>
        public static void DecryptFile(string inputFilename, string outputFilename, byte[] key)
        {
            ValidateFilePaths(inputFilename, outputFilename);
            byte[] masterKey = SecurityInternalHelpers.NormalizeKey(key, nameof(key));

            byte[] encKey = null;
            byte[] macKey = null;
            bool outputCreated = false;

            try
            {
                SecurityInternalHelpers.DeriveAesSubkeys(masterKey, out encKey, out macKey);

                using (var inputStream = new FileStream(inputFilename, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
                {
                    byte[] expectedHeader = SecurityInternalHelpers.Aes256FileHeaderBytes;
                    int headerLength = expectedHeader.Length;
                    int ivLength = SecurityInternalHelpers.AesBlockSizeBytes;
                    int tagLength = SecurityInternalHelpers.HmacSha256SizeBytes;
                    long minimumLength = headerLength + ivLength + SecurityInternalHelpers.AesBlockSizeBytes + tagLength;

                    if (inputStream.Length < minimumLength)
                    {
                        throw new CryptographicException("O arquivo cifrado AES-256 está truncado ou malformado.");
                    }

                    var actualHeader = new byte[headerLength];
                    ReadExact(inputStream, actualHeader, 0, headerLength);
                    if (!SecurityInternalHelpers.FixedTimeEquals(actualHeader, expectedHeader))
                    {
                        throw new CryptographicException("O arquivo não possui um cabeçalho AES-256 válido.");
                    }

                    var iv = new byte[ivLength];
                    ReadExact(inputStream, iv, 0, ivLength);

                    long ciphertextLength = inputStream.Length - headerLength - ivLength - tagLength;
                    if (ciphertextLength <= 0 || ciphertextLength % SecurityInternalHelpers.AesBlockSizeBytes != 0)
                    {
                        throw new CryptographicException("O tamanho do conteúdo cifrado AES-256 é inválido.");
                    }

                    var buffer = new byte[BufferSize];
                    using (var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, macKey))
                    {
                        mac.AppendData(actualHeader);
                        mac.AppendData(iv);

                        long remaining = ciphertextLength;
                        while (remaining > 0)
                        {
                            int toRead = (int)Math.Min(buffer.Length, remaining);
                            int read = inputStream.Read(buffer, 0, toRead);
                            if (read <= 0)
                            {
                                throw new CryptographicException("Fim inesperado ao ler o arquivo cifrado AES-256.");
                            }

                            mac.AppendData(buffer, 0, read);
                            remaining -= read;
                        }

                        var expectedTag = new byte[tagLength];
                        ReadExact(inputStream, expectedTag, 0, tagLength);

                        byte[] actualTag = mac.GetHashAndReset();
                        if (!SecurityInternalHelpers.FixedTimeEquals(actualTag, expectedTag))
                        {
                            throw new CryptographicException("Falha na verificação de integridade HMAC-SHA256 do arquivo.");
                        }
                    }

                    inputStream.Position = headerLength + ivLength;

                    using (var outputStream = new FileStream(outputFilename, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
                    {
                        outputCreated = true;

                        using (var aes = SecurityInternalHelpers.CreateAes256Cbc(encKey, iv))
                        using (var decryptor = aes.CreateDecryptor())
                        using (var limitedInput = new LimitedReadStream(inputStream, ciphertextLength))
                        using (var cryptoStream = new CryptoStream(limitedInput, decryptor, CryptoStreamMode.Read))
                        {
                            int bytesRead;
                            while ((bytesRead = cryptoStream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                outputStream.Write(buffer, 0, bytesRead);
                            }

                            outputStream.Flush();
                        }
                    }
                }
            }
            catch
            {
                if (outputCreated)
                {
                    TryDeleteFile(outputFilename);
                }

                throw;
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
        }

        /// <summary>
        /// Autentica via HMAC-SHA256 em tempo constante e decifra em streaming um arquivo usando chave textual UTF-8.
        /// </summary>
        /// <param name="inputFilename">Caminho do arquivo cifrado de entrada.</param>
        /// <param name="outputFilename">Caminho do arquivo decifrado de saída.</param>
        /// <param name="key">Chave externa em texto UTF-8.</param>
        /// <exception cref="CryptographicException">Lançada quando o arquivo está adulterado, truncado ou a chave é inválida.</exception>
        public static void DecryptFile(string inputFilename, string outputFilename, string key)
        {
            byte[] keyBytes = SecurityInternalHelpers.NormalizeKey(key, nameof(key));
            try
            {
                DecryptFile(inputFilename, outputFilename, keyBytes);
            }
            finally
            {
                Array.Clear(keyBytes, 0, keyBytes.Length);
            }
        }

        private static void ValidateFilePaths(string inputFilename, string outputFilename)
        {
            if (string.IsNullOrWhiteSpace(inputFilename))
            {
                throw new ArgumentException("O caminho do arquivo de entrada é obrigatório.", nameof(inputFilename));
            }

            if (string.IsNullOrWhiteSpace(outputFilename))
            {
                throw new ArgumentException("O caminho do arquivo de saída é obrigatório.", nameof(outputFilename));
            }

            if (string.Equals(Path.GetFullPath(inputFilename), Path.GetFullPath(outputFilename), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Os caminhos de entrada e saída devem ser distintos.", nameof(outputFilename));
            }
        }

        private static void ReadExact(Stream stream, byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = stream.Read(buffer, offset + totalRead, count - totalRead);
                if (read <= 0)
                {
                    throw new CryptographicException("Fim inesperado durante a leitura do arquivo cifrado AES-256.");
                }

                totalRead += read;
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignora falhas secundárias ao remover arquivo parcial durante tratamento de erro.
            }
        }

        private sealed class MacWriteStream : Stream
        {
            private readonly Stream _inner;
            private readonly IncrementalHash _mac;

            public MacWriteStream(Stream inner, IncrementalHash mac)
            {
                _inner = inner;
                _mac = mac;
            }

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => _inner.Length;
            public override long Position
            {
                get => _inner.Position;
                set => throw new NotSupportedException();
            }

            public override void Flush() => _inner.Flush();
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (count > 0)
                {
                    _mac.AppendData(buffer, offset, count);
                    _inner.Write(buffer, offset, count);
                }
            }

            protected override void Dispose(bool disposing)
            {
                // Não fecha o Stream subjacente para permitir a gravação da tag HMAC após FlushFinalBlock.
                base.Dispose(disposing);
            }
        }

        private sealed class LimitedReadStream : Stream
        {
            private readonly Stream _inner;
            private long _remaining;

            public LimitedReadStream(Stream inner, long maxBytes)
            {
                _inner = inner;
                _remaining = maxBytes;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => _remaining;
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush() => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_remaining <= 0 || count <= 0)
                {
                    return 0;
                }

                int toRead = (int)Math.Min(count, _remaining);
                int read = _inner.Read(buffer, offset, toRead);
                _remaining -= read;
                return read;
            }

            protected override void Dispose(bool disposing)
            {
                // Mantém o FileStream subjacente sob responsabilidade do bloco externo.
                base.Dispose(disposing);
            }
        }
    }
}
