using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Morse codec for uppercase ASCII text.</summary>
    public sealed class MorseCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int Dot = 1;
        private const int Dash = 2;
        private const int WordSpace = 3;
        private const int End = 0;
        private static readonly Dictionary<char, string> EncodeTable = BuildEncodeTable();
        private static readonly Dictionary<string, char> DecodeTable = BuildDecodeTable();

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

            int length = CodecSupport.CheckedLength(hint, "Morse");
            for (int index = 0; index < length; index++)
            {
                char character = (char)input.ReadByte();
                if (character == ' ')
                {
                    WriteToken(output, WordSpace);
                    continue;
                }

                string morse;
                if (!EncodeTable.TryGetValue(character, out morse))
                {
                    throw new ArgumentException("Unsupported Morse character: '" + character + "'");
                }

                for (int morseIndex = 0; morseIndex < morse.Length; morseIndex++)
                {
                    WriteToken(output, morse[morseIndex] == '.' ? Dot : Dash);
                }

                WriteToken(output, End);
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

            int length = CodecSupport.CheckedLength(hint, "Morse");
            string currentMorse = string.Empty;
            int produced = 0;
            while (produced < length)
            {
                int token = (int)BitUtil.ReadUnsigned(input, 2);
                if (token == Dot)
                {
                    currentMorse += ".";
                }
                else if (token == Dash)
                {
                    currentMorse += "-";
                }
                else if (token == End)
                {
                    if (currentMorse.Length == 0)
                    {
                        throw new InvalidDataException("Empty Morse character code.");
                    }

                    char character;
                    if (!DecodeTable.TryGetValue(currentMorse, out character))
                    {
                        throw new InvalidDataException("Unknown Morse code: " + currentMorse);
                    }

                    output.WriteByte((byte)character);
                    currentMorse = string.Empty;
                    produced++;
                }
                else if (token == WordSpace)
                {
                    if (currentMorse.Length != 0)
                    {
                        throw new InvalidDataException("Word space inside Morse character.");
                    }

                    output.WriteByte((byte)' ');
                    produced++;
                }
                else
                {
                    throw new InvalidDataException("Unknown Morse token: " + token);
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

        private static void WriteToken(IBitOutputStream output, int token)
        {
            BitUtil.WriteUnsigned(output, (ulong)token, 2);
        }

        private static Dictionary<char, string> BuildEncodeTable()
        {
            Dictionary<char, string> table = new Dictionary<char, string>();
            string[] letters = new string[]
            {
                ".-", "-...", "-.-.", "-..", ".", "..-.", "--.", "....", "..", ".---", "-.-", ".-..",
                "--", "-.", "---", ".--.", "--.-", ".-.", "...", "-", "..-", "...-", ".--", "-..-",
                "-.--", "--.."
            };
            for (int index = 0; index < letters.Length; index++)
            {
                table[(char)(65 + index)] = letters[index];
            }

            string[] digits = new string[]
            {
                "-----", ".----", "..---", "...--", "....-", ".....", "-....", "--...", "---..", "----."
            };
            for (int index = 0; index < digits.Length; index++)
            {
                table[(char)(48 + index)] = digits[index];
            }

            table['.'] = ".-.-.-";
            table[','] = "--..--";
            table['?'] = "..--..";
            table['\''] = ".----.";
            table['!'] = "-.-.--";
            table['/'] = "-..-.";
            table['('] = "-.--.";
            table[')'] = "-.--.-";
            table['&'] = ".-...";
            table[':'] = "---...";
            table[';'] = "-.-.-.";
            table['='] = "-...-";
            table['+'] = ".-.-.";
            table['-'] = "-....-";
            table['_'] = "..--.-";
            table['"'] = ".-..-.";
            table['$'] = "...-..-";
            table['@'] = ".--.-.";
            return table;
        }

        private static Dictionary<string, char> BuildDecodeTable()
        {
            Dictionary<string, char> table = new Dictionary<string, char>();
            foreach (KeyValuePair<char, string> entry in EncodeTable)
            {
                table[entry.Value] = entry.Key;
            }

            return table;
        }
    }
}
