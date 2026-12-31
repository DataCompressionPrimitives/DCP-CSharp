using System;
using System.IO;
using Dcp.Bits;
using Dcp.Integrity;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Shared header, dictionary-prefix and verification logic for RFC 9842 codecs.</summary>
    public static class DictionaryCodecSupport
    {
        private sealed class PrefixedBitInputStream : BitInputStream
        {
            private readonly byte[] prefix;
            private readonly IBitInputStream remainder;
            private int prefixByte;
            private int prefixBit;

            public PrefixedBitInputStream(byte[] prefix, IBitInputStream remainder)
            {
                this.prefix = prefix;
                this.remainder = remainder;
            }

            public override Bit ReadBit()
            {
                if (prefixByte < prefix.Length)
                {
                    Bit bit = ((prefix[prefixByte] >> (7 - prefixBit)) & 1) != 0 ? Bit.True : Bit.False;
                    prefixBit++;
                    if (prefixBit == 8)
                    {
                        prefixBit = 0;
                        prefixByte++;
                    }

                    return bit;
                }

                return remainder.ReadBit();
            }

            public override byte ReadByte()
            {
                if (prefixBit == 0 && prefixByte < prefix.Length)
                {
                    return prefix[prefixByte++];
                }

                if (prefixByte < prefix.Length)
                {
                    int value = 0;
                    for (int index = 0; index < 8; index++)
                    {
                        value = (value << 1) | ReadBit().IntValue;
                    }

                    return (byte)value;
                }

                return remainder.ReadByte();
            }

            public override void ReadBytes(byte[] destination, int offset, int length)
            {
                if (destination == null)
                {
                    throw new ArgumentNullException(nameof(destination));
                }

                if (offset < 0 || length < 0 || offset > destination.Length - length)
                {
                    throw new ArgumentOutOfRangeException(nameof(offset), "Invalid read range.");
                }

                int remaining = length;
                int destinationOffset = offset;
                if (prefixBit == 0 && prefixByte < prefix.Length)
                {
                    int prefixCopy = Math.Min(prefix.Length - prefixByte, remaining);
                    Buffer.BlockCopy(prefix, prefixByte, destination, destinationOffset, prefixCopy);
                    prefixByte += prefixCopy;
                    destinationOffset += prefixCopy;
                    remaining -= prefixCopy;
                }

                while (remaining > 0 && prefixByte < prefix.Length)
                {
                    destination[destinationOffset] = ReadByte();
                    destinationOffset++;
                    remaining--;
                }

                if (remaining > 0)
                {
                    remainder.ReadBytes(destination, destinationOffset, remaining);
                }
            }
        }

        /// <summary>Writes magic and digest, then delegates dictionary-prefixed input encoding.</summary>
        public static void Encode(IBitOutputStream output, IBitInputStream input, SharedDictionaryHint hint, IBitStreamCodec<long?> codec, byte[] magic)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }

            for (int index = 0; index < magic.Length; index++)
            {
                output.WriteByte(magic[index]);
            }

            byte[] digest = hint.DigestInternal;
            output.WriteBytes(digest, 0, digest.Length);
            codec.EncodeTo(output, new PrefixedBitInputStream(hint.DictionaryInternal, input), hint.TotalLength);
        }

        /// <summary>Verifies magic and digest, delegates decoding and strips the dictionary prefix.</summary>
        public static void Decode(IBitInputStream input, IBitOutputStream output, SharedDictionaryHint hint, IBitStreamCodec<long?> codec, byte[] magic)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }

            byte[] actualMagic = new byte[magic.Length];
            input.ReadBytes(actualMagic, 0, actualMagic.Length);
            for (int index = 0; index < magic.Length; index++)
            {
                if (actualMagic[index] != magic[index])
                {
                    throw new InvalidDataException("Invalid shared-dictionary stream magic.");
                }
            }

            byte[] digest = new byte[Sha256.DigestBytes];
            input.ReadBytes(digest, 0, digest.Length);
            if (!Sha256.Matches(hint.DigestInternal, digest))
            {
                throw new InvalidDataException("Shared-dictionary SHA-256 digest mismatch.");
            }

            ByteArrayBitOutputStream decodedOutput = new ByteArrayBitOutputStream();
            try
            {
                codec.DecodeFrom(input, decodedOutput, hint.TotalLength);
            }
            catch (Exception exception)
            {
                if (exception is InvalidDataException || exception is ArgumentException)
                {
                    throw;
                }

                throw new InvalidDataException("Shared-dictionary decoded prefix is truncated.");
            }

            byte[] decoded = decodedOutput.ToByteArray();
            byte[] dictionary = hint.DictionaryInternal;
            if (decoded.Length < dictionary.Length)
            {
                throw new InvalidDataException("Shared-dictionary decoded prefix is truncated.");
            }

            for (int index = 0; index < dictionary.Length; index++)
            {
                if (decoded[index] != dictionary[index])
                {
                    throw new InvalidDataException("Shared-dictionary decoded prefix does not match.");
                }
            }

            long contentLength = decoded.Length - dictionary.Length;
            if (contentLength != hint.ContentLength)
            {
                throw new InvalidDataException("Shared-dictionary content length mismatch. Expected: " + hint.ContentLength + " Actual: " + contentLength);
            }

            output.WriteBytes(decoded, dictionary.Length, decoded.Length - dictionary.Length);
        }
    }
}
