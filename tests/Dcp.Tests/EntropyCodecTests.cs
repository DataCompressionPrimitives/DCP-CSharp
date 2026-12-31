using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.Entropy;
using Dcp.IO;
using Xunit;

namespace Dcp.Tests
{
    public sealed class EntropyCodecTests
    {
        [Fact]
        public void AdaptiveFrequencyModelTracksAndRescales()
        {
            AdaptiveFrequencyModel model = new AdaptiveFrequencyModel();
            Assert.Equal(256, model.Total);
            Assert.Equal(1, model.Frequency(65));
            Assert.Equal(65, model.Cumulative(65));
            Assert.Equal(65, model.SymbolForValue(65));
            model.Update(65);
            Assert.Equal(257, model.Total);
            Assert.Equal(2, model.Frequency(65));
            Assert.Equal(67, model.Cumulative(66));
            for (int index = 0; index < 40000; index++)
            {
                model.Update(index % 256);
            }

            Assert.True(model.Total < 32768);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { model.Frequency(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { model.SymbolForValue(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { model.SymbolForValue(model.Total); });
        }

        [Fact]
        public void AnsFrequencyTableNormalizesAndComputesCumulative()
        {
            int[] counts = new int[256];
            counts[65] = 3;
            counts[66] = 1;
            int[] frequencies = AnsFrequencyTable.Normalize(counts, 4);
            Assert.Equal(4096, frequencies[65] + frequencies[66]);
            Assert.True(frequencies[65] > frequencies[66]);
            int[] cumulative = AnsFrequencyTable.Cumulative(frequencies);
            Assert.Equal(0, cumulative[65]);
            Assert.Equal(frequencies[65], cumulative[66]);

            int[] single = new int[256];
            single[7] = 10;
            Assert.Equal(4096, AnsFrequencyTable.Normalize(single, 10)[7]);
            Assert.Throws<ArgumentNullException>(delegate { AnsFrequencyTable.Normalize(null, 1); });
            Assert.Throws<ArgumentException>(delegate { AnsFrequencyTable.Normalize(new int[10], 1); });
            Assert.Throws<ArgumentException>(delegate { AnsFrequencyTable.Normalize(new int[256], 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { AnsFrequencyTable.Normalize(single, 0); });
            Assert.Throws<ArgumentNullException>(delegate { AnsFrequencyTable.Cumulative(null); });
            Assert.Throws<ArgumentException>(delegate { AnsFrequencyTable.Cumulative(new int[10]); });
        }

        [Fact]
        public void ArithmeticCodecRoundTripsAndRejectsBadHints()
        {
            ArithmeticCodec codec = new ArithmeticCodec();
            byte[] data = Encoding.UTF8.GetBytes("arithmetic coding arithmetic coding arithmetic coding arithmetic coding");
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
        public void RangeCodecRoundTripsAndRejectsBadHints()
        {
            RangeCodec codec = new RangeCodec();
            byte[] data = new byte[1000];
            for (int index = 0; index < data.Length; index++)
            {
                data[index] = (byte)((index * 13) % 19);
            }

            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void AnsAndInterleavedAnsCodecsRoundTrip()
        {
            AnsCodec single = new AnsCodec();
            Assert.True(single.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("ans ans ans asymmetric numeral systems interleaved lanes");
            byte[] singleEncoded = single.Encode(data);
            Assert.Equal(data, single.Decode(singleEncoded, data.Length));
            Assert.Empty(single.Encode(new byte[0]));
            Assert.Empty(single.Decode(new byte[0], 0L));
            Assert.Throws<InvalidDataException>(delegate { single.Decode(new byte[] { 0, 0 }, 1L); });

            for (int lanes = 1; lanes <= 4; lanes++)
            {
                InterleavedAnsCodec codec = new InterleavedAnsCodec(lanes);
                Assert.Equal(lanes, codec.Lanes);
                byte[] encoded = codec.Encode(data);
                Assert.Equal(data, codec.Decode(encoded, data.Length));
                Assert.Empty(codec.Decode(codec.Encode(new byte[0]), 0L));
            }

            Assert.Throws<ArgumentOutOfRangeException>(delegate { new InterleavedAnsCodec(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new InterleavedAnsCodec(9); });
            Assert.Throws<ArgumentException>(delegate { single.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { single.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { single.Decode(null, 1L); });
        }

        [Fact]
        public void TansCodecRoundTripsBothSpreadModes()
        {
            byte[] data = Encoding.UTF8.GetBytes("tabled asymmetric numeral systems tabled asymmetric numeral systems lanes");
            foreach (TansSpreadMode mode in new TansSpreadMode[] { TansSpreadMode.Fast, TansSpreadMode.Contiguous })
            {
                TansCodec codec = new TansCodec(mode);
                Assert.Equal(mode, codec.SpreadMode);
                Assert.True(codec.IsBufferingCodec);
                byte[] encoded = codec.Encode(data);
                Assert.Equal(data, codec.Decode(encoded, data.Length));
                Assert.Empty(codec.Encode(new byte[0]));
                Assert.Empty(codec.Decode(new byte[0], 0L));
            }

            TansCodec fast = new TansCodec();
            Assert.Throws<ArgumentException>(delegate { fast.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { fast.Decode(fast.Encode(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { fast.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { fast.Decode(null, 1L); });
            Assert.Throws<InvalidDataException>(delegate { fast.Decode(new byte[] { 0, 0 }, 1L); });
        }

        [Fact]
        public void TunstallCodecRoundTripsAndValidatesWidth()
        {
            TunstallCodec codec = new TunstallCodec(8);
            Assert.True(codec.IsBufferingCodec);
            byte[] data = Encoding.UTF8.GetBytes("tunstall tunstall tunstall phrases phrases phrases");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new TunstallCodec(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new TunstallCodec(17); });
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }

        [Fact]
        public void ContextCodecsRoundTrip()
        {
            byte[] data = Encoding.UTF8.GetBytes("context adaptive coding context adaptive coding context adaptive coding");
            NgramCodec ngram = new NgramCodec(3);
            Assert.Equal(3, ngram.Order);
            Assert.Equal(data, ngram.Decode(ngram.Encode(data), data.Length));
            Assert.Empty(ngram.Decode(ngram.Encode(new byte[0]), 0L));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new NgramCodec(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new NgramCodec(7); });
            Assert.Throws<ArgumentException>(delegate { ngram.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { ngram.Encode(null); });

            AcbCodec acb = new AcbCodec();
            Assert.Equal(data, acb.Decode(acb.Encode(data), data.Length));
            Assert.Empty(acb.Encode(new byte[0]));
            Assert.Empty(acb.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { acb.Decode(acb.Encode(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { acb.Encode(null); });

            CabacCodec cabac = new CabacCodec();
            Assert.Equal(data, cabac.Decode(cabac.Encode(data), data.Length));
            Assert.Empty(cabac.Encode(new byte[0]));
            Assert.Throws<ArgumentException>(delegate { cabac.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { cabac.Decode(null, 1L); });

            DmcCodec dmc = new DmcCodec();
            Assert.Equal(data, dmc.Decode(dmc.Encode(data), data.Length));
            Assert.Empty(dmc.Encode(new byte[0]));
            Assert.Throws<ArgumentException>(delegate { dmc.Decode(dmc.Encode(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { dmc.Encode(null); });

            PpmCodec ppm = new PpmCodec();
            Assert.Equal(data, ppm.Decode(ppm.Encode(data), data.Length));
            Assert.Empty(ppm.Decode(ppm.Encode(new byte[0]), 0L));
            Assert.Throws<ArgumentException>(delegate { ppm.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { ppm.Decode(null, 1L); });

            CtwCodec ctw = new CtwCodec(6);
            Assert.Equal(6, ctw.Depth);
            Assert.Equal(data, ctw.Decode(ctw.Encode(data), data.Length));
            Assert.Empty(ctw.Encode(new byte[0]));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new CtwCodec(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new CtwCodec(13); });
            Assert.Throws<ArgumentException>(delegate { ctw.Decode(ctw.Encode(data), null); });
            Assert.Throws<ArgumentNullException>(delegate { ctw.Encode(null); });
        }

        [Fact]
        public void AdaptiveHuffmanCodecRoundTripsShortData()
        {
            AdaptiveHuffmanCodec codec = new AdaptiveHuffmanCodec();
            byte[] data = Encoding.UTF8.GetBytes("adaptive huffman adaptive huffman");
            byte[] encoded = codec.Encode(data);
            Assert.Equal(data, codec.Decode(encoded, data.Length));
            Assert.Empty(codec.Encode(new byte[0]));
            Assert.Empty(codec.Decode(new byte[0], 0L));
            Assert.Throws<ArgumentException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(data), null); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(encoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
        }
    }
}
