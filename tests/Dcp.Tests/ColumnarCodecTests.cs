using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;
using Xunit;
using Int64 = Dcp.Codecs.Int64;

namespace Dcp.Tests
{
    public sealed class ColumnarCodecTests
    {
        private sealed class UniformDistribution : ITokenDistribution
        {
            private readonly double[] probabilities;

            public UniformDistribution(double[] probabilities)
            {
                this.probabilities = probabilities;
            }

            public double Probability(int position, int token)
            {
                return probabilities[token];
            }
        }

        private sealed class PositionDistribution : ITokenDistribution
        {
            private readonly double[][] table;

            public PositionDistribution(double[][] table)
            {
                this.table = table;
            }

            public double Probability(int position, int token)
            {
                return table[position][token];
            }
        }

        private sealed class DelegateDistribution : ITokenDistribution
        {
            private readonly Func<int, int, double> probability;

            public DelegateDistribution(Func<int, int, double> probability)
            {
                this.probability = probability;
            }

            public double Probability(int position, int token)
            {
                return probability(position, token);
            }
        }

        private static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }

        [Fact]
        public void Int64HelpersPreserveRawBitsAndZigZag()
        {
            LongBits one = Int64.DoubleToRawWords(1.5);
            Assert.Equal(1.5, Int64.DoubleFromRawWords(one.Hi, one.Lo));
            Assert.True(Int64.DoubleBitsEqual(0.0, 0.0));
            Assert.False(Int64.DoubleBitsEqual(0.0, -0.0));
            Assert.True(Int64.DoubleBitsEqual(double.NaN, double.NaN));

            uint rawFloat = Int64.FloatToRaw32(-12.25f);
            Assert.Equal(-12.25f, Int64.FloatFromRaw32(rawFloat));
            Assert.Equal(rawFloat, Int64.FloatToRaw32(Int64.NormalizeFloat(-12.25f)));

            LongBits negativeOne = Int64.LongFromSafeInteger(-1.0);
            Assert.Equal(0xffffffffU, negativeOne.Hi);
            Assert.Equal(0xffffffffU, negativeOne.Lo);
            Assert.Equal(-12345.0, Int64.LongBitsToNumber(Int64.LongFromSafeInteger(-12345.0)));
            LongBits large = Int64.IntegerDoubleToLongBits(Math.Pow(2.0, 60.0));
            Assert.True(large.Hi != 0U || large.Lo != 0U);
            Assert.Equal(Math.Pow(2.0, 60.0), Int64.LongBitsToNumber(large));

            LongBits[] patterns = new LongBits[]
            {
                new LongBits(0U, 0U),
                Int64.LongFromSafeInteger(123456.0),
                Int64.LongFromSafeInteger(-1.0),
                new LongBits(0x80000000U, 0U),
                new LongBits(0xffffffffU, 0xffffffffU)
            };
            for (int index = 0; index < patterns.Length; index++)
            {
                LongBits encoded = Int64.ZigzagEncodeLongBits(patterns[index]);
                Assert.Equal(patterns[index], Int64.ZigzagDecodeLongBits(encoded));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            LongBits bits = new LongBits(0x12345678U, 0x9abcdef0U);
            Int64.WriteLongBits(output, bits);
            Int64.WriteUint32Bits(output, 0xdeadbeefU);
            ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Equal(bits, Int64.ReadLongBits(input));
            Assert.Equal(0xdeadbeefU, Int64.ReadUint32Bits(input));
            Assert.Throws<ArgumentNullException>(delegate { Int64.WriteLongBits(null, bits); });
            Assert.Throws<ArgumentNullException>(delegate { Int64.ReadLongBits(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Int64.LongFromSafeInteger(1.5); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Int64.LongFromSafeInteger(double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Int64.IntegerDoubleToLongBits(double.PositiveInfinity); });
        }

        [Fact]
        public void AlpCodecRoundTripsDoublesAndFloatsIncludingRawBitFallback()
        {
            double[] doubles = new double[]
            {
                12.34, 56.78, -0.0, 100.0, double.NaN, double.PositiveInfinity,
                double.NegativeInfinity, 0.0001, 123456.789, 1e-9
            };
            ByteArrayBitOutputStream doubleOutput = new ByteArrayBitOutputStream();
            AlpCodec.WriteDoubles(doubleOutput, doubles);
            double[] decodedDoubles = AlpCodec.ReadDoubles(new ByteArrayBitInputStream(doubleOutput.ToByteArray()));
            Assert.Equal(doubles.Length, decodedDoubles.Length);
            for (int index = 0; index < doubles.Length; index++)
            {
                Assert.Equal(Int64.DoubleToRawWords(doubles[index]), Int64.DoubleToRawWords(decodedDoubles[index]));
            }

            ByteArrayBitOutputStream emptyDoubleOutput = new ByteArrayBitOutputStream();
            AlpCodec.WriteDoubles(emptyDoubleOutput, new double[0]);
            Assert.Empty(AlpCodec.ReadDoubles(new ByteArrayBitInputStream(emptyDoubleOutput.ToByteArray())));

            float[] floats = new float[]
            {
                1.25f, -3.5f, -0.0f, 0.0f, 100000.0f, float.NaN,
                float.NegativeInfinity, 0.1f, 3.14159f
            };
            ByteArrayBitOutputStream floatOutput = new ByteArrayBitOutputStream();
            AlpCodec.WriteFloats(floatOutput, floats);
            float[] decodedFloats = AlpCodec.ReadFloats(new ByteArrayBitInputStream(floatOutput.ToByteArray()));
            Assert.Equal(floats.Length, decodedFloats.Length);
            for (int index = 0; index < floats.Length; index++)
            {
                Assert.Equal(Int64.FloatToRaw32(floats[index]), Int64.FloatToRaw32(decodedFloats[index]));
            }

            ByteArrayBitOutputStream emptyFloatOutput = new ByteArrayBitOutputStream();
            AlpCodec.WriteFloats(emptyFloatOutput, new float[0]);
            Assert.Empty(AlpCodec.ReadFloats(new ByteArrayBitInputStream(emptyFloatOutput.ToByteArray())));

            ByteArrayBitOutputStream badExponent = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badExponent, 0UL, 32);
            BitUtil.WriteUnsigned(badExponent, 19UL, 8);
            Assert.Throws<InvalidDataException>(delegate
            {
                AlpCodec.ReadDoubles(new ByteArrayBitInputStream(badExponent.ToByteArray()));
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                AlpCodec.ReadFloats(new ByteArrayBitInputStream(badExponent.ToByteArray()));
            });

            ByteArrayBitOutputStream badCount = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badCount, 0xffffffffUL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                AlpCodec.ReadDoubles(new ByteArrayBitInputStream(badCount.ToByteArray()));
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                AlpCodec.ReadFloats(new ByteArrayBitInputStream(badCount.ToByteArray()));
            });

            Assert.Throws<ArgumentNullException>(delegate { AlpCodec.WriteDoubles(null, doubles); });
            Assert.Throws<ArgumentNullException>(delegate { AlpCodec.WriteDoubles(new ByteArrayBitOutputStream(), null); });
            Assert.Throws<ArgumentNullException>(delegate { AlpCodec.WriteFloats(null, floats); });
            Assert.Throws<ArgumentNullException>(delegate { AlpCodec.ReadDoubles(null); });
            Assert.Throws<ArgumentNullException>(delegate { AlpCodec.ReadFloats(null); });
        }

