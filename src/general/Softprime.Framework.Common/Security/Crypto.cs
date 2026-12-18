using System.Security.Cryptography;
using System.Text;

namespace Softprime.Framework.Common.Security
{
    public class Crypto
    {
        public static string Md5Encrypt(string phrase)
        {
            var encoder = new UTF8Encoding();
            using (var md5Hasher = MD5.Create())
            {
                byte[] hashedDataBytes = md5Hasher.ComputeHash(encoder.GetBytes(phrase));
                return ByteArrayToString(hashedDataBytes);
            }
        }

        public static string Sha1Encrypt(string phrase)
        {
            var encoder = new UTF8Encoding();
            using (var sha1Hasher = SHA1.Create())
            {
                byte[] hashedDataBytes = sha1Hasher.ComputeHash(encoder.GetBytes(phrase));
                return ByteArrayToString(hashedDataBytes);
            }
        }

        public static string Sha256Encrypt(string phrase)
        {
            var encoder = new UTF8Encoding();
            using (var sha256Hasher = SHA256.Create())
            {
                byte[] hashedDataBytes = sha256Hasher.ComputeHash(encoder.GetBytes(phrase));
                return ByteArrayToString(hashedDataBytes);
            }
        }

        public static string Sha384Encrypt(string phrase)
        {
            var encoder = new UTF8Encoding();
            using (var sha384Hasher = SHA384.Create())
            {
                byte[] hashedDataBytes = sha384Hasher.ComputeHash(encoder.GetBytes(phrase));
                return ByteArrayToString(hashedDataBytes);
            }
        }

        public static string Sha512Encrypt(string phrase)
        {
            var encoder = new UTF8Encoding();
            using (var sha512Hasher = SHA512.Create())
            {
                byte[] hashedDataBytes = sha512Hasher.ComputeHash(encoder.GetBytes(phrase));
                return ByteArrayToString(hashedDataBytes);
            }
        }

        public static string ByteArrayToString(byte[] inputArray)
        {
#if NET10_0_OR_GREATER
            return System.Convert.ToHexString(inputArray);
#else
            var output = new StringBuilder("");
            for (int i = 0; i < inputArray.Length; i++)
            {
                output.Append(inputArray[i].ToString("X2"));
            }
            return output.ToString();
#endif
        }
    }
}
