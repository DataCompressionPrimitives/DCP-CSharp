using System;
using Dcp.Integrity;

namespace Dcp.Codecs
{
    /// <summary>Immutable hint for RFC 9842 shared-dictionary codecs.</summary>
    public sealed class SharedDictionaryHint
    {
        private readonly byte[] dictionaryBytes;
        private readonly byte[] digestBytes;
        private readonly long contentLengthValue;

        /// <summary>Creates a shared-dictionary hint.</summary>
        public SharedDictionaryHint(byte[] dictionary, long contentLength)
        {
            if (dictionary == null)
            {
                throw new ArgumentNullException(nameof(dictionary));
            }

            if (contentLength < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(contentLength), "Content length must be non-negative: " + contentLength);
            }

            dictionaryBytes = new byte[dictionary.Length];
            Buffer.BlockCopy(dictionary, 0, dictionaryBytes, 0, dictionary.Length);
            digestBytes = Sha256.Digest(dictionaryBytes);
            contentLengthValue = contentLength;
        }

        /// <summary>A defensive copy of the raw dictionary bytes.</summary>
        public byte[] Dictionary
        {
            get
            {
                byte[] copy = new byte[dictionaryBytes.Length];
                Buffer.BlockCopy(dictionaryBytes, 0, copy, 0, dictionaryBytes.Length);
                return copy;
            }
        }

        /// <summary>The logical content length.</summary>
        public long ContentLength
        {
            get { return contentLengthValue; }
        }

        /// <summary>A defensive copy of the dictionary SHA-256 digest.</summary>
        public byte[] Digest
        {
            get
            {
                byte[] copy = new byte[digestBytes.Length];
                Buffer.BlockCopy(digestBytes, 0, copy, 0, digestBytes.Length);
                return copy;
            }
        }

        /// <summary>Dictionary length plus content length.</summary>
        public long TotalLength
        {
            get
            {
                long total = dictionaryBytes.Length + contentLengthValue;
                if (total < 0)
                {
                    throw new InvalidOperationException("Shared-dictionary total length out of range.");
                }

                return total;
            }
        }

        internal byte[] DictionaryInternal
        {
            get { return dictionaryBytes; }
        }

        internal byte[] DigestInternal
        {
            get { return digestBytes; }
        }
    }
}
