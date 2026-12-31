using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Variable-name coded string codec using a local interned name table.</summary>
    public sealed class VariableNameCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int RecordLiteral = 0;
        private const int RecordNameDefinition = 1;
        private const int RecordNameReference = 2;

        /// <inheritdoc />
        public bool IsBufferingCodec
        {
            get { return true; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "Variable-name");
            byte[] bytes = CodecSupport.ReadBytes(input, length);
            Dictionary<string, int> names = new Dictionary<string, int>();
            int nameCount = 0;
            int position = 0;
            while (position < bytes.Length)
            {
                if (IsNameCharacter(bytes[position]))
                {
                    int end = position + 1;
                    while (end < bytes.Length && IsNameCharacter(bytes[end]))
                    {
                        end++;
                    }

                    string name = System.Text.Encoding.ASCII.GetString(bytes, position, end - position);
                    int existing;
                    if (names.TryGetValue(name, out existing))
                    {
                        BitUtil.WriteUnsigned(output, RecordNameReference, 8);
                        BitUtil.WriteUnsigned(output, (ulong)existing, 16);
                    }
                    else
                    {
                        int code = nameCount;
                        if (code > 0xffff)
                        {
                            throw new InvalidOperationException("Too many variable names to encode.");
                        }

                        names[name] = code;
                        nameCount++;
                        int nameLength = end - position;
                        if (nameLength > 0xffff)
                        {
                            throw new ArgumentException("Variable name too long.");
                        }

                        BitUtil.WriteUnsigned(output, RecordNameDefinition, 8);
                        BitUtil.WriteUnsigned(output, (ulong)nameLength, 16);
                        output.WriteBytes(bytes, position, nameLength);
                    }

                    position = end;
                }
                else
                {
                    BitUtil.WriteUnsigned(output, RecordLiteral, 8);
                    BitUtil.WriteUnsigned(output, bytes[position], 8);
                    position++;
                }
            }
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int length = CodecSupport.CheckedLength(hint, "Variable-name");
            List<byte[]> names = new List<byte[]>();
            int produced = 0;
            while (produced < length)
            {
                int record = (int)BitUtil.ReadUnsigned(input, 8);
                if (record == RecordLiteral)
                {
                    int literal = (int)BitUtil.ReadUnsigned(input, 8);
                    output.WriteByte((byte)literal);
                    produced++;
                }
                else if (record == RecordNameDefinition)
                {
                    int nameLength = (int)BitUtil.ReadUnsigned(input, 16);
                    if (nameLength > length - produced)
                    {
                        throw new InvalidDataException("Name definition exceeds hinted output length.");
                    }

                    byte[] name = CodecSupport.ReadBytes(input, nameLength);
                    names.Add(name);
                    output.WriteBytes(name, 0, name.Length);
                    produced += nameLength;
                }
                else if (record == RecordNameReference)
                {
                    int index = (int)BitUtil.ReadUnsigned(input, 16);
                    if (index >= names.Count)
                    {
                        throw new InvalidDataException("Name reference out of range: " + index);
                    }

                    byte[] name = names[index];
                    if (name.Length > length - produced)
                    {
                        throw new InvalidDataException("Name reference exceeds hinted output length.");
                    }

                    output.WriteBytes(name, 0, name.Length);
                    produced += name.Length;
                }
                else
                {
                    throw new InvalidDataException("Unknown record type: " + record);
                }
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        private static bool IsNameCharacter(byte value)
        {
            return (value >= 97 && value <= 122)
                || (value >= 65 && value <= 90)
                || (value >= 48 && value <= 57)
                || value == 95;
        }
    }
}
