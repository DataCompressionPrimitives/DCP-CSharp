using System;
using System.Text;

namespace Dcp.Objects
{
    /// <summary>UTF-8 text encoding helpers shared by symbol and object serializers.</summary>
    public static class TextCodec
    {
        /// <summary>Encodes a string as UTF-8 bytes.</summary>
        public static byte[] EncodeUtf8(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return Encoding.UTF8.GetBytes(text);
        }

        /// <summary>Decodes UTF-8 bytes into a string.</summary>
        public static string DecodeUtf8(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            return Encoding.UTF8.GetString(bytes);
        }
    }
}
