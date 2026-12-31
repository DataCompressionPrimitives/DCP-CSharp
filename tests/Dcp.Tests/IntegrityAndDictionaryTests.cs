using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.Integrity;
using Dcp.IO;
using Xunit;

namespace Dcp.Tests
{
    public sealed class IntegrityAndDictionaryTests
    {
        [Fact]
        public void CrcMatchesStandardVectorsAndValidatesRanges()
        {
            Crc crc32 = Crc.Crc32();
            Assert.Equal(32, crc32.Width);
            Assert.Equal(0x04c11db7U, crc32.Polynomial);
            Assert.Equal(0xffffffffU, crc32.InitialValue);
            Assert.True(crc32.ReflectInput);
            Assert.True(crc32.ReflectOutput);
            Assert.Equal(0xffffffffU, crc32.XorOut);
            Assert.Equal(0xcbf43926U, crc32.Compute(Encoding.ASCII.GetBytes("123456789")));
            Assert.Equal(0U, crc32.Compute(new byte[0]));
            Assert.Equal(crc32.Compute(Encoding.ASCII.GetBytes("abc")), crc32.Compute(Encoding.ASCII.GetBytes("abc")));
            Assert.Equal(3355U, Crc.Ft8().Compute(new byte[] { 0x12, 0x34 }));
            Assert.Throws<ArgumentNullException>(delegate { crc32.Compute(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { crc32.Compute(new byte[3], 2, 2); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Crc.Of(0, 1, 0, false, false, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Crc.Of(8, 0, 0, false, false, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Crc.Of(8, 0x100, 0, false, false, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Crc.Of(8, 1, 256, false, false, 0); });
            Assert.Equal(7U, Crc.Of(8, 0x07, 0, false, false, 0).ComputeBits(new byte[] { 0x80 }, 1));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { crc32.ComputeBits(new byte[1], 9); });
        }

        [Fact]
        public void Sha256ProducesKnownDigestAndMatches()
        {
            byte[] digest = Sha256.Digest(Encoding.ASCII.GetBytes("abc"));
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Sha256.Hex(Encoding.ASCII.GetBytes("abc")));
            Assert.True(Sha256.Matches(digest, digest));
            Assert.False(Sha256.Matches(digest, new byte[32]));
            Assert.False(Sha256.Matches(digest, new byte[1]));
            Assert.Throws<ArgumentNullException>(delegate { Sha256.Digest(null); });
            Assert.Throws<ArgumentNullException>(delegate { Sha256.Matches(null, digest); });
        }

        [Fact]
        public void StreamDeltaRoundTripsAndValidatesHints()
        {
            StreamDeltaEncoder codec = new StreamDeltaEncoder();
            byte[] data = new byte[] { 10, 10, 11, 0, 255, 1, 2, 2, 2 };
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Equal(new byte[] { 10, 0, 1, 245, 255, 2, 1, 0, 0 }, encoded);
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void SharedDictionaryCodecsRoundTripAndVerifyHeaders()
        {
            byte[] dictionary = Encoding.UTF8.GetBytes("shared dictionary header data compression primitives ");
            byte[] content = Encoding.UTF8.GetBytes("content that follows the shared dictionary prefix");
            SharedDictionaryHint hint = new SharedDictionaryHint(dictionary, content.Length);
            Assert.Equal(content.Length, hint.ContentLength);
            Assert.Equal(dictionary.Length + content.Length, hint.TotalLength);
            Assert.Equal(32, hint.Digest.Length);
            Assert.NotSame(dictionary, hint.Dictionary);
            Assert.Equal(dictionary, hint.Dictionary);

            DcbCodec dcb = new DcbCodec();
            Assert.True(dcb.IsBufferingCodec);
            byte[] dcbEncoded = dcb.Encode(content, hint);
            Assert.Equal(content, dcb.Decode(dcbEncoded, hint));
            Assert.Throws<InvalidDataException>(delegate { dcb.Decode(dcbEncoded, new SharedDictionaryHint(Encoding.UTF8.GetBytes("other"), content.Length)); });
            Assert.Throws<InvalidDataException>(delegate { dcb.Decode(new byte[] { 0, 0, 0, 0 }, hint); });

            DczCodec dcz = new DczCodec();
            Assert.True(dcz.IsBufferingCodec);
            byte[] dczEncoded = dcz.Encode(content, hint);
            Assert.Equal(content, dcz.Decode(dczEncoded, hint));
            Assert.Throws<ArgumentNullException>(delegate { dcb.Encode(null, hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.Encode(content, null); });
            Assert.Throws<ArgumentNullException>(delegate { new SharedDictionaryHint(null, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new SharedDictionaryHint(dictionary, -1); });
        }

        [Fact]
        public void IntegrityAndDictionaryHelpersRejectInvalidInputs()
        {
            Crc crc = Crc.Of(8, 0x07, 0, false, false, 0);
            Assert.Equal(0U, crc.ComputeBits(new byte[1], 0));
            Assert.Equal(crc.Compute(new byte[] { 0x80 }), crc.ComputeBits(new byte[] { 0x80 }, 8));
            Assert.Equal(0U, crc.Compute(new byte[2], 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { crc.Compute(new byte[2], -1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { crc.ComputeBits(new byte[1], -1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Crc.Of(33, 1, 0, false, false, 0); });

            byte[] dictionary = Encoding.UTF8.GetBytes("shared dictionary header data compression primitives ");
            byte[] content = Encoding.UTF8.GetBytes("content");
            SharedDictionaryHint hint = new SharedDictionaryHint(dictionary, content.Length);
            DcbCodec dcb = new DcbCodec();
            DczCodec dcz = new DczCodec();
            Assert.Throws<ArgumentNullException>(delegate { dcb.EncodeTo(null, new ByteArrayBitInputStream(content), hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.EncodeTo(new ByteArrayBitOutputStream(), null, hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.DecodeFrom(null, new ByteArrayBitOutputStream(), hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.DecodeFrom(new ByteArrayBitInputStream(new byte[1]), null, hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.Encode(content, null); });
            Assert.Throws<ArgumentNullException>(delegate { dcz.Encode(content, null); });
            Assert.Throws<ArgumentNullException>(delegate { dcb.Decode(null, hint); });
            Assert.Throws<ArgumentNullException>(delegate { dcz.Decode(null, hint); });
            Assert.Throws<EndOfStreamException>(delegate { dcz.Decode(new byte[] { 0, 0 }, hint); });

            string available = DictionaryTransportSupport.AvailableDictionaryHeader(dictionary);
            Assert.False(DictionaryTransportSupport.MatchesAvailableDictionary("", dictionary));
            Assert.False(DictionaryTransportSupport.MatchesAvailableDictionary(":", dictionary));
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.MatchesAvailableDictionary("x", null); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.UseAsDictionaryHeader(null); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.UseAsDictionaryMatches(null, "/"); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.UseAsDictionaryMatches("match=\"/\"", null); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.DictionaryMatchRatio(null, dictionary); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.DictionaryMatchRatio(dictionary, null); });
        }

        [Fact]
        public void DictionaryTransportHeadersAndCoverageWork()
        {
            byte[] dictionary = Encoding.ASCII.GetBytes("abcdefghijklmnopqrstuvwxyz0123456789 shared dictionary content");
            string available = DictionaryTransportSupport.AvailableDictionaryHeader(dictionary);
            Assert.StartsWith(":", available);
            Assert.True(DictionaryTransportSupport.MatchesAvailableDictionary(available, dictionary));
            Assert.False(DictionaryTransportSupport.MatchesAvailableDictionary("not-a-header", dictionary));
            Assert.False(DictionaryTransportSupport.MatchesAvailableDictionary(":notbase64!:", dictionary));
            string useAs = DictionaryTransportSupport.UseAsDictionaryHeader("/app/*");
            Assert.Equal("match=\"/app/*\"", useAs);
            Assert.True(DictionaryTransportSupport.UseAsDictionaryMatches(useAs, "/app/data.bin"));
            Assert.False(DictionaryTransportSupport.UseAsDictionaryMatches(useAs, "/other/data.bin"));
            Assert.False(DictionaryTransportSupport.UseAsDictionaryMatches("no-match", "/app/data.bin"));
            Assert.True(DictionaryTransportSupport.UseAsDictionaryMatches("match=\"/exact\"", "/exact"));
            double ratio = DictionaryTransportSupport.DictionaryMatchRatio(dictionary, dictionary);
            Assert.Equal(1.0, ratio);
            Assert.Equal(0.0, DictionaryTransportSupport.DictionaryMatchRatio(new byte[1], dictionary));
            Assert.Equal(0.0, DictionaryTransportSupport.DictionaryMatchRatio(dictionary, new byte[1]));
            Assert.Throws<ArgumentException>(delegate { DictionaryTransportSupport.UseAsDictionaryHeader(""); });
            Assert.Throws<ArgumentException>(delegate { DictionaryTransportSupport.UseAsDictionaryHeader("a\"b"); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.AvailableDictionaryHeader(null); });
            Assert.Throws<ArgumentNullException>(delegate { DictionaryTransportSupport.MatchesAvailableDictionary(null, dictionary); });
        }
    }
}
