using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;
using Xunit;

namespace Dcp.Tests
{
    public sealed class AdvancedCodecTests
    {
        [Fact]
        public void BurrowsWheelerTransformMatchesKnownVectorAndRoundTrips()
        {
            byte[] banana = Encoding.ASCII.GetBytes("banana");
            BurrowsWheelerResult result = BurrowsWheelerCodec.Forward(banana);
            Assert.Equal(3, result.PrimaryIndex);
            Assert.Equal(Encoding.ASCII.GetBytes("nnbaaa"), result.LastColumn);
            Assert.Equal(banana, BurrowsWheelerCodec.Inverse(result.LastColumn, result.PrimaryIndex));

            BurrowsWheelerCodec codec = new BurrowsWheelerCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("the quick brown fox jumps over the lazy dog; the quick brown fox");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Equal(4, codec.Encode(new byte[0]).Length);
            Assert.Empty(codec.Decode(codec.Encode(new byte[0]), 0L));
            Assert.Throws<ArgumentNullException>(delegate { BurrowsWheelerCodec.Forward(null); });
            Assert.Throws<ArgumentNullException>(delegate { BurrowsWheelerCodec.Inverse(null, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BurrowsWheelerCodec.Inverse(new byte[] { 1 }, 1); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
        }

        [Fact]
        public void LzCodecRoundTripsLiteralAndMatchStreams()
        {
            LzCodec codec = new LzCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("abcabcabcabcabcabc xyz xyz xyz abcabcabcabc");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.True(encoded.Length < data.Length);

            byte[] binary = new byte[2048];
            for (int index = 0; index < binary.Length; index++)
            {
                binary[index] = (byte)((index * 31) % 17);
            }

            byte[] binaryEncoded = codec.Encode(binary);
            Assert.Equal(binary, codec.Decode(binaryEncoded, binary.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void LzwCodecRoundTripsAndHandlesDictionaryGrowth()
        {
            LzwCodec codec = new LzwCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("TOBEORNOTTOBEORTOBEORNOT to be or not to be, that is the question");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));

            byte[] large = new byte[12000];
            for (int index = 0; index < large.Length; index++)
            {
                large[index] = (byte)((index * 13 + (index / 97)) & 255);
            }

            byte[] largeEncoded = codec.Encode(large);
            Assert.Equal(large, codec.Decode(largeEncoded, large.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void SnappyCodecRoundTripsSelfDescribingBlocks()
        {
            SnappyCodec codec = new SnappyCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("snappy snappy snappy compression compression primitives");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded));
            Assert.True(encoded.Length < data.Length);

            byte[] large = new byte[20000];
            for (int index = 0; index < large.Length; index++)
            {
                large[index] = (byte)((index * 7 + (index / 131)) & 255);
            }

            byte[] largeEncoded = codec.Encode(large);
            Assert.Equal(large, codec.Decode(largeEncoded, 12345L));
            Assert.Empty(codec.Decode(codec.Encode(new byte[0])));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null); });
            Assert.Throws<EndOfStreamException>(delegate { codec.Decode(new byte[] { 1 }); });
        }


        [Fact]
        public void ShannonFanoCodecRoundTripsAndRejectsInvalidHints()
        {
            ShannonFanoCodec codec = new ShannonFanoCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("shannon fano shannon fano shannon fano");
            byte[] encoded = codec.Encode(data);
            Assert.True(encoded.Length < data.Length);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            byte[] single = Encoding.UTF8.GetBytes("aaaaaaaa");
            Assert.Equal(single, codec.Decode(codec.Encode(single), single.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void BpeCodecRoundTripsAndHandlesSelfDescribingHeader()
        {
            BpeCodec codec = new BpeCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("abracadabra abracadabra abracadabra banana banana");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded));
            byte[] single = new byte[] { 7 };
            Assert.Equal(single, codec.Decode(codec.Encode(single)));
            Assert.Empty(codec.Decode(codec.Encode(new byte[0])));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null); });
            Assert.Throws<EndOfStreamException>(delegate { codec.Decode(new byte[] { 1 }); });

            ByteArrayBitOutputStream invalidWidth = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(invalidWidth, 1, 32);
            BitUtil.WriteUnsigned(invalidWidth, 9, 8);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(invalidWidth.ToByteArray()); });

            ByteArrayBitOutputStream invalidMerge = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(invalidMerge, 1, 32);
            BitUtil.WriteUnsigned(invalidMerge, 8, 8);
            BitUtil.WriteUnsigned(invalidMerge, 1, 16);
            BitUtil.WriteUnsigned(invalidMerge, 300, 16);
            BitUtil.WriteUnsigned(invalidMerge, 0, 16);
            BitUtil.WriteUnsigned(invalidMerge, 0, 8);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(invalidMerge.ToByteArray()); });
        }

        [Fact]
        public void ZstandardCodecRoundTripsRawAndRleBlocks()
        {
            ZstandardCodec codec = new ZstandardCodec();
            byte[] mixed = new byte[200000];
            for (int index = 0; index < mixed.Length; index++)
            {
                mixed[index] = (byte)((index * 17) ^ (index >> 5));
            }

            byte[] mixedEncoded = codec.Encode(mixed);
            Assert.Equal(mixed, codec.Decode(mixedEncoded, mixed.Length));
            byte[] uniform = new byte[100000];
            for (int index = 0; index < uniform.Length; index++)
            {
                uniform[index] = 0x5A;
            }

            byte[] uniformEncoded = codec.Encode(uniform);
            Assert.True(uniformEncoded.Length < 1000);
            Assert.Equal(uniform, codec.Decode(uniformEncoded));
            Assert.Empty(codec.Decode(codec.Encode(new byte[0])));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(mixed), null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0, 0, 0, 0 }); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(mixedEncoded, mixed.Length + 1); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0x28, 0xb5, 0x2f, 0xfd, 0x08 }); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0x28, 0xb5, 0x2f, 0xfd, 0x04 }); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0x28, 0xb5, 0x2f, 0xfd, 0xA0, 0, 0, 0, 0, 0x04, 0, 0 }); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0x28, 0xb5, 0x2f, 0xfd, 0xA0, 0, 0, 0, 0, 0x06, 0, 0 }); });
        }

        [Fact]
        public void BrotliCodecRoundTripsAndRejectsInvalidHints()
        {
            BrotliCodec codec = new BrotliCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("brotli style lz77 brotli style lz77 brotli style lz77");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.True(encoded.Length < data.Length);
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void MatchFinderFindsLongestBackwardMatch()
        {
            byte[] input = Encoding.ASCII.GetBytes("abcabcabcabc");
            Lz77MatchFinder finder = new Lz77MatchFinder(input, 65535, 3, 258);
            for (int index = 0; index < 3; index++)
            {
                finder.Insert(index);
            }

            Lz77Match match = finder.FindLongestMatch(3);
            Assert.True(match.Found);
            Assert.Equal(3, match.Distance);
            Assert.Equal(9, match.Length);
            Assert.False(Lz77Match.None.Found);
            Assert.Throws<ArgumentNullException>(delegate { new Lz77MatchFinder(null, 1, 1, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new Lz77MatchFinder(input, 0, 1, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { finder.FindLongestMatch(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { finder.Insert(input.Length); });
        }
    }
}
