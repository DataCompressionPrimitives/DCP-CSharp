using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Iterator;
using Dcp.Primitives;
using Dcp.Symbols;
using Dcp.Utilities;
using Xunit;

namespace Dcp.Tests
{
    public sealed class RemainingUtilityTests
    {
        [Fact]
        public void NumericUtilMatchesRoundingDivisionAndBitConversionRules()
        {
            Assert.Equal(0.0, NumericUtil.JavaRound(double.NaN));
            Assert.Equal(1.0, NumericUtil.JavaRound(0.5));
            Assert.Equal(0.0, NumericUtil.JavaRound(-0.5));
            Assert.Equal(2.0, NumericUtil.JavaRound(1.5));
            Assert.Equal(-1.0, NumericUtil.JavaRound(-1.5));
            Assert.Equal(4503599627370496.0, NumericUtil.JavaRound(4503599627370496.0));

            Assert.Equal(3.0, NumericUtil.TruncDiv(7.0, 2.0));
            Assert.Equal(-3.0, NumericUtil.TruncDiv(-7.0, 2.0));
            Assert.Equal(-3.0, NumericUtil.TruncDiv(7.0, -2.0));
            Assert.Equal(3.0, NumericUtil.TruncDiv(-7.0, -2.0));
            Assert.Equal(1.0, NumericUtil.TruncMod(7.0, 2.0));
            Assert.Equal(-1.0, NumericUtil.TruncMod(-7.0, 2.0));
            Assert.Equal(1.0, NumericUtil.TruncMod(7.0, -2.0));
            Assert.Equal(-1.0, NumericUtil.TruncMod(-7.0, -2.0));
            Assert.Throws<DivideByZeroException>(delegate { NumericUtil.TruncDiv(1.0, 0.0); });

            Assert.True(NumericUtil.IsInteger(42.0));
            Assert.False(NumericUtil.IsInteger(42.5));
            Assert.False(NumericUtil.IsInteger(double.NaN));
            Assert.False(NumericUtil.IsInteger(double.PositiveInfinity));
            Assert.True(NumericUtil.IsSafeInteger(9007199254740991.0));
            Assert.False(NumericUtil.IsSafeInteger(9007199254740992.0));
            Assert.Equal(42.0, NumericUtil.AssertSafeInteger(42.0, "value"));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { NumericUtil.AssertSafeInteger(1.5, "value"); });

