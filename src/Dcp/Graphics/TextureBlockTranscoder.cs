using System;

namespace Dcp.Graphics
{
    /// <summary>Target texture block family for intermediate transcoding.</summary>
    public sealed class TextureBlockFormat
    {
        /// <summary>BC7-style format tag 1.</summary>
        public static readonly TextureBlockFormat BC7 = new TextureBlockFormat("BC7", 1);

        /// <summary>ASTC-style format tag 2.</summary>
        public static readonly TextureBlockFormat ASTC = new TextureBlockFormat("ASTC", 2);

        /// <summary>ETC2-style format tag 3.</summary>
        public static readonly TextureBlockFormat ETC2 = new TextureBlockFormat("ETC2", 3);

        private readonly string nameValue;
        private readonly int tagValue;

        private TextureBlockFormat(string name, int tag)
        {
            nameValue = name;
            tagValue = tag;
        }

        /// <summary>Format name.</summary>
        public string Name
        {
            get { return nameValue; }
        }

        /// <summary>One-byte format tag.</summary>
        public int Tag
        {
            get { return tagValue; }
        }

        /// <summary>Returns all known format constants.</summary>
        public static TextureBlockFormat[] Values()
        {
            return new TextureBlockFormat[] { BC7, ASTC, ETC2 };
        }

        /// <summary>Looks up a format by name.</summary>
        public static TextureBlockFormat ValueOf(string name)
        {
            if (name == "BC7")
            {
                return BC7;
            }

            if (name == "ASTC")
            {
                return ASTC;
            }

            if (name == "ETC2")
            {
                return ETC2;
            }

            throw new ArgumentException("Unknown texture block format: " + name, nameof(name));
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return nameValue;
        }
    }

    /// <summary>Intermediate block-texture representation with transcoding headers.</summary>
    public sealed class TextureBlockTranscoder
    {
        /// <summary>Named format constants mirroring the Format enum.</summary>
        public static class Format
        {
            /// <summary>BC7-style format tag 1.</summary>
            public static TextureBlockFormat BC7
            {
                get { return TextureBlockFormat.BC7; }
            }

            /// <summary>ASTC-style format tag 2.</summary>
            public static TextureBlockFormat ASTC
            {
                get { return TextureBlockFormat.ASTC; }
            }

            /// <summary>ETC2-style format tag 3.</summary>
            public static TextureBlockFormat ETC2
            {
                get { return TextureBlockFormat.ETC2; }
            }

            /// <summary>Returns all known format constants.</summary>
            public static TextureBlockFormat[] Values()
            {
                return TextureBlockFormat.Values();
            }

            /// <summary>Looks up a format by name.</summary>
            public static TextureBlockFormat ValueOf(string name)
            {
                return TextureBlockFormat.ValueOf(name);
            }
        }

        private readonly int firstEndpoint;
        private readonly int secondEndpoint;
        private readonly int[] selectorValues;

        /// <summary>Creates a block with two RGB565 endpoints and sixteen 2-bit selectors.</summary>
        public TextureBlockTranscoder(int endpoint0, int endpoint1, int[] selectors)
        {
            if (endpoint0 < 0 || endpoint0 > 0xffff || endpoint1 < 0 || endpoint1 > 0xffff)
            {
                throw new ArgumentOutOfRangeException(nameof(endpoint0), "RGB565 endpoints must fit in 16 bits.");
            }

            if (selectors == null || selectors.Length != 16)
            {
                throw new ArgumentException("Texture block requires 16 selectors.", nameof(selectors));
            }

            int[] values = new int[16];
            for (int index = 0; index < 16; index++)
            {
                int selector = selectors[index];
                if (selector < 0 || selector > 3)
                {
                    throw new ArgumentOutOfRangeException(nameof(selectors), "Selectors must be in range 0-3.");
                }

                values[index] = selector;
            }

            firstEndpoint = endpoint0;
            secondEndpoint = endpoint1;
            selectorValues = values;
        }

        /// <summary>Returns the first RGB565 endpoint.</summary>
        public int Endpoint0()
        {
            return firstEndpoint;
        }

        /// <summary>Returns the second RGB565 endpoint.</summary>
        public int Endpoint1()
        {
            return secondEndpoint;
        }

        /// <summary>Returns a copy of the sixteen selectors.</summary>
        public int[] Selectors()
        {
            int[] copy = new int[selectorValues.Length];
            Array.Copy(selectorValues, copy, selectorValues.Length);
            return copy;
        }

        /// <summary>Serializes the block to a 9-byte transcoded payload for the target format.</summary>
        public byte[] Transcode(TextureBlockFormat format)
        {
            if (format == null)
            {
                throw new ArgumentNullException(nameof(format));
            }

            return TranscodeTag(format.Tag);
        }

        /// <summary>Serializes the block to a 9-byte payload for the named format.</summary>
        public byte[] Transcode(string format)
        {
            if (format == null)
            {
                throw new ArgumentNullException(nameof(format));
            }

            if (format == "BC7")
            {
                return TranscodeTag(1);
            }

            if (format == "ASTC")
            {
                return TranscodeTag(2);
            }

            if (format == "ETC2")
            {
                return TranscodeTag(3);
            }

            throw new ArgumentException("Unknown texture block format tag: " + format, nameof(format));
        }

        /// <summary>Serializes the block to a 9-byte payload for a numeric format tag.</summary>
        public byte[] Transcode(int formatTag)
        {
            if (formatTag < 1 || formatTag > 3)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(formatTag),
                    "Unknown texture block format tag: " + formatTag);
            }

            return TranscodeTag(formatTag);
        }

        private byte[] TranscodeTag(int tag)
        {
            byte[] payload = new byte[9];
            payload[0] = (byte)(tag & 0xff);
            payload[1] = (byte)((firstEndpoint >> 8) & 0xff);
            payload[2] = (byte)(firstEndpoint & 0xff);
            payload[3] = (byte)((secondEndpoint >> 8) & 0xff);
            payload[4] = (byte)(secondEndpoint & 0xff);
            uint packed = 0;
            for (int index = 0; index < 16; index++)
            {
                packed |= (uint)selectorValues[index] << (index * 2);
            }

            payload[5] = (byte)((packed >> 24) & 0xffU);
            payload[6] = (byte)((packed >> 16) & 0xffU);
            payload[7] = (byte)((packed >> 8) & 0xffU);
            payload[8] = (byte)(packed & 0xffU);
            return payload;
        }

        /// <summary>Parses a 9-byte transcoded payload back into a block.</summary>
        public static TextureBlockTranscoder FromTranscoded(byte[] payload)
        {
            if (payload == null || payload.Length != 9)
            {
                throw new ArgumentException("Transcoded texture block must contain 9 bytes.", nameof(payload));
            }

            int tag = payload[0] & 0xff;
            if (tag < 1 || tag > 3)
            {
                throw new ArgumentException("Unknown texture block format tag: " + tag, nameof(payload));
            }

            int e0 = ((payload[1] & 0xff) << 8) | (payload[2] & 0xff);
            int e1 = ((payload[3] & 0xff) << 8) | (payload[4] & 0xff);
            uint packed = ((uint)(payload[5] & 0xff) << 24)
                | ((uint)(payload[6] & 0xff) << 16)
                | ((uint)(payload[7] & 0xff) << 8)
                | (uint)(payload[8] & 0xff);
            int[] selectors = new int[16];
            for (int index = 0; index < 16; index++)
            {
                selectors[index] = (int)((packed >> (index * 2)) & 3U);
            }

            return new TextureBlockTranscoder(e0, e1, selectors);
        }
    }
}