        [Fact]
        public void FrameOfReferenceRoundTripsIntsLongsAndBlocks()
        {
            int[] ints = new int[] { 0, 1, 2, 100, 65535, -5, int.MinValue, int.MaxValue };
            ByteArrayBitOutputStream intOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteInts(intOutput, ints, 2);
            Assert.Equal(ints, FrameOfReference.ReadInts(new ByteArrayBitInputStream(intOutput.ToByteArray())));

            byte[] sorted = new byte[256];
            for (int index = 0; index < sorted.Length; index++)
            {
                sorted[index] = (byte)index;
            }

            int[] sortedInts = new int[sorted.Length];
            for (int index = 0; index < sorted.Length; index++)
            {
                sortedInts[index] = sorted[index];
            }

            ByteArrayBitOutputStream sortedOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteInts(sortedOutput, sortedInts, 128);
            Assert.Equal(sortedInts, FrameOfReference.ReadInts(new ByteArrayBitInputStream(sortedOutput.ToByteArray())));

            ByteArrayBitOutputStream emptyIntOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteInts(emptyIntOutput, new int[0], 4);
            Assert.Empty(FrameOfReference.ReadInts(new ByteArrayBitInputStream(emptyIntOutput.ToByteArray())));

            long[] longs = new long[] { 1000L, 1001L, 1001L, 1002L, 1005L, 1010L, 1000000L, 1000005L };
            ByteArrayBitOutputStream longOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteLongs(longOutput, longs, 4);
            Assert.Equal(longs, FrameOfReference.ReadLongs(new ByteArrayBitInputStream(longOutput.ToByteArray())));

            long[] negative = new long[] { -50L, -49L, -48L, -10L, 0L, 20L };
            ByteArrayBitOutputStream negativeOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteLongs(negativeOutput, negative, 0);
            Assert.Equal(negative, FrameOfReference.ReadLongs(new ByteArrayBitInputStream(negativeOutput.ToByteArray())));

            ByteArrayBitOutputStream emptyLongOutput = new ByteArrayBitOutputStream();
            FrameOfReference.WriteLongs(emptyLongOutput, new long[0], 0);
            Assert.Empty(FrameOfReference.ReadLongs(new ByteArrayBitInputStream(emptyLongOutput.ToByteArray())));

            ByteArrayBitOutputStream badHeader = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badHeader, 0xffffffffUL, 32);
            BitUtil.WriteUnsigned(badHeader, 0UL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                FrameOfReference.ReadInts(new ByteArrayBitInputStream(badHeader.ToByteArray()));
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                FrameOfReference.ReadLongs(new ByteArrayBitInputStream(badHeader.ToByteArray()));
            });

            ByteArrayBitOutputStream badWidth = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badWidth, 1UL, 32);
            BitUtil.WriteUnsigned(badWidth, 0UL, 32);
            BitUtil.WriteUnsigned(badWidth, 0UL, 32);
            BitUtil.WriteUnsigned(badWidth, 33UL, 8);
            Assert.Throws<InvalidDataException>(delegate
            {
                FrameOfReference.ReadInts(new ByteArrayBitInputStream(badWidth.ToByteArray()));
            });

            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                FrameOfReference.WriteLongs(
                    new ByteArrayBitOutputStream(),
                    new long[] { long.MaxValue, long.MinValue },
                    0);
            });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.WriteInts(null, ints, 2); });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.WriteInts(new ByteArrayBitOutputStream(), null, 2); });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.WriteLongs(null, longs, 2); });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.WriteLongs(new ByteArrayBitOutputStream(), null, 2); });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.ReadInts(null); });
            Assert.Throws<ArgumentNullException>(delegate { FrameOfReference.ReadLongs(null); });
        }

        [Fact]
        public void ByteStreamSplitRoundTripsRawFloatAndDoubleBits()
        {
            float[] floats = new float[] { 0.0f, -0.0f, 1.5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity, -12.25f };
            ByteArrayBitOutputStream floatOutput = new ByteArrayBitOutputStream();
            ByteStreamSplit.WriteFloats(floatOutput, floats);
            float[] decodedFloats = ByteStreamSplit.ReadFloats(new ByteArrayBitInputStream(floatOutput.ToByteArray()));
            Assert.Equal(floats.Length, decodedFloats.Length);
            for (int index = 0; index < floats.Length; index++)
            {
                Assert.Equal(Int64.FloatToRaw32(floats[index]), Int64.FloatToRaw32(decodedFloats[index]));
            }

            double[] doubles = new double[] { 0.0, -0.0, Math.PI, double.NaN, double.NaN, double.NegativeInfinity, 42.125 };
            ByteArrayBitOutputStream doubleOutput = new ByteArrayBitOutputStream();
            ByteStreamSplit.WriteDoubles(doubleOutput, doubles);
            double[] decodedDoubles = ByteStreamSplit.ReadDoubles(new ByteArrayBitInputStream(doubleOutput.ToByteArray()));
            Assert.Equal(doubles.Length, decodedDoubles.Length);
            for (int index = 0; index < doubles.Length; index++)
            {
                Assert.Equal(Int64.DoubleToRawWords(doubles[index]), Int64.DoubleToRawWords(decodedDoubles[index]));
            }

            ByteArrayBitOutputStream emptyFloats = new ByteArrayBitOutputStream();
            ByteStreamSplit.WriteFloats(emptyFloats, new float[0]);
            Assert.Empty(ByteStreamSplit.ReadFloats(new ByteArrayBitInputStream(emptyFloats.ToByteArray())));
            ByteArrayBitOutputStream emptyDoubles = new ByteArrayBitOutputStream();
            ByteStreamSplit.WriteDoubles(emptyDoubles, new double[0]);
            Assert.Empty(ByteStreamSplit.ReadDoubles(new ByteArrayBitInputStream(emptyDoubles.ToByteArray())));

            ByteArrayBitOutputStream badCount = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badCount, 0xffffffffUL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                ByteStreamSplit.ReadFloats(new ByteArrayBitInputStream(badCount.ToByteArray()));
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                ByteStreamSplit.ReadDoubles(new ByteArrayBitInputStream(badCount.ToByteArray()));
            });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.WriteFloats(null, floats); });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.WriteFloats(new ByteArrayBitOutputStream(), null); });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.WriteDoubles(null, doubles); });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.WriteDoubles(new ByteArrayBitOutputStream(), null); });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.ReadFloats(null); });
            Assert.Throws<ArgumentNullException>(delegate { ByteStreamSplit.ReadDoubles(null); });
        }

        [Fact]
        public void FsstCodecRoundTripsCompressesAndRejectsMalformedSymbols()
        {
            FsstCodec codec = new FsstCodec();
            Assert.True(codec.IsBufferingCodec);
            byte[][] samples = new byte[][]
            {
                new byte[0],
                Encoding.ASCII.GetBytes("a"),
                Encoding.ASCII.GetBytes("abcabcabc"),
                Encoding.ASCII.GetBytes("banana banana")
            };
            for (int index = 0; index < samples.Length; index++)
            {
                byte[] encoded = codec.Encode(samples[index]);
                Assert.Equal(samples[index], codec.Decode(encoded, samples[index].Length));
            }

            string text = "Data compression primitives: dictionary, columnar and shared dictionary codecs. ";
            StringBuilder builder = new StringBuilder();
            for (int index = 0; index < 16; index++)
            {
                builder.Append(text);
            }

            byte[] input = Encoding.ASCII.GetBytes(builder.ToString());
            byte[] compressed = codec.Encode(input);
            Assert.True(compressed.Length < input.Length);
            Assert.Equal(input, codec.Decode(compressed, input.Length));

            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 1, 5, 1, 2, 3, 4, 5 }, 1L); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 0, 61 }, 1L); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[] { 1, 2, 97, 98, 0 }, 1L); });
            Assert.Throws<ArgumentException>(delegate { codec.Encode(input, -1L); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { codec.Encode(input, (long)int.MaxValue + 1L); });
            Assert.Throws<ArgumentException>(delegate { codec.Decode(compressed, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null, 1L); });
            Assert.Throws<ArgumentNullException>(delegate { codec.EncodeTo(null, new ByteArrayBitInputStream(input), input.Length); });
            Assert.Throws<ArgumentNullException>(delegate { codec.DecodeFrom(null, new ByteArrayBitOutputStream(), input.Length); });
        }

        [Fact]
        public void RoaringBitmapOperationsPromotionSerializationAndErrors()
        {
            RoaringBitmap bitmap = new RoaringBitmap();
            Assert.True(bitmap.IsEmpty());
            Assert.Equal(0, bitmap.Cardinality());
            bitmap.Add(0);
            bitmap.Add(65535);
            bitmap.Add(65536);
            bitmap.Add(-1);
            bitmap.Add(65535);
            Assert.Equal(4, bitmap.Cardinality());
            Assert.True(bitmap.Contains(0));
            Assert.True(bitmap.Contains(65535));
            Assert.True(bitmap.Contains(65536));
            Assert.True(bitmap.Contains(-1));
            Assert.False(bitmap.Contains(1));
            Assert.Equal(new int[] { 0, 65535, 65536, -1 }, bitmap.ToArray());
            Assert.True(bitmap.Remove(65535));
            Assert.False(bitmap.Remove(65535));
            Assert.Equal(3, bitmap.Cardinality());
            bitmap.Clear();
            Assert.True(bitmap.IsEmpty());

            RoaringBitmap promoted = new RoaringBitmap();
            for (int value = 0; value < 5000; value++)
            {
                promoted.Add(value);
            }

            Assert.Equal(5000, promoted.Cardinality());
            Assert.True(promoted.Contains(4999));
            ByteArrayBitOutputStream promotedOutput = new ByteArrayBitOutputStream();
            promoted.WriteTo(promotedOutput);
            RoaringBitmap promotedDecoded = new RoaringBitmap().ReadFrom(
                new ByteArrayBitInputStream(promotedOutput.ToByteArray()));
            Assert.True(promoted.Equals(promotedDecoded));
            Assert.Equal(5000, promotedDecoded.Cardinality());
            for (int value = 0; value < 4900; value++)
            {
                Assert.True(promoted.Remove(value));
            }

            Assert.Equal(100, promoted.Cardinality());
            int[] remaining = promoted.ToArray();
            Assert.Equal(4900, remaining[0]);
            Assert.Equal(4999, remaining[99]);
            ByteArrayBitOutputStream demotedOutput = new ByteArrayBitOutputStream();
            promoted.WriteTo(demotedOutput);
            Assert.True(promoted.Equals(new RoaringBitmap().ReadFrom(
                new ByteArrayBitInputStream(demotedOutput.ToByteArray()))));

            RoaringBitmap boundaries = new RoaringBitmap();
            int[] values = new int[]
            {
                0, 1, 65535, 65536, 65537, 0x10000, 0x12345678,
                int.MinValue, int.MaxValue, -1
            };
            for (int index = 0; index < values.Length; index++)
            {
                boundaries.Add(values[index]);
            }

            ByteArrayBitOutputStream boundaryOutput = new ByteArrayBitOutputStream();
            boundaries.WriteTo(boundaryOutput);
            RoaringBitmap boundaryDecoded = new RoaringBitmap().ReadFrom(
                new ByteArrayBitInputStream(boundaryOutput.ToByteArray()));
            Assert.True(boundaries.Equals(boundaryDecoded));
            Assert.Equal(boundaries.ToArray(), boundaryDecoded.ToArray());

            RoaringBitmap first = new RoaringBitmap();
            RoaringBitmap second = new RoaringBitmap();
            for (int value = 0; value < 100; value++)
            {
                first.Add(value);
            }

            for (int value = 50; value < 150; value++)
            {
                second.Add(value);
            }

            RoaringBitmap union = CopyOf(first);
            union.Or(second);
            Assert.Equal(150, union.Cardinality());
            Assert.True(union.Contains(0));
            Assert.True(union.Contains(149));
            RoaringBitmap intersection = CopyOf(first);
            intersection.And(second);
            Assert.Equal(50, intersection.Cardinality());
            Assert.True(intersection.Contains(50));
            Assert.True(intersection.Contains(99));
            Assert.False(intersection.Contains(100));
            RoaringBitmap difference = CopyOf(first);
            difference.Xor(second);
            Assert.Equal(100, difference.Cardinality());
            Assert.True(difference.Contains(0));
            Assert.True(difference.Contains(149));
            Assert.False(difference.Contains(75));

            RoaringBitmap largeFirst = new RoaringBitmap();
            RoaringBitmap largeSecond = new RoaringBitmap();
            for (int value = 0; value < 6000; value++)
            {
                largeFirst.Add(value);
            }

            for (int value = 3000; value < 9000; value++)
            {
                largeSecond.Add(value);
            }

            largeFirst.And(largeSecond);
            Assert.Equal(3000, largeFirst.Cardinality());
            Assert.True(largeFirst.Contains(3000));
            Assert.True(largeFirst.Contains(5999));
            Assert.False(largeFirst.Contains(2999));
            Assert.False(largeFirst.Contains(6000));

            RoaringBitmap iteratorBitmap = new RoaringBitmap();
            iteratorBitmap.Add(1);
            iteratorBitmap.Add(66000);
            RoaringBitmapIterator iterator = iteratorBitmap.Iterator();
            int[] seen = new int[] { 1, 66000 };
            int seenIndex = 0;
            while (iterator.HasNext())
            {
                Assert.Equal(seen[seenIndex], iterator.Next());
                seenIndex++;
            }

            Assert.Equal(seen.Length, seenIndex);
            Assert.True(iteratorBitmap.Equals(iteratorBitmap));
            Assert.False(iteratorBitmap.Equals(null));
            Assert.False(iteratorBitmap.Equals("bitmap"));
            RoaringBitmap same = new RoaringBitmap();
            same.Add(66000);
            same.Add(1);
            Assert.True(iteratorBitmap.Equals(same));
            same.Remove(1);
            Assert.False(iteratorBitmap.Equals(same));

            ByteArrayBitOutputStream tooManyContainers = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(tooManyContainers, 65537UL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                new RoaringBitmap().ReadFrom(new ByteArrayBitInputStream(tooManyContainers.ToByteArray()));
            });

            ByteArrayBitOutputStream badArrayCardinality = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badArrayCardinality, 1UL, 32);
            BitUtil.WriteUnsigned(badArrayCardinality, 0UL, 16);
            badArrayCardinality.WriteBit(Bit.False);
            BitUtil.WriteUnsigned(badArrayCardinality, 4097UL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                new RoaringBitmap().ReadFrom(new ByteArrayBitInputStream(badArrayCardinality.ToByteArray()));
            });

            ByteArrayBitOutputStream badBitmapCardinality = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badBitmapCardinality, 1UL, 32);
            BitUtil.WriteUnsigned(badBitmapCardinality, 0UL, 16);
            badBitmapCardinality.WriteBit(Bit.True);
            BitUtil.WriteUnsigned(badBitmapCardinality, 65537UL, 32);
            Assert.Throws<InvalidDataException>(delegate
            {
                new RoaringBitmap().ReadFrom(new ByteArrayBitInputStream(badBitmapCardinality.ToByteArray()));
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                new RoaringBitmap().ReadFrom(new ByteArrayBitInputStream(new byte[] { 0, 0, 0, 1, 0, 0, 0, 0 }));
            });
            Assert.Throws<ArgumentNullException>(delegate { bitmap.WriteTo(null); });
            Assert.Throws<ArgumentNullException>(delegate { bitmap.ReadFrom(null); });
            Assert.Throws<ArgumentNullException>(delegate { bitmap.Or(null); });
            Assert.Throws<ArgumentNullException>(delegate { bitmap.And(null); });
            Assert.Throws<ArgumentNullException>(delegate { bitmap.Xor(null); });
        }

        [Fact]
        public void TokenArithmeticCodecMatchesWireVectorsAndRoundTrips()
        {
            TokenArithmeticCodec codec = new TokenArithmeticCodec();
            byte[] tokens = new byte[] { 0, 1, 2, 3, 3, 3, 2, 0, 1, 3, 3, 0 };
            TokenArithmeticHint uniformHint = new TokenArithmeticHint(
                tokens.Length,
                4,
                new UniformDistribution(new double[] { 0.25, 0.25, 0.25, 0.25 }));
            TokenArithmeticHint skewedHint = new TokenArithmeticHint(
                tokens.Length,
                4,
                new UniformDistribution(new double[] { 0.05, 0.05, 0.2, 0.7 }));
            byte[] uniformEncoded = codec.Encode(tokens, uniformHint);
            Assert.Equal("1bf87c4000000000", ToHex(uniformEncoded));
            Assert.Equal(tokens, codec.Decode(uniformEncoded, uniformHint));
            byte[] skewedEncoded = codec.Encode(tokens, skewedHint);
            Assert.Equal("00cb4b9400000000", ToHex(skewedEncoded));
            Assert.Equal(tokens, codec.Decode(skewedEncoded, skewedHint));

            TokenArithmeticHint emptyHint = new TokenArithmeticHint(
                0,
                4,
                new DelegateDistribution(delegate { return 0.25; }));
            Assert.Empty(codec.Encode(new byte[0], emptyHint));
            Assert.Empty(codec.Decode(new byte[0], emptyHint));

            byte[] adaptiveTokens = new byte[] { 2, 0, 1, 2 };
            TokenArithmeticHint adaptiveHint = new TokenArithmeticHint(
                adaptiveTokens.Length,
                3,
                new PositionDistribution(new double[][]
                {
                    new double[] { 0, 0, 1 },
                    new double[] { 0.8, 0.2, 0 },
                    new double[] { 0.1, 0.9, 0 },
                    new double[] { 0, 0, 1 }
                }));
            Assert.Equal(adaptiveTokens, codec.Decode(codec.Encode(adaptiveTokens, adaptiveHint), adaptiveHint));

            TokenArithmeticHint singleHint = new TokenArithmeticHint(
                4,
                1,
                new DelegateDistribution(delegate { return 1.0; }));
            byte[] singleEncoded = codec.Encode(new byte[] { 0, 0, 0, 0 }, singleHint);
            Assert.Equal("4000000000", ToHex(singleEncoded));
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, codec.Decode(singleEncoded, singleHint));

            byte[] longTokens = new byte[64];
            double[][] longTable = new double[64][];
            for (int index = 0; index < longTokens.Length; index++)
            {
                longTokens[index] = (byte)((index * 5 + 1) % 3);
                longTable[index] = new double[] { 0.2, 0.3, 0.5 };
            }

            TokenArithmeticHint longHint = new TokenArithmeticHint(
                longTokens.Length,
                3,
                new PositionDistribution(longTable));
            Assert.Equal(longTokens, codec.Decode(codec.Encode(longTokens, longHint), longHint));

            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                new TokenArithmeticHint(-1, 4, new DelegateDistribution(delegate { return 1.0; }));
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                new TokenArithmeticHint(1, 0, new DelegateDistribution(delegate { return 1.0; }));
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                new TokenArithmeticHint(1, 257, new DelegateDistribution(delegate { return 1.0; }));
            });
            Assert.Throws<ArgumentNullException>(delegate { new TokenArithmeticHint(1, 4, null); });

            TokenArithmeticHint zeroHint = new TokenArithmeticHint(
                2,
                2,
                new DelegateDistribution(delegate { return 0.0; }));
            Assert.Throws<ArgumentException>(delegate
            {
                codec.Encode(new byte[] { 0, 1 }, zeroHint);
            });
            TokenArithmeticHint zeroTokenHint = new TokenArithmeticHint(
                2,
                2,
                new DelegateDistribution(delegate (int position, int token) { return token == 0 ? 1.0 : 0.0; }));
            Assert.Throws<InvalidDataException>(delegate
            {
                codec.Encode(new byte[] { 0, 1 }, zeroTokenHint);
            });
            TokenArithmeticHint nanHint = new TokenArithmeticHint(
                2,
                2,
                new DelegateDistribution(delegate (int position, int token)
                {
                    return token == 0 ? (position == 0 ? double.NaN : 1.0) : 0.0;
                }));
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                codec.Encode(new byte[] { 0, 1 }, nanHint);
            });
            TokenArithmeticHint negativeHint = new TokenArithmeticHint(
                2,
                2,
                new DelegateDistribution(delegate (int position, int token)
                {
                    return token == 0 ? -1.0 : 1.0;
                }));
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                codec.Encode(new byte[] { 0, 1 }, negativeHint);
            });
            Assert.Throws<InvalidDataException>(delegate { codec.Encode(new byte[] { 4 }, uniformHint); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(tokens, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(uniformEncoded, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.EncodeTo(null, new ByteArrayBitInputStream(tokens), uniformHint); });
            Assert.Throws<ArgumentNullException>(delegate { codec.DecodeFrom(new ByteArrayBitInputStream(uniformEncoded), null, uniformHint); });
            Assert.Throws<ArgumentNullException>(delegate { codec.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(tokens), null); });
        }

        private static RoaringBitmap CopyOf(RoaringBitmap source)
        {
            RoaringBitmap copy = new RoaringBitmap();
            int[] values = source.ToArray();
            for (int index = 0; index < values.Length; index++)
            {
                copy.Add(values[index]);
            }

            return copy;
        }
    }
}
