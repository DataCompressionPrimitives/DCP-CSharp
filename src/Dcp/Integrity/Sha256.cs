using System;
using System.Security.Cryptography;

namespace Dcp.Integrity
{
    /// <summary>SHA-256 digest and comparison helpers.</summary>
    public static class Sha256
    {
        /// <summary>The SHA-256 digest length in bytes.</summary>
        public const int DigestBytes = 32;

        /// <summary>Computes the SHA-256 digest of the supplied bytes.</summary>
        public static byte[] Digest(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            using (SHA256 algorithm = SHA256.Create())
            {
                return algorithm.ComputeHash(data);
            }
        }

        /// <summary>Computes a lowercase hexadecimal SHA-256 digest.</summary>
        public static string Hex(byte[] data)
        {
            byte[] digest = Digest(data);
            char[] chars = new char[digest.Length * 2];
            for (int index = 0; index < digest.Length; index++)
            {
                string hex = digest[index].ToString("x2", System.Globalization.CultureInfo.InvariantCulture);
                chars[index * 2] = hex[0];
                chars[(index * 2) + 1] = hex[1];
            }

            return new string(chars);
        }

        /// <summary>Compares two digests in constant time.</summary>
        public static bool Matches(byte[] first, byte[] second)
        {
            if (first == null)
            {
                throw new ArgumentNullException(nameof(first));
            }

            if (second == null)
            {
                throw new ArgumentNullException(nameof(second));
            }

            if (first.Length != second.Length)
            {
                return false;
            }

            int difference = 0;
            for (int index = 0; index < first.Length; index++)
            {
                difference |= first[index] ^ second[index];
            }

            return difference == 0;
        }
    }
}
