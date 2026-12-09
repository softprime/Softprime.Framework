using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Softprime.Framework.Common.Security
{
    public class CryptoFile
    {
        /// <summary>
        /// Preenche uma região de memória não gerenciada com zeros.
        /// </summary>
        /// <param name="destination">Ponteiro para o início da região de memória.</param>
        /// <param name="length">Quantidade de bytes a zerar.</param>
        /// <returns><c>true</c> quando a operação é concluída com sucesso; caso contrário, <c>false</c>.</returns>
        [Obsolete("Este método é mantido apenas para compatibilidade de API na linha 2.x; utilize buffers gerenciados e Array.Clear em código novo.")]
        public static bool ZeroMemory(IntPtr destination, int length)
        {
            if (destination == IntPtr.Zero || length < 0)
            {
                return false;
            }

            if (length == 0)
            {
                return true;
            }

            const int chunkSize = 4096;
            var zeros = new byte[Math.Min(length, chunkSize)];
            int offset = 0;

            while (offset < length)
            {
                int count = Math.Min(chunkSize, length - offset);
                Marshal.Copy(zeros, 0, IntPtr.Add(destination, offset), count);
                offset += count;
            }

            return true;
        }

        // Function to Generate a 64 bits Key.
        public static string GenerateKey()
        {
            using (var des = DES.Create())
            {
                return Encoding.ASCII.GetString(des.Key);
            }
        }

        public static void EncryptFile(string sInputFilename,
            string sOutputFilename,
            string sKey)
        {
            using (var des = DES.Create())
            {
                byte[] keyBytes = Encoding.ASCII.GetBytes(sKey);
                des.Key = keyBytes;
                des.IV = keyBytes;

                using (var fsInput = new FileStream(sInputFilename, FileMode.Open, FileAccess.Read))
                using (var fsEncrypted = new FileStream(sOutputFilename, FileMode.Create, FileAccess.Write))
                using (var desencrypt = des.CreateEncryptor())
                using (var cryptostream = new CryptoStream(fsEncrypted, desencrypt, CryptoStreamMode.Write))
                {
                    fsInput.CopyTo(cryptostream);
                    cryptostream.FlushFinalBlock();
                }
            }
        }

        public static void DecryptFile(string sInputFilename,
            string sOutputFilename,
            string sKey)
        {
            using (var des = DES.Create())
            {
                byte[] keyBytes = Encoding.ASCII.GetBytes(sKey);
                des.Key = keyBytes;
                des.IV = keyBytes;

                using (var fsread = new FileStream(sInputFilename, FileMode.Open, FileAccess.Read))
                using (var desdecrypt = des.CreateDecryptor())
                using (var cryptostreamDecr = new CryptoStream(fsread, desdecrypt, CryptoStreamMode.Read))
                using (var fsDecrypted = new FileStream(sOutputFilename, FileMode.Create, FileAccess.Write))
                {
                    cryptostreamDecr.CopyTo(fsDecrypted);
                    fsDecrypted.Flush();
                }
            }
        }
    }
}