            Assert.Equal(-1, NumericUtil.ToInt32(4294967295.0));
            Assert.Equal(int.MinValue, NumericUtil.ToInt32(2147483648.0));
            Assert.Equal(0, NumericUtil.ToInt32(4294967296.0));
            Assert.Equal(0, NumericUtil.ToInt32(double.NaN));
            Assert.Equal(4294967295U, NumericUtil.ToUint32(-1.0));
            Assert.Equal(0U, NumericUtil.ToUint32(4294967296.0));
            Assert.Equal("000000ff", NumericUtil.Uint32Hex(255.0));
            Assert.Equal(1024.0, NumericUtil.Pow2(10.0));
            Assert.Equal(1000000.0, NumericUtil.SafeMultiply(1000.0, 1000.0));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { NumericUtil.SafeMultiply(1e10, 1e10); });
        }

        [Fact]
        public void Mix64UtilMatchesSplitMix64VectorAndWordHelpers()
        {
            LongBits gamma = Mix64Util.Gamma;
            Assert.Equal(0x9e3779b9U, gamma.Hi);
            Assert.Equal(0x7f4a7c15U, gamma.Lo);
            LongBits mixed = Mix64Util.Mix(0.0);
            Assert.Equal(0xe220a839U, mixed.Hi);
            Assert.Equal(0x7b1dcdafU, mixed.Lo);
            Assert.Equal(mixed, Mix64Util.Mix(new LongBits(0U, 0U)));
            Assert.Equal(mixed, Mix64Util.Mix(Mix64Util.LongFromSafeInteger(0.0)));

            Assert.Equal(0.0, Mix64Util.UnitDouble(new LongBits(0U, 0U)));
            Assert.True(Mix64Util.UnitDouble(new LongBits(0xffffffffU, 0xffffffffU)) < 1.0);
            Assert.True(Mix64Util.UnitDouble(new LongBits(0xffffffffU, 0xffffffffU)) >= 0.0);

            Assert.Equal(0, Mix64Util.BoundedInt(123.0, 1.0));
            Assert.Equal(4, Mix64Util.BoundedInt(123.0, 7.0));
            Assert.Equal(4L, Mix64Util.UnsignedRemainderLongBits(new LongBits(0U, 123U), 7.0));
            Assert.Equal(615L, Mix64Util.UnsignedRemainderLongBits(new LongBits(0xffffffffU, 0xffffffffU), 1000.0));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Mix64Util.BoundedInt(0.0, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Mix64Util.BoundedInt(0.0, -1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Mix64Util.BoundedInt(0.0, 1.5); });

            LongBits two = Mix64Util.LongFromSafeInteger(2.0);
            LongBits gammaTwice = Mix64Util.Add(gamma, gamma);
            Assert.Equal(gammaTwice, Mix64Util.Multiply(gamma, two));
            Assert.Equal(gamma, Mix64Util.Subtract(gammaTwice, gamma));
            Assert.Equal(new LongBits(0U, 0U), Mix64Util.Xor(gamma, gamma));
            Assert.Equal(new LongBits(0U, 0U), Mix64Util.And(gamma, new LongBits(0U, 0U)));
            Assert.Equal(gamma, Mix64Util.Or(gamma, new LongBits(0U, 0U)));
            Assert.Equal(new LongBits(0U, 0U), Mix64Util.Not(new LongBits(0xffffffffU, 0xffffffffU)));
            Assert.Equal(64, Mix64Util.NumberOfLeadingZeros(new LongBits(0U, 0U)));
            Assert.Equal(63, Mix64Util.NumberOfLeadingZeros(new LongBits(0U, 1U)));
            Assert.Equal(0, Mix64Util.NumberOfLeadingZeros(new LongBits(0x80000000U, 0U)));

            LongBits negativeOne = Mix64Util.LongFromSafeInteger(-1.0);
            Assert.Equal(0xffffffffU, negativeOne.Hi);
            Assert.Equal(0xffffffffU, negativeOne.Lo);
            Assert.Equal(-12345.0, Mix64Util.LongBitsToNumber(Mix64Util.LongFromSafeInteger(-12345.0)));
            Assert.Equal(Mix64Util.LongFromSafeInteger(5.0), Mix64Util.ToLongBits(5.0));
            Assert.Equal(new LongBits(0U, 1U), Mix64Util.ShiftRightUnsigned(Mix64Util.ShiftLeft(new LongBits(0U, 1U), 40), 40));
            Assert.Equal(new LongBits(1U, 2U), Mix64Util.LongBitsFromWords(1U, 2U));
            Assert.Throws<ArgumentException>(delegate { Mix64Util.ToLongBits((LongBits?)null); });
        }

        [Fact]
        public void InterleavingSlurmAndZigZagIteratorsProduceExpectedSequences()
        {
            int[] first = new int[] { 1, 2, 3 };
            int[] second = new int[] { 4, 5, 6, 7 };
            Assert.Equal(new int[] { 1, 4, 2, 5, 3, 6, 7 }, Drain(new InterleavingIterator<int>(1, first, second)));
            Assert.Equal(new int[] { 1, 2, 8, 9, 3, 10 }, Drain(new InterleavingIterator<int>(2, first, new int[] { 8, 9, 10 })));
            Assert.Equal(new int[] { 1, 2, 3 }, Drain(new InterleavingIterator<int>(2, first, new int[0])));
            Assert.Equal(
                new int[] { 1, 2, 8, 9, 3, 10 },
                Drain(new InterleavingIterator<int>(2, (object)new object[] { first, new int[] { 8, 9, 10 } })));

            InterleavingIterator<int> empty = new InterleavingIterator<int>(1, (object)new int[0]);
            Assert.False(empty.HasNext());
            Assert.Throws<InvalidOperationException>(delegate { empty.Next(); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new InterleavingIterator<int>(0, first); });
            Assert.Throws<ArgumentNullException>(delegate { new InterleavingIterator<int>(1, (object)null); });

            IterableSlurm iterable = new IterableSlurm(3);
            Assert.Equal(new int[] { 0, 0, 1, 1, 2, 2 }, Drain(new InterleavingIterator<int>(1, iterable, iterable)));

            int[] slurm = Drain(new SlurmIterator(10));
            Assert.Equal(10, slurm.Length);
            Assert.Equal(10, new HashSet<int>(slurm).Count);
            Assert.Equal(new int[] { 0, 3, 6, 9, 2, 5, 8, 1, 4, 7 }, Drain(new SlurmIterator(10, 3)));
            Assert.Empty(Drain(new SlurmIterator(0)));
            Assert.False(new SlurmIterator(0).HasNext());
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new SlurmIterator(-1); });
            Assert.Throws<ArgumentException>(delegate { new SlurmIterator(6, 0); });
            Assert.Throws<ArgumentException>(delegate { new SlurmIterator(6, 2); });
            Assert.Throws<InvalidOperationException>(delegate { new SlurmIterator(0).Next(); });

            Assert.Equal(new long[] { 0, -1, 1, -2, 2, -3, 3, -4 }, Drain(new ZigZagIterator(8)));
            Assert.False(new ZigZagIterator(0).HasNext());
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new ZigZagIterator(-1); });
            Assert.Throws<InvalidOperationException>(delegate { new ZigZagIterator(0).Next(); });
            ZigZagIterator unbounded = new ZigZagIterator();
            Assert.True(unbounded.HasNext());
            Assert.Equal(0L, unbounded.Next());
            Assert.Equal(-1L, unbounded.Next());
        }

        [Fact]
        public void LatentHyperpriorAndLaplaceModelMatchGoldenVectors()
        {
            double[] scales = new double[] { 1.0, 0.5, 12.75, 3.25, 1000.0 };
            string[] golden = new string[]
            {
                "3ff0000000000000",
                "3fe0000000000000",
                "4029800000000000",
                "400a000000000000",
                "408f400000000000"
            };
            for (int index = 0; index < scales.Length; index++)
            {
                LatentHyperprior hyperprior = new LatentHyperprior(scales[index]);
                Assert.Equal(scales[index], hyperprior.Scale());
                ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
                hyperprior.WriteTo(output);
                byte[] bytes = output.ToByteArray();
                Assert.Equal(golden[index], ToHex(bytes));
                LatentHyperprior read = new LatentHyperprior(1.0).ReadFrom(new ByteArrayBitInputStream(bytes));
                Assert.Equal(scales[index], read.Scale());
            }

            double[] badScales = new double[] { 0.0, -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity };
            for (int index = 0; index < badScales.Length; index++)
            {
                double scale = badScales[index];
                Assert.Throws<ArgumentOutOfRangeException>(delegate { new LatentHyperprior(scale); });
            }

            Assert.Throws<EndOfStreamException>(delegate
            {
                new LatentHyperprior(1.0).ReadFrom(new ByteArrayBitInputStream(new byte[0]));
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                new LatentHyperprior(1.0).ReadFrom(new ByteArrayBitInputStream(new byte[8]));
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                new LatentHyperprior(1.0).ReadFrom(new ByteArrayBitInputStream(FromHex("bff0000000000000")));
            });

            LaplaceLatentEntropyModel model = new LaplaceLatentEntropyModel(8, 2.5);
            Assert.Equal(8, model.AlphabetSize());
            double[] expected = new double[]
            {
                1.0,
                0.6703200460356393,
                0.44932896411722156,
                0.30119421191220214,
                0.20189651799465538,
                0.1353352832366127,
                0.09071795328941251,
                0.06081006262521797
            };
            for (int symbol = 0; symbol < expected.Length; symbol++)
            {
                Assert.True(Math.Abs(model.Probability(symbol) - expected[symbol]) < 1e-15);
            }

            Assert.Equal(0.0, model.Probability(-1));
            Assert.Equal(0.0, model.Probability(8));
            Assert.Equal(0.0, model.Probability(100));
            LaplaceLatentEntropyModel fromHyperprior = new LaplaceLatentEntropyModel(8, new LatentHyperprior(2.5));
            Assert.Equal(model.Probability(3), fromHyperprior.Probability(3));
            Assert.Equal(0.0, new LaplaceLatentEntropyModel(4, 1e-9).Probability(3));

            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(0, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(-1, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(4, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(4, -1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(4, double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new LaplaceLatentEntropyModel(4, double.PositiveInfinity); });
            Assert.Throws<ArgumentNullException>(delegate { new LaplaceLatentEntropyModel(4, (LatentHyperprior)null); });
        }

        [Fact]
        public void LatentResidualCodecMatchesGoldenWireVectorsAndRoundTrips()
        {
            double[] latents = new double[] { 1.25, -0.5, 3.0, 2.25, 4.75, 0.0 };
            double[] predictions = new double[] { 1.0, 0.0, 2.5, 2.0, 4.0, 0.25 };
            double stepSize = 0.25;
            int[] quantized = LatentResidualCodec.QuantizeResiduals(latents, predictions, stepSize);
            Assert.Equal(new int[] { 1, -2, 2, 1, 3, -1 }, quantized);
            Assert.Equal(new int[] { 1, 0, -1 }, LatentResidualCodec.QuantizeResiduals(
                new double[] { 0.125, -0.125, -0.375 },
                new double[] { 0.0, 0.0, 0.0 },
                0.25));
            Assert.Equal(latents, LatentResidualCodec.Reconstruct(quantized, predictions, stepSize));

            LatentHyperprior hyperprior = new LatentHyperprior(2.5);
            ByteArrayBitOutputStream hyperOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteTo(hyperOutput, latents, predictions, stepSize, hyperprior);
            byte[] hyperBytes = hyperOutput.ToByteArray();
            Assert.Equal("3fd00000000000004004000000000000000000069c589800000000", ToHex(hyperBytes));
            Assert.Equal(latents, LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(hyperBytes), predictions));

            LaplaceLatentEntropyModel model16 = new LaplaceLatentEntropyModel(16, 3.0);
            ByteArrayBitOutputStream modelOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteTo(modelOutput, latents, predictions, stepSize, (LatentEntropyModel)model16);
            byte[] modelBytes = modelOutput.ToByteArray();
            Assert.Equal("3fd00000000000000000000698060000000000", ToHex(modelBytes));
            Assert.Equal(latents, LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(modelBytes), predictions, model16));

            int[] residuals = new int[] { -3, 0, 1, -1, 5, -7, 2, -2, 7, 0 };
            ByteArrayBitOutputStream residualOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteResiduals(residualOutput, residuals, model16);
            byte[] residualBytes = residualOutput.ToByteArray();
            Assert.Equal("0000000ad2d93d8ee78000000000", ToHex(residualBytes));
            Assert.Equal(residuals, LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(residualBytes), model16));

            ConstantLatentModel customModel = new ConstantLatentModel(3, 0.5, 0.25);
            ByteArrayBitOutputStream customOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteResiduals(customOutput, new int[] { 0, -1, 1, 0, -1 }, customModel);
            byte[] customBytes = customOutput.ToByteArray();
            Assert.Equal("000000055a4000000000", ToHex(customBytes));
            Assert.Equal(
                new int[] { 0, -1, 1, 0, -1 },
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(customBytes), customModel));

            ByteArrayBitOutputStream emptyOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteResiduals(emptyOutput, new int[0], customModel);
            Assert.Equal("000000004000000000", ToHex(emptyOutput.ToByteArray()));
            Assert.Empty(LatentResidualCodec.ReadResiduals(
                new ByteArrayBitInputStream(emptyOutput.ToByteArray()),
                customModel));

            ConstantLatentModel zeroModel = new ConstantLatentModel(1, 0.0, 0.0);
            ByteArrayBitOutputStream singleOutput = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteResiduals(singleOutput, new int[] { 0, 0, 0 }, zeroModel);
            Assert.Equal(
                new int[] { 0, 0, 0 },
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(singleOutput.ToByteArray()), zeroModel));
        }

        [Fact]
        public void LatentResidualCodecValidatesArgumentsAndMalformedStreams()
        {
            double[] predictions = new double[] { 1.0, 2.0 };
            double[] latents = new double[] { 1.25, 2.5 };
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            LaplaceLatentEntropyModel model = new LaplaceLatentEntropyModel(8, 2.0);
            LatentHyperprior hyperprior = new LatentHyperprior(2.0);

            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.QuantizeResiduals(null, predictions, 1.0); });
            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.QuantizeResiduals(latents, null, 1.0); });
            Assert.Throws<ArgumentException>(delegate { LatentResidualCodec.QuantizeResiduals(latents, new double[] { 1.0 }, 1.0); });
            double[] badSteps = new double[] { 0.0, -1.0, double.PositiveInfinity, double.NaN };
            for (int index = 0; index < badSteps.Length; index++)
            {
                double badStep = badSteps[index];
                Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.QuantizeResiduals(latents, predictions, badStep); });
                Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.Reconstruct(new int[] { 1, 2 }, predictions, badStep); });
            }

            Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.QuantizeResiduals(new double[] { double.NaN }, new double[] { 0.0 }, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.QuantizeResiduals(new double[] { double.PositiveInfinity }, new double[] { 0.0 }, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.QuantizeResiduals(new double[] { 1e12 }, new double[] { 0.0 }, 1e-4); });
            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.Reconstruct((int[])null, predictions, 1.0); });
            Assert.Throws<ArgumentException>(delegate { LatentResidualCodec.Reconstruct(new int[] { 1 }, predictions, 1.0); });

            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.WriteTo(output, latents, predictions, 1.0, (LatentHyperprior)null); });
            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.WriteTo(output, latents, predictions, 1.0, (LatentEntropyModel)null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { LatentResidualCodec.WriteTo(output, latents, predictions, 0.0, hyperprior); });
            Assert.Throws<ArgumentException>(delegate { LatentResidualCodec.WriteTo(output, latents, new double[] { 1.0 }, 1.0, (LatentEntropyModel)model); });
            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.WriteResiduals(output, null, model); });
            Assert.Throws<ArgumentNullException>(delegate { LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, null); });

            Assert.Throws<EndOfStreamException>(delegate
            {
                LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(new byte[0]), predictions);
            });
            Assert.Throws<ArgumentNullException>(delegate
            {
                LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(new byte[0]), (double[])null);
            });
            Assert.Throws<ArgumentNullException>(delegate
            {
                LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(new byte[0]), predictions, null);
            });

            ByteArrayBitOutputStream encoded = new ByteArrayBitOutputStream();
            LatentResidualCodec.WriteTo(encoded, latents, predictions, 1.0, hyperprior);
            byte[] encodedBytes = encoded.ToByteArray();
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(encodedBytes), new double[] { 1.0 });
            });
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.ReadFrom(new ByteArrayBitInputStream(encodedBytes), new double[] { 1.0, 2.0, 3.0 });
            });

            Assert.Throws<EndOfStreamException>(delegate
            {
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(new byte[0]), model);
            });
            Assert.Throws<EndOfStreamException>(delegate
            {
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(FromHex("00000001")), model);
            });
            Assert.Throws<ArgumentNullException>(delegate
            {
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(new byte[4]), null);
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                LatentResidualCodec.ReadResiduals(new ByteArrayBitInputStream(FromHex("ffffffff")), model);
            });
            Assert.Empty(LatentResidualCodec.ReadResiduals(
                new ByteArrayBitInputStream(FromHex("00000000")),
                model));

            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(0, 1.0, 1.0));
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(70000, 1.0, 1.0));
            });
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(2, -0.1, -0.1));
            });
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(2, double.NaN, double.NaN));
            });
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(2, double.PositiveInfinity, double.PositiveInfinity));
            });
            Assert.Throws<ArgumentException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 0 }, new ConstantLatentModel(2, 1e20, 1e20));
            });

            ConstantLatentModel alphabet3 = new ConstantLatentModel(3, 0.25, 0.25);
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { 2 }, alphabet3);
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                LatentResidualCodec.WriteResiduals(output, new int[] { int.MaxValue }, alphabet3);
            });
        }

        [Fact]
        public void SeekableChunkCodecEncodesRandomAccessAndStreamsChunks()
        {
            SeekableChunkCodec codec = new SeekableChunkCodec(new HuffmanCodec());
            byte[] payload = new byte[100];
            for (int index = 0; index < payload.Length; index++)
            {
                payload[index] = (byte)((index * 37) & 0xff);
            }

            byte[] encoded = codec.Encode(payload, 32);
            Assert.Equal(4, codec.ChunkCount(encoded));
            Assert.Equal(100L, codec.TotalLength(encoded));
            Assert.Equal(32, codec.ChunkSize(encoded));
            Assert.Equal(payload, codec.Decode(encoded));
            Assert.Equal(32, codec.DecodeChunk(encoded, 0).Length);
            Assert.Equal(payload, codec.DecodeChunks(encoded));
            Assert.True(codec.EncodeChunks(payload, 32).Length > 0);

            SeekableChunkHint hint = new SeekableChunkHint(payload.Length, 32);
            Assert.Equal(100L, hint.TotalLength());
            Assert.Equal(32, hint.ChunkSize());
            Assert.True(hint.Equals(new SeekableChunkHint(payload.Length, 32)));
            Assert.Equal(hint.GetHashCode(), new SeekableChunkHint(payload.Length, 32).GetHashCode());
            Assert.Contains("SeekableChunk", hint.ToString());
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new SeekableChunkHint(-1L, 1); });

            ByteArrayBitOutputStream streamOut = new ByteArrayBitOutputStream();
            codec.EncodeTo(streamOut, new ByteArrayBitInputStream(payload), hint);
            ByteArrayBitOutputStream streamDecoded = new ByteArrayBitOutputStream();
            codec.DecodeFrom(new ByteArrayBitInputStream(streamOut.ToByteArray()), streamDecoded, hint);
            Assert.Equal(payload, streamDecoded.ToByteArray());
            Assert.Throws<ArgumentException>(delegate
            {
                codec.DecodeFrom(new ByteArrayBitInputStream(streamOut.ToByteArray()), streamDecoded, new SeekableChunkHint(99L, 32));
            });

            ImmediateChunkExecutor executor = new ImmediateChunkExecutor();
            byte[] executorEncoded = codec.EncodeWithExecutor(payload, 32, executor);
            Assert.Equal(4, executor.Submitted);
            Assert.Equal(payload, codec.DecodeWithExecutor(executorEncoded, executor));
            Assert.Equal(8, executor.Submitted);
            ChunkTaskFunction function = delegate (Func<object> task) { return task(); };
            Assert.Equal(payload, codec.DecodeWithExecutor(codec.EncodeWithExecutor(payload, 32, function), function));

            Assert.Throws<ArgumentOutOfRangeException>(delegate { codec.Encode(payload, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { codec.DecodeChunk(encoded, 4); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { codec.DecodeChunk(encoded, -1); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Encode(null, 32); });
            Assert.Throws<ArgumentNullException>(delegate { codec.Decode(null); });

            byte[] badMagic = new byte[] { 0, 0, 0, 0, 1, 0, 0, 0, 32, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(badMagic); });
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(new byte[4]); });
            byte[] truncated = new byte[encoded.Length - 1];
            Buffer.BlockCopy(encoded, 0, truncated, 0, truncated.Length);
            Assert.Throws<InvalidDataException>(delegate { codec.Decode(truncated); });
        }

        [Fact]
        public void SymbolSequenceCodecRoundTripsAndMatchesWireVector()
        {
            Func<int, TestSymbol> factory = delegate (int key) { return new TestSymbol(key); };
            SymbolSequenceCodec<TestSymbol> codec = new SymbolSequenceCodec<TestSymbol>(factory);
            TestSymbol[] sequence = new TestSymbol[]
            {
                new TestSymbol(0), new TestSymbol(1), new TestSymbol(0), new TestSymbol(2),
                new TestSymbol(1), new TestSymbol(0), new TestSymbol(3), new TestSymbol(3)
            };
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            codec.WriteTo(output, sequence);
            TestSymbol[] decoded = codec.ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(sequence.Length, decoded.Length);
            for (int index = 0; index < sequence.Length; index++)
            {
                Assert.Equal(sequence[index].IndexValue, decoded[index].IndexValue);
            }

            ByteArrayBitOutputStream emptyOutput = new ByteArrayBitOutputStream();
            codec.WriteTo(emptyOutput, new TestSymbol[0]);
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, emptyOutput.ToByteArray());
            Assert.Empty(codec.ReadFrom(new ByteArrayBitInputStream(new byte[] { 0, 0, 0, 0 })));

            ByteArrayBitOutputStream vectorOutput = new ByteArrayBitOutputStream();
            codec.WriteTo(vectorOutput, new TestSymbol[] { new TestSymbol(0), new TestSymbol(0), new TestSymbol(1) });
            byte[] vectorBytes = vectorOutput.ToByteArray();
            Assert.Equal(
                new byte[] { 0, 0, 0, 3, 0, 0, 0, 2, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 1, 0x20 },
                vectorBytes);
            TestSymbol[] vectorDecoded = codec.ReadFrom(new ByteArrayBitInputStream(vectorBytes));
            Assert.Equal(new int[] { 0, 0, 1 }, new int[] { vectorDecoded[0].IndexValue, vectorDecoded[1].IndexValue, vectorDecoded[2].IndexValue });

            Assert.Throws<ArgumentNullException>(delegate { new SymbolSequenceCodec<TestSymbol>(null); });
            Assert.Throws<ArgumentNullException>(delegate { new SymbolSequenceCodec<TestSymbol>(factory, null); });
            Assert.Throws<ArgumentNullException>(delegate { codec.WriteTo(output, null); });
            Assert.Throws<ArgumentException>(delegate { codec.WriteTo(output, new TestSymbol[] { null }); });
            Assert.Throws<ArgumentNullException>(delegate { codec.WriteTo(null, new TestSymbol[0]); });
            Assert.Throws<ArgumentNullException>(delegate { codec.ReadFrom(null); });

            SymbolSequenceCodec<TestSymbol> nullFactory = new SymbolSequenceCodec<TestSymbol>(delegate (int key) { return null; });
            Assert.Throws<InvalidDataException>(delegate
            {
                nullFactory.ReadFrom(new ByteArrayBitInputStream(vectorBytes));
            });

            ByteArrayBitOutputStream badAlphabet = new ByteArrayBitOutputStream();
            new UnsignedInteger(1UL, 32).WriteTo(badAlphabet);
            new UnsignedInteger(0UL, 32).WriteTo(badAlphabet);
            Assert.Throws<InvalidDataException>(delegate
            {
                codec.ReadFrom(new ByteArrayBitInputStream(badAlphabet.ToByteArray()));
            });
        }

        private sealed class TestSymbol : Symbol
        {
            public TestSymbol(int index)
                : base(index)
            {
            }

            public override Symbol ReadFrom(IBitInputStream input)
            {
                return new TestSymbol(IndexValue);
            }

            public override void WriteTo(IBitOutputStream output)
            {
            }
        }

        private sealed class IterableSlurm : IterableLike<int>
        {
            private readonly int size;

            public IterableSlurm(int size)
            {
                this.size = size;
            }

            public IteratorLike<int> Iterator()
            {
                return new SlurmIterator(size);
            }
        }

        private sealed class ConstantLatentModel : LatentEntropyModel
        {
            private readonly int alphabetSize;
            private readonly double firstProbability;
            private readonly double restProbability;

            public ConstantLatentModel(int alphabetSize, double firstProbability, double restProbability)
            {
                this.alphabetSize = alphabetSize;
                this.firstProbability = firstProbability;
                this.restProbability = restProbability;
            }

            public int AlphabetSize()
            {
                return alphabetSize;
            }

            public double Probability(int symbol)
            {
                return symbol == 0 ? firstProbability : restProbability;
            }
        }

        private sealed class ImmediateChunkExecutor : IChunkTaskExecutor
        {
            public int Submitted;

            public object Submit<T>(Func<T> task)
            {
                Submitted++;
                return new ChunkTaskHandle<T>(task);
            }
        }

        private static U[] Drain<U>(IteratorLike<U> iterator)
        {
            List<U> values = new List<U>();
            while (iterator.HasNext())
            {
                values.Add(iterator.Next());
            }

            return values.ToArray();
        }

        private static byte[] FromHex(string hex)
        {
            byte[] bytes = new byte[hex.Length / 2];
            for (int index = 0; index < bytes.Length; index++)
            {
                bytes[index] = byte.Parse(hex.Substring(index * 2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
            }

            return bytes;
        }

        private static string ToHex(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
