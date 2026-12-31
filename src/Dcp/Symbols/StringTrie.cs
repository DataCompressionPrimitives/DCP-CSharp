using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Objects;
using Dcp.Primitives;

namespace Dcp.Symbols
{
    /// <summary>String trie built on Trie&lt;string&gt; with insertion-order binary SerDe.</summary>
    public sealed class StringTrie : Trie<string>, IBitStreamSerializable<StringTrie>
    {
        private readonly List<string> words = new List<string>();

        /// <summary>Inserts a string into the trie.</summary>
        public void Insert(string value, int code = -1)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            List<string> characters = new List<string>(value.Length);
            for (int index = 0; index < value.Length; index++)
            {
                characters.Add(value[index].ToString());
            }

            base.Insert(characters, value.Length, code);
            if (!words.Contains(value))
            {
                words.Add(value);
            }
        }

        /// <summary>Reports whether the exact word is present.</summary>
        public bool Contains(string value)
        {
            if (value == null)
            {
                return false;
            }

            List<string> characters = new List<string>(value.Length);
            for (int index = 0; index < value.Length; index++)
            {
                characters.Add(value[index].ToString());
            }

            return base.Contains(characters);
        }

        /// <summary>Reports whether any word begins with the prefix.</summary>
        public bool StartsWith(string prefix)
        {
            if (prefix == null)
            {
                return false;
            }

            List<string> characters = new List<string>(prefix.Length);
            for (int index = 0; index < prefix.Length; index++)
            {
                characters.Add(prefix[index].ToString());
            }

            return base.StartsWith(characters);
        }

        /// <summary>Clears trie entries and the serialization word list.</summary>
        public new void Clear()
        {
            base.Clear();
            words.Clear();
        }

        /// <inheritdoc />
        public StringTrie ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Trie word count out of range: " + countValue);
            }

            StringTrie trie = new StringTrie();
            for (int wordIndex = 0; wordIndex < (int)countValue; wordIndex++)
            {
                ulong byteLengthValue = BitUtil.ReadUnsigned(input, 32);
                if (byteLengthValue > int.MaxValue)
                {
                    throw new System.IO.InvalidDataException("Trie word byte length out of range: " + byteLengthValue);
                }

                byte[] bytes = CodecSupportReadBytes(input, (int)byteLengthValue);
                trie.Insert(TextCodec.DecodeUtf8(bytes));
            }

            return trie;
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, (ulong)words.Count, 32);
            for (int wordIndex = 0; wordIndex < words.Count; wordIndex++)
            {
                byte[] bytes = TextCodec.EncodeUtf8(words[wordIndex]);
                BitUtil.WriteUnsigned(output, (ulong)bytes.Length, 32);
                output.WriteBytes(bytes, 0, bytes.Length);
            }
        }

        private static byte[] CodecSupportReadBytes(IBitInputStream input, int count)
        {
            byte[] bytes = new byte[count];
            input.ReadBytes(bytes, 0, count);
            return bytes;
        }
    }
}
