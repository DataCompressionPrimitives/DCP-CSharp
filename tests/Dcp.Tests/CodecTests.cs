using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Xunit;

namespace Dcp.Tests
{
    public sealed class CodecTests
    {
        [Fact]
        public void RunLengthCodecRoundTripsAndCompressesRuns()
        {
            RunLengthCodec codec = new RunLengthCodec();
            byte[] data = Encoding.UTF8.GetBytes("aaaaabbbbcccddeeffffffgggggggggg");
            byte[] encoded = codec.Encode(data);
            Assert.True(encoded.Length < data.Length);
            Assert.Equal(data, codec.Decode(encoded, data.Length));

            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0));

            byte[] longRun = new byte[70000];
            for (int index = 0; index < longRun.Length; index++)
            {
                longRun[index] = (byte)(index / 65535);
            }

            byte[] longEncoded = codec.Encode(longRun);
            Assert.Equal(longRun, codec.Decode(longEncoded, longRun.Length));

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            codec.EncodeTo(output, new ByteArrayBitInputStream(new byte[] { 1, 1, 2 }), 3L);
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(output, new ByteArrayBitInputStream(new byte[] { 1 }), null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null); });

            ByteArrayBitOutputStream malformed = new ByteArrayBitOutputStream();
            malformed.WriteByte(1);
            malformed.WriteByte(0);
            malformed.WriteByte(0);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(malformed.ToByteArray(), 1L); });

            ByteArrayBitOutputStream tooLong = new ByteArrayBitOutputStream();
            tooLong.WriteByte(1);
            tooLong.WriteByte(0);
            tooLong.WriteByte(2);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(tooLong.ToByteArray(), 1L); });
        }

        [Fact]
        public void MoveToFrontCodecRoundTripsAllByteValues()
        {
            MoveToFrontCodec codec = new MoveToFrontCodec();
            byte[] data = new byte[512];
            for (int index = 0; index < data.Length; index++)
            {
                data[index] = (byte)((index * 37) & 255);
            }

            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Equal(new byte[] { 1, 1, 0, 1 }, codec.Encode(new byte[] { 1, 0, 0, 1 }));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0));
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void DeltaCodecEncodesAndDecodesSignedSequences()
        {
            long[] values = new long[] { 10L, 12L, 9L, 9L, 100L, -50L, 0L };
            long[] deltas = DeltaCodec.Encode(values);
            Assert.Equal(new long[] { 10L, 2L, -3L, 0L, 91L, -150L, 50L }, deltas);
            Assert.Equal(values, DeltaCodec.Decode(deltas));

            foreach (int width in new int[] { 8, 16, 64 })
            {
                long[] smallValues = new long[] { 0L, 1L, -1L, 3L, -3L };
                ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
                DeltaCodec.WriteTo(output, smallValues, width);
                ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
                Assert.Equal(smallValues, DeltaCodec.ReadFrom(input, width));
            }

            Assert.Throws<ArgumentNullException>(delegate { DeltaCodec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { DeltaCodec.Decode(null); });
            Assert.Throws<OverflowException>(delegate { DeltaCodec.Encode(new long[] { long.MinValue, long.MaxValue }); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { DeltaCodec.WriteTo(new ByteArrayBitOutputStream(), new long[] { 1L }, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { DeltaCodec.ReadFrom(new ByteArrayBitInputStream(new byte[1]), 65); });
            Assert.Throws<ArgumentNullException>(delegate { DeltaCodec.WriteTo(null, new long[0], 8); });
            Assert.Throws<ArgumentNullException>(delegate { DeltaCodec.ReadFrom(null, 8); });
        }

        [Fact]
        public void HuffmanCodecRoundTripsTextSingleSymbolAndBinaryData()
        {
            HuffmanCodec codec = new HuffmanCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] text = Encoding.UTF8.GetBytes("abracadabra abracadabra abracadabra");
            byte[] encoded = codec.Encode(text);
            Assert.True(encoded.Length < text.Length);
            Assert.Equal(text, codec.Decode(encoded, text.Length));

            byte[] single = Encoding.UTF8.GetBytes("aaaaaaaaaaaaaaaa");
            byte[] singleEncoded = codec.Encode(single);
            Assert.Equal(single, codec.Decode(singleEncoded, single.Length));

            byte[] binary = new byte[1024];
            for (int index = 0; index < binary.Length; index++)
            {
                binary[index] = (byte)((index * 73) ^ (index >> 2));
            }

            byte[] binaryEncoded = codec.Encode(binary);
            Assert.Equal(binary, codec.Decode(binaryEncoded, binary.Length));

            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(text), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(new byte[] { 1 }, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
            Assert.Throws<EndOfStreamException>(delegate { codec.Decode(new byte[0], 1L); });
        }

        [Fact]
        public void CanonicalHuffmanBuildsCanonicalCodesAndRoundTrips()
        {
            CanonicalHuffmanTable table = CanonicalHuffman.FromCodeLengths(new int[] { 0, 1, 2, 3 }, new int[] { 2, 2, 2, 2 });
            Assert.Equal(4, table.SymbolCount);
            Assert.Equal(2, table.MaximumLength());
            Assert.Equal(2, table.CodeLength(3));
            Assert.Equal(0, table.SymbolAt(0));
            Assert.Equal(2, table.LengthAt(0));

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            table.WriteSymbol(output, 0);
            table.WriteSymbol(output, 1);
            table.WriteSymbol(output, 2);
            table.WriteSymbol(output, 3);
            ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Equal(0, table.ReadSymbol(input));
            Assert.Equal(1, table.ReadSymbol(input));
            Assert.Equal(2, table.ReadSymbol(input));
            Assert.Equal(3, table.ReadSymbol(input));
            Assert.Throws<ArgumentException>(delegate { table.WriteSymbol(output, 99); });
            Assert.Throws<ArgumentException>(delegate { table.CodeLength(99); });
            Assert.Throws<ArgumentNullException>(delegate { table.WriteSymbol(null, 0); });
            Assert.Throws<ArgumentNullException>(delegate { table.ReadSymbol(null); });

            CanonicalHuffmanTable weighted = CanonicalHuffman.Build(new int[] { 65, 66, 67, 68 }, new long[] { 5, 3, 2, 1 }, CanonicalHuffman.MaximumCodeBits);
            Assert.Equal(4, weighted.SymbolCount);
            Assert.True(weighted.MaximumLength() >= 2);
            Assert.Throws<ArgumentNullException>(delegate { CanonicalHuffman.Build(null, new long[] { 1 }, 8); });
            Assert.Throws<ArgumentNullException>(delegate { CanonicalHuffman.Build(new int[] { 1 }, null, 8); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.Build(new int[0], new long[0], 8); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.Build(new int[] { 1, 2 }, new long[] { 1 }, 8); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { CanonicalHuffman.Build(new int[] { 1 }, new long[] { 1 }, 0); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.Build(new int[] { 1 }, new long[] { 0 }, 8); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.Build(new int[] { 1, 1 }, new long[] { 1, 1 }, 8); });
            Assert.Throws<ArgumentNullException>(delegate { CanonicalHuffman.FromCodeLengths(null, new int[] { 1 }); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.FromCodeLengths(new int[] { 1 }, new int[0]); });
            Assert.Throws<ArgumentException>(delegate { CanonicalHuffman.FromCodeLengths(new int[] { 1 }, new int[] { 0 }); });
            Assert.Throws<InvalidDataException>(delegate { CanonicalHuffman.FromCodeLengths(new int[] { 0, 1, 2 }, new int[] { 1, 1, 1 }); });
        }

        [Fact]
        public void CanonicalHuffmanCodecRoundTripsAndRejectsMalformedStreams()
        {
            CanonicalHuffmanCodec codec = new CanonicalHuffmanCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("canonical huffman canonical huffman");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));

            byte[] single = Encoding.UTF8.GetBytes("zzzzzz");
            Assert.Equal(single, codec.Decode(codec.Encode(single), single.Length));
            Assert.Throws<ArgumentException>(delegate { codec.Encode(data, -1L); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });

            ByteArrayBitOutputStream malformedCount = new ByteArrayBitOutputStream();
            malformedCount.WriteByte(0);
            malformedCount.WriteByte(0);
            malformedCount.WriteByte(0);
            malformedCount.WriteByte(0);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(malformedCount.ToByteArray(), 1L); });

            ByteArrayBitOutputStream malformedLength = new ByteArrayBitOutputStream();
            malformedLength.WriteByte(0);
            malformedLength.WriteByte(0);
            malformedLength.WriteByte(0);
            malformedLength.WriteByte(1);
            malformedLength.WriteByte(65);
            malformedLength.WriteByte(0);
            malformedLength.WriteByte(0);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(malformedLength.ToByteArray(), 1L); });
        }

        [Fact]
        public void CodecSupportValidatesHintsAndCopiesBytes()
        {
            Assert.Equal(5, CodecSupport.CheckedLength(5L, "Test"));
            Assert.Throws<ArgumentException>(delegate { CodecSupport.CheckedLength(null, "Test"); });
            Assert.Throws<ArgumentException>(delegate { CodecSupport.CheckedLength(-1L, "Test"); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { CodecSupport.CheckedLength((long)int.MaxValue + 1L, "Test"); });
            byte[] source = new byte[] { 1, 2, 3, 4 };
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            CodecSupport.WriteBytes(output, source);
            ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Equal(source, CodecSupport.ReadBytes(input, source.Length));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { CodecSupport.ReadBytes(input, -1); });
            Assert.Throws<ArgumentNullException>(delegate { CodecSupport.ReadBytes(null, 0); });
            Assert.Throws<ArgumentNullException>(delegate { CodecSupport.WriteBytes(null, source); });
            Assert.Throws<ArgumentNullException>(delegate { CodecSupport.WriteBytes(output, null); });
        }
    }
}
