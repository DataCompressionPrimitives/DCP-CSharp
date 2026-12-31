using System;
using System.IO;
using Dcp;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Lossy;
using Xunit;

namespace Dcp.Tests
{
    public sealed class LossyCodecTests
    {
        private static byte[] Encode(Action<IBitOutputStream> writer)
        {
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            writer(output);
            output.FlushBits();
            return output.ToByteArray();
        }

        private static T Decode<T>(Func<IBitInputStream, T> reader, byte[] encoded)
        {
            return reader(new ByteArrayBitInputStream(encoded));
        }

        private static void AssertClose(double expected, double actual, double tolerance)
        {
            Assert.True(
                Math.Abs(expected - actual) <= tolerance,
                "Expected " + expected + " but got " + actual + " (tolerance " + tolerance + ")");
        }

        private static void AssertClose(double[] expected, double[] actual, double tolerance)
        {
            Assert.Equal(expected.Length, actual.Length);
            for (int index = 0; index < expected.Length; index++)
            {
                AssertClose(expected[index], actual[index], tolerance);
            }
        }

        [Fact]
        public void LossySupportMatchesSplitMix64AndNumericHelpers()
        {
            Assert.Equal(0x9e3779b9U, LossySupport.Gamma.Hi);
            Assert.Equal(0x7f4a7c15U, LossySupport.Gamma.Lo);
            LongBits mixed = LossySupport.Mix(new LongBits(0U, 0U));
            Assert.Equal(0xe220a839U, mixed.Hi);
            Assert.Equal(0x7b1dcdafU, mixed.Lo);
            Assert.Equal(4, LossySupport.BoundedInt(new LongBits(0U, 123U), 7));
            Assert.Equal(615, LossySupport.UnsignedRemainderLongBits(new LongBits(0xffffffffU, 0xffffffffU), 1000));
            Assert.Equal(64, LossySupport.NumberOfLeadingZerosLongBits(new LongBits(0U, 0U)));
            Assert.Equal(63, LossySupport.NumberOfLeadingZerosLongBits(new LongBits(0U, 1U)));
            Assert.Equal(0, LossySupport.NumberOfLeadingZerosLongBits(new LongBits(0x80000000U, 0U)));
            Assert.Equal(31, LossySupport.CountLeadingZeros32(1));
            Assert.Equal(32, LossySupport.CountLeadingZeros32(0));
            Assert.Equal(2.0, LossySupport.JavaRound(1.5));
            Assert.Equal(-1.0, LossySupport.JavaRound(-1.5));
            Assert.Equal(0.25, LossySupport.NormalizeFloat(0.25));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { LossySupport.BoundedInt(new LongBits(0U, 1U), 0); });
        }

        [Fact]
        public void BandingDifferentialAndDimensionalSamplerRoundTrip()
        {
            double[] values = new double[] { 0.1, 1.2, 2.4 };
            byte[] bandedBytes = Encode(delegate (IBitOutputStream output) { BandingTransformer.WriteTo(output, values, 1.0); });
            double[] banded = Decode(BandingTransformer.ReadFrom, bandedBytes);
            AssertClose(values, banded, 0.5);
            double[] emptyBanded = Decode(
                BandingTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { BandingTransformer.WriteTo(output, new double[0], 1.0); }));
            Assert.Empty(emptyBanded);
            Assert.Throws<ArgumentNullException>(delegate { BandingTransformer.WriteTo(new ByteArrayBitOutputStream(), null, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BandingTransformer.WriteTo(new ByteArrayBitOutputStream(), values, 0.0); });

            double[] signal = new double[] { 1.5, 2.0, 10.0, 9.5, 100.0 };
            double[] deltas = DifferentialTransformer.Transform(signal);
            Assert.Equal(1.5, deltas[0]);
            Assert.Equal(0.5, deltas[1]);
            Assert.Equal(-0.5, deltas[3]);
            AssertClose(signal, DifferentialTransformer.Inverse(deltas), 1e-12);
            double[] decodedSignal = Decode(
                DifferentialTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { DifferentialTransformer.WriteTo(output, signal); }));
            AssertClose(signal, decodedSignal, 1e-12);
            Assert.Throws<ArgumentNullException>(delegate { DifferentialTransformer.Transform(null); });

            double[][] points = new double[][]
            {
                new double[] { 1, 2, 3 },
                new double[] { 4, 5, 6 },
                new double[] { 7, 8, 9 }
            };
            int[] dimensions = new int[] { 0, 2 };
            double[][] sampled = DimensionalSampler.Sample(points, dimensions);
            AssertClose(new double[] { 1, 3 }, sampled[0], 0.0);
            AssertClose(new double[] { 7, 9 }, sampled[2], 0.0);
            byte[] sampledBytes = Encode(delegate (IBitOutputStream output) { DimensionalSampler.WriteTo(output, points, dimensions); });
            double[][] decodedSamples = Decode(DimensionalSampler.ReadFrom, sampledBytes);
            AssertClose(new double[] { 4, 6 }, decodedSamples[1], 0.0);
            Assert.Equal(dimensions, Decode(DimensionalSampler.ReadDimensions, sampledBytes));
            AssertClose(new double[] { 1, 3, 4, 6, 7, 9 }, DimensionalSampler.Flatten(sampled), 0.0);
            Assert.Empty(DimensionalSampler.Flatten(new double[0][]));
            Assert.Throws<ArgumentNullException>(delegate { DimensionalSampler.Sample(null, dimensions); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { DimensionalSampler.Sample(points, new int[] { 4 }); });
        }

        [Fact]
        public void DynamicExponentialFractalAndPeriodicTransformersRoundTrip()
        {
            double[] dynamicValues = new double[] { -10, -1, 0, 5, 10 };
            double[] decodedDynamic = Decode(
                DynamicRangeTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { DynamicRangeTransformer.WriteTo(output, dynamicValues, 8); }));
            AssertClose(dynamicValues, decodedDynamic, (20.0 / 255.0) + 0.01);
            double[] constant = Decode(
                DynamicRangeTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { DynamicRangeTransformer.WriteTo(output, new double[] { 3.5, 3.5 }, 4); }));
            Assert.Equal(new double[] { 3.5, 3.5 }, constant);
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                DynamicRangeTransformer.WriteTo(new ByteArrayBitOutputStream(), dynamicValues, 0);
            });
            Assert.Throws<ArgumentException>(delegate
            {
                DynamicRangeTransformer.WriteTo(new ByteArrayBitOutputStream(), new double[] { double.NaN }, 8);
            });

            double[] expValues = new double[] { 0.001, 0.01, 0.1, 1.0, 10.0, 100.0, 1000.0 };
            double[] decodedExp = Decode(
                ExponentialRangeTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { ExponentialRangeTransformer.WriteTo(output, expValues, 12); }));
            for (int index = 0; index < expValues.Length; index++)
            {
                double relativeError = Math.Abs(decodedExp[index] - expValues[index]) / expValues[index];
                Assert.True(relativeError < 0.02, "Relative error too large: " + relativeError);
            }

            Assert.Throws<ArgumentException>(delegate
            {
                ExponentialRangeTransformer.WriteTo(new ByteArrayBitOutputStream(), new double[] { 0.0 }, 8);
            });

            double[] linear = new double[11];
            for (int index = 0; index < linear.Length; index++)
            {
                linear[index] = index * 2.0;
            }

            double[] decodedFractal = Decode(
                FractalTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { FractalTransformer.WriteTo(output, linear, 2); }));
            Assert.Equal(linear, decodedFractal);
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                FractalTransformer.WriteTo(new ByteArrayBitOutputStream(), linear, 0);
            });

            double[] periodic = new double[12];
            double[] pattern = new double[] { 1, 2, 3 };
            for (int index = 0; index < periodic.Length; index++)
            {
                periodic[index] = pattern[index % 3];
            }

            double[] reconstructed = Decode(
                PeriodicWaveTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { PeriodicWaveTransformer.WriteTo(output, periodic, 3); }));
            Assert.Equal(periodic, reconstructed);
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                PeriodicWaveTransformer.WriteTo(new ByteArrayBitOutputStream(), periodic, 65537);
            });
        }

        [Fact]
        public void RegressionPolynomialAndScalarQuantizerKnownValues()
        {
            Assert.Equal(new double[] { 5.0, 0.0 }, RegressionTransformer.FitLinear(new double[] { 5.0 }));
            double[] linear = new double[20];
            double[] quadratic = new double[20];
            for (int index = 0; index < 20; index++)
            {
                linear[index] = 3.0 + (2.0 * index);
                quadratic[index] = 1.0 + (2.0 * index) + (0.5 * index * index);
            }

            double[] decodedLinear = Decode(
                PolynomialEquationQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { PolynomialEquationQuantizer.WriteTo(output, linear, 1); }));
            AssertClose(linear, decodedLinear, 1e-6);
            double[] decodedQuadratic = Decode(
                PolynomialEquationQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { PolynomialEquationQuantizer.WriteTo(output, quadratic, 2); }));
            AssertClose(quadratic, decodedQuadratic, 1e-5);
            double[] decodedRegression = Decode(
                RegressionTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { RegressionTransformer.WriteTo(output, linear); }));
            AssertClose(linear, decodedRegression, 1e-6);
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                PolynomialEquationQuantizer.WriteTo(new ByteArrayBitOutputStream(), linear, 9);
            });

            Assert.Equal(2, ScalarQuantizer.Quantize(1.2, 0.5));
            Assert.Equal(-2, ScalarQuantizer.Quantize(-1.2, 0.5));
            Assert.Equal(1.0, ScalarQuantizer.Dequantize(2, 0.5));
            Assert.Equal(new int[] { -2, 1, 5 }, ScalarQuantizer.Quantize(new double[] { -1.2, 0.3, 2.7 }, 0.5));
            AssertClose(new double[] { -1.0, 0.5, 2.5 }, ScalarQuantizer.Dequantize(new double[] { -2, 1, 5 }, 0.5), 0.0);
            double[] scalarValues = new double[] { -1.2, 0.3, 2.7 };
            double[] decodedScalar = Decode(
                ScalarQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { ScalarQuantizer.WriteTo(output, scalarValues, 0.5); }));
            AssertClose(scalarValues, decodedScalar, 0.25 + 1e-9);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { ScalarQuantizer.Quantize(double.NaN, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { ScalarQuantizer.Quantize(new double[] { 1.0 }, 0.0); });
            Assert.Throws<ArgumentNullException>(delegate { ScalarQuantizer.Quantize((double[])null, 1.0); });
            Assert.Throws<ArgumentNullException>(delegate { ScalarQuantizer.Dequantize((double[])null, 1.0); });
        }

        [Fact]
        public void ClusteringAndVectorQuantizerRoundTripAndValidate()
        {
            double[] values = new double[] { 0, 0.5, 1.0, 100, 100.5, 101 };
            double[] decoded = Decode(
                ClusteringTransformer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { ClusteringTransformer.WriteTo(output, values, 2, 10); }));
            Assert.Equal(values.Length, decoded.Length);
            for (int index = 0; index < 3; index++)
            {
                AssertClose(0.5, decoded[index], 1.0);
            }

            for (int index = 3; index < 6; index++)
            {
                AssertClose(100.5, decoded[index], 1.0);
            }

            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                ClusteringTransformer.WriteTo(new ByteArrayBitOutputStream(), values, 0, 1);
            });

            double[][] vectors = new double[][]
            {
                new double[] { 0, 0 },
                new double[] { 1, 0 },
                new double[] { 10, 10 },
                new double[] { 11, 10 }
            };
            double[][] decodedVectors = Decode(
                VectorQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { VectorQuantizer.WriteTo(output, vectors, 2, 10); }));
            Assert.Equal(4, decodedVectors.Length);
            for (int row = 0; row < vectors.Length; row++)
            {
                double dx = decodedVectors[row][0] - vectors[row][0];
                double dy = decodedVectors[row][1] - vectors[row][1];
                Assert.True(Math.Sqrt((dx * dx) + (dy * dy)) < 2.0);
            }

            double[][] single = Decode(
                VectorQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output)
                {
                    VectorQuantizer.WriteTo(output, new double[][] { new double[] { 1, 2 }, new double[] { 3, 4 } }, 1, 0);
                }));
            Assert.Equal(new double[] { 1, 2 }, single[0]);
            Assert.Equal(new double[] { 1, 2 }, single[1]);
            Assert.Empty(Decode(
                VectorQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { VectorQuantizer.WriteTo(output, new double[0][], 2, 1); })));
            Assert.Throws<ArgumentOutOfRangeException>(delegate
            {
                VectorQuantizer.WriteTo(new ByteArrayBitOutputStream(), new double[][] { new double[] { 1 } }, 257, 1);
            });
        }

        [Fact]
        public void EigenvalueSamplerApproximatesLineAndRoundTrips()
        {
            double[][] data = new double[][]
            {
                new double[] { 0, 0 },
                new double[] { 1, 2 },
                new double[] { 2, 4 },
                new double[] { 3, 6 },
                new double[] { 4, 8 }
            };
            double[][] sampled = EigenvalueSampler.Sample(data, 1);
            for (int row = 0; row < data.Length; row++)
            {
                AssertClose(data[row][0], sampled[row][0], 1e-5);
                AssertClose(data[row][1], sampled[row][1], 1e-5);
            }

            double[][] decoded = Decode(
                EigenvalueSampler.ReadFrom,
                Encode(delegate (IBitOutputStream output) { EigenvalueSampler.WriteTo(output, data, 2); }));
            for (int row = 0; row < data.Length; row++)
            {
                AssertClose(data[row][0], decoded[row][0], 1e-5);
                AssertClose(data[row][1], decoded[row][1], 1e-5);
            }

            Assert.Empty(EigenvalueSampler.Sample(new double[0][], 3));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { EigenvalueSampler.Sample(data, 3); });
            Assert.Throws<ArgumentException>(delegate { EigenvalueSampler.Sample(new double[][] { new double[0] }, 0); });
        }

        [Fact]
        public void BloomFilterAndHyperLogLogRoundTrip()
        {
            BloomFilterQuantizer filter = new BloomFilterQuantizer(2048, 5);
            for (long value = 0; value < 100; value++)
            {
                filter.Add(value);
            }

            for (long value = 0; value < 100; value++)
            {
                Assert.True(filter.MightContain(value));
            }

            int falsePositives = 0;
            for (long value = 1000; value < 2000; value++)
            {
                if (filter.MightContain(value))
                {
                    falsePositives++;
                }
            }

            Assert.True(falsePositives < 50, "Too many false positives: " + falsePositives);
            BloomFilterQuantizer decoded = Decode(
                BloomFilterQuantizer.ReadFrom,
                Encode(delegate (IBitOutputStream output) { filter.WriteTo(output); }));
            for (long value = 0; value < 100; value++)
            {
                Assert.True(decoded.MightContain(value));
            }

            byte[] originalBits = filter.Bits();
            byte originalByte = originalBits[0];
            originalBits[0] = 255;
            Assert.Equal(originalByte, filter.Bits()[0]);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BloomFilterQuantizer(0, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BloomFilterQuantizer(8, 0); });

            HyperLogLog sketch = new HyperLogLog(12);
            for (long value = 0; value < 5000; value++)
            {
                sketch.Add(value);
            }

            double estimate = sketch.Estimate();
            Assert.True(estimate > 4000 && estimate < 6000, "Estimate out of range: " + estimate);
            HyperLogLog hllDecoded = Decode(
                HyperLogLog.ReadFrom,
                Encode(delegate (IBitOutputStream output) { sketch.WriteTo(output); }));
            AssertClose(estimate, hllDecoded.Estimate(), 0.5);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new HyperLogLog(3); });
            Assert.Throws<ArgumentNullException>(delegate { HyperLogLog.ReadFrom(null); });
        }

        [Fact]
        public void GroupWiseQuantizerSupportsFormatsOutliersAndDefensiveCopies()
        {
            double[] values = new double[] { 1.0, -2.0, 0.5, 9.5, 3.0, -0.25, 0.0, 21.0, -0.5 };
            GroupWiseQuantizerFormat[] formats = new GroupWiseQuantizerFormat[]
            {
                GroupWiseQuantizer.Format.INT4,
                GroupWiseQuantizer.Format.INT3,
                GroupWiseQuantizer.Format.NF4
            };
            foreach (GroupWiseQuantizerFormat format in formats)
            {
                GroupWiseQuantized quantized = GroupWiseQuantizer.Quantize(values, 4, format, 1);
                Assert.Equal(values.Length, quantized.ValueCount());
                Assert.Equal(4, quantized.GroupSize());
                Assert.Equal(format, quantized.Format());
                Assert.Equal(1, quantized.OutlierLimit());
                Assert.Equal(3, quantized.GroupCount());
                double[] restored = GroupWiseQuantizer.Dequantize(quantized);
                Assert.Equal(values.Length, restored.Length);
                int[] outlierIndices = quantized.OutlierIndices();
                double[] outlierValues = quantized.OutlierValues();
                int[] counts = quantized.OutlierCounts();
                for (int group = 0; group < quantized.GroupCount(); group++)
                {
                    int start = group * 4;
                    for (int entry = 0; entry < counts[group]; entry++)
                    {
                        Assert.Equal(outlierValues[start + entry], restored[outlierIndices[start + entry]]);
                    }
                }

                GroupWiseQuantized empty = GroupWiseQuantizer.Quantize(new double[0], 4, format, 1);
                Assert.Equal(0, empty.GroupCount());
                Assert.Empty(GroupWiseQuantizer.Dequantize(empty));
                GroupWiseQuantized allOutliers = GroupWiseQuantizer.Quantize(new double[] { 1.0, -5.0 }, 2, format, 5);
                Assert.Equal(2, allOutliers.OutlierCounts()[0]);
                Assert.Equal(new double[] { 1.0, -5.0 }, GroupWiseQuantizer.Dequantize(allOutliers));
            }

            GroupWiseQuantized sample = GroupWiseQuantizer.Quantize(new double[] { 1.0, 9.0 }, 2, GroupWiseQuantizerFormat.INT4, 1);
            double[] scales = sample.Scales();
            double originalScale = sample.Scales()[0];
            scales[0] = 99.0;
            Assert.Equal(originalScale, sample.Scales()[0]);
            int[] codes = sample.Codes();
            int originalCode = sample.Codes()[0];
            codes[0] = 42;
            Assert.Equal(originalCode, sample.Codes()[0]);
            Assert.Throws<ArgumentNullException>(delegate { GroupWiseQuantizer.Quantize(null, 2, GroupWiseQuantizerFormat.INT4, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { GroupWiseQuantizer.Quantize(new double[] { 1 }, 0, GroupWiseQuantizerFormat.INT4, 0); });
            Assert.Throws<ArgumentNullException>(delegate { GroupWiseQuantizer.Dequantize(null); });
        }

        [Fact]
        public void JohnsonLindenstraussSketchIsDeterministicAndPreservesNorm()
        {
            double[] vector = new double[128];
            for (int index = 0; index < vector.Length; index++)
            {
                vector[index] = Math.Sin(index * 0.37) + ((index % 5) * 0.1);
            }

            double[] first = JohnsonLindenstraussSketch.Sketch(vector, 64, 2, 12345L);
            double[] second = JohnsonLindenstraussSketch.Sketch(vector, 64, 2, 12345L);
            double[] different = JohnsonLindenstraussSketch.Sketch(vector, 64, 2, 54321L);
            Assert.Equal(first, second);
            Assert.NotEqual(first, different);
            Assert.Equal(64, first.Length);
            double originalSum = 0.0;
            double sketchSum = 0.0;
            for (int index = 0; index < vector.Length; index++)
            {
                originalSum += vector[index] * vector[index];
            }

            for (int index = 0; index < first.Length; index++)
            {
                sketchSum += first[index] * first[index];
            }

            double ratio = Math.Sqrt(sketchSum) / Math.Sqrt(originalSum);
            Assert.True(ratio > 0.5 && ratio < 2.0, "Sketch norm ratio out of bounds: " + ratio);
            Assert.Equal(32, JohnsonLindenstraussSketch.Sketch(vector, 32).Length);

            float[] floats = new float[32];
            for (int index = 0; index < floats.Length; index++)
            {
                floats[index] = (float)vector[index];
            }

            double[] floatSketch = JohnsonLindenstraussSketch.Sketch(floats, 16, 3, 7L);
            Assert.Equal(16, floatSketch.Length);
            Assert.Equal(floatSketch, JohnsonLindenstraussSketch.Sketch(floats, 16, 3, 7L));
            double[] doubleFloats = new double[32];
            for (int index = 0; index < doubleFloats.Length; index++)
            {
                doubleFloats[index] = floats[index];
            }

            Assert.Equal(floatSketch, JohnsonLindenstraussSketch.SketchFloats(doubleFloats, 16, 3, 7L));
            Assert.Equal(
                JohnsonLindenstraussSketch.SketchDoubles(vector, 16, 3, 7L),
                JohnsonLindenstraussSketch.Sketch(vector, 16, 3, 7L));
            Assert.Equal(new double[8], JohnsonLindenstraussSketch.Sketch(new double[10], 8, 2, 1L));
            Assert.Equal(new double[8], JohnsonLindenstraussSketch.Sketch(new float[10], 8, 2, 1L));
            Assert.Throws<ArgumentNullException>(delegate { JohnsonLindenstraussSketch.Sketch((double[])null, 8); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { JohnsonLindenstraussSketch.Sketch(new double[] { 1 }, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { JohnsonLindenstraussSketch.Sketch(new double[] { 1 }, 8, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { JohnsonLindenstraussSketch.SketchFloats(new double[] { 1 }, 8, -1); });
        }

        [Fact]
        public void KvCacheDeltaCodecPreservesOutliersAndRoundTrips()
        {
            double[] values = new double[]
            {
                1.0, 2.0,
                1.1, 2.1,
                50.0, 2.2,
                1.2, 2.3
            };
            KvCacheDeltaHint hint = new KvCacheDeltaHint(2, 1);
            Assert.Equal(2, hint.Channels());
            Assert.Equal(1, hint.OutlierLimit());
            KvCacheDeltaResult result = KvCacheDeltaCodec.Encode(values, hint);
            Assert.Equal(4, result.SequenceLength());
            Assert.Equal(2, result.Channels());
            Assert.Equal(1, result.OutlierLimit());
            double[] restored = KvCacheDeltaCodec.Decode(result);
            Assert.Equal(50.0, restored[4]);
            Assert.Equal(1.0, restored[0]);
            AssertClose(1.1, restored[2], 0.5);
            AssertClose(2.3, restored[7], 0.5);
            KvCacheDeltaResult empty = KvCacheDeltaCodec.Encode(new double[0], new KvCacheDeltaHint(2, 1));
            Assert.Equal(0, empty.SequenceLength());
            Assert.Empty(KvCacheDeltaCodec.Decode(empty));
            double[] scales = result.ChannelScales();
            scales[0] = 99.0;
            Assert.NotEqual(99.0, result.ChannelScales()[0]);
            int[] codes = result.Codes();
            int originalCode = result.Codes()[0];
            codes[0] = 42;
            Assert.Equal(originalCode, result.Codes()[0]);
            Assert.Throws<ArgumentNullException>(delegate { KvCacheDeltaCodec.Encode(null, hint); });
            Assert.Throws<ArgumentNullException>(delegate { KvCacheDeltaCodec.Encode(values, null); });
            Assert.Throws<ArgumentException>(delegate { KvCacheDeltaCodec.Encode(new double[3], hint); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new KvCacheDeltaHint(0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new KvCacheDeltaHint(2, -1); });
            Assert.Throws<ArgumentNullException>(delegate { KvCacheDeltaCodec.Decode(null); });
        }

        [Fact]
        public void MatryoshkaAndOrthogonalBlockCodecsHonorHintsAndErrorBounds()
        {
            double[] vector = new double[256];
            for (int index = 0; index < vector.Length; index++)
            {
                vector[index] = Math.Sin(index * 0.11) * 10.0;
            }

            int[] dimensions = new int[] { 64, 128, 256 };
            double[][] all = MatryoshkaVectorQuantizer.Quantize(vector, dimensions, new ProgressiveHint(256));
            Assert.Equal(3, all.Length);
            Assert.Equal(64, all[0].Length);
            Assert.Equal(128, all[1].Length);
            Assert.Equal(256, all[2].Length);
            double[][] firstTwo = MatryoshkaVectorQuantizer.Quantize(vector, dimensions, new ProgressiveHint(256, 100, 1));
            Assert.Equal(2, firstTwo.Length);
            Assert.Equal(128, firstTwo[1].Length);
            double[][] firstOnly = MatryoshkaVectorQuantizer.Quantize(vector, dimensions, new ProgressiveHint(256, ProgressiveHint.Unbounded, 0));
            Assert.Single(firstOnly);
            Assert.Equal(64, firstOnly[0].Length);
            Assert.Throws<ArgumentNullException>(delegate { MatryoshkaVectorQuantizer.Quantize(null, dimensions, new ProgressiveHint(1)); });
            Assert.Throws<ArgumentException>(delegate { MatryoshkaVectorQuantizer.Quantize(vector, new int[0], new ProgressiveHint(1)); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { MatryoshkaVectorQuantizer.Quantize(vector, new int[] { 64, 64 }, new ProgressiveHint(1)); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { MatryoshkaVectorQuantizer.Quantize(vector, new int[] { 300 }, new ProgressiveHint(1)); });

            double[] values = new double[100];
            for (int index = 0; index < values.Length; index++)
            {
                values[index] = (Math.Sin(index * 0.21) * 7.0) + (Math.Cos(index * 0.07) * 2.0);
            }

            double epsilon = 0.05;
            int[] blockSizes = new int[] { 1, 4, 8, 16, 32 };
            foreach (int blockSize in blockSizes)
            {
                OrthogonalBlockFloatHint hint = new OrthogonalBlockFloatHint(blockSize, epsilon);
                Assert.Equal(blockSize, hint.BlockSize());
                Assert.Equal(epsilon, hint.MaxAbsoluteError());
                OrthogonalBlockFloatResult result = OrthogonalBlockFloatCodec.Compress(values, hint);
                Assert.Equal(values.Length, result.ValueCount());
                Assert.Equal(blockSize, result.BlockSize());
                Assert.Equal(epsilon, result.MaxAbsoluteError());
                Assert.Equal((values.Length + blockSize - 1) / blockSize, result.BlockCount());
                Assert.Equal(hint.StepSize(), result.StepSize());
                double[] restored = OrthogonalBlockFloatCodec.Decompress(result);
                Assert.Equal(values.Length, restored.Length);
                double maxError = 0.0;
                for (int index = 0; index < values.Length; index++)
                {
                    maxError = Math.Max(maxError, Math.Abs(values[index] - restored[index]));
                }

                Assert.True(maxError <= epsilon + 1e-4, "Error bound exceeded for block " + blockSize + ": " + maxError);
            }

            Assert.Empty(OrthogonalBlockFloatCodec.Decompress(
                OrthogonalBlockFloatCodec.Compress(new double[0], new OrthogonalBlockFloatHint(8, 0.1))));
            OrthogonalBlockFloatResult sample = OrthogonalBlockFloatCodec.Compress(new double[] { 1.0, 2.0, 3.0 }, new OrthogonalBlockFloatHint(4, 0.1));
            int[] coefficients = sample.Coefficients();
            int first = sample.Coefficients()[0];
            coefficients[0] = 123456;
            Assert.Equal(first, sample.Coefficients()[0]);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new OrthogonalBlockFloatHint(0, 0.1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new OrthogonalBlockFloatHint(4, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new OrthogonalBlockFloatHint(4, double.NaN); });
            Assert.Throws<ArgumentNullException>(delegate { OrthogonalBlockFloatCodec.Compress(null, new OrthogonalBlockFloatHint(4, 0.1)); });
            Assert.Throws<ArgumentNullException>(delegate { OrthogonalBlockFloatCodec.Compress(new double[0], null); });
            Assert.Throws<ArgumentNullException>(delegate { OrthogonalBlockFloatCodec.Decompress(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { OrthogonalBlockFloatCodec.Compress(new double[] { double.NaN }, new OrthogonalBlockFloatHint(4, 0.1)); });
        }

        [Fact]
        public void TensorTrainAndTopKSparseDeltaCodecsMatchKnownValues()
        {
            TensorTrainPackingCore first = new TensorTrainPackingCore(1, 2, 2, new double[] { 1, 2, 3, 4 });
            TensorTrainPackingCore second = new TensorTrainPackingCore(2, 2, 1, new double[] { 5, 6, 7, 8 });
            TensorTrainPackingCore[] cores = new TensorTrainPackingCore[] { first, second };
            Assert.Equal(1, first.LeftRank());
            Assert.Equal(2, first.PhysicalSize());
            Assert.Equal(2, first.RightRank());
            Assert.Equal(4.0, first.Value(0, 1, 1));
            Assert.Equal(new double[] { 19, 22, 43, 50 }, TensorTrainPacking.Contract(cores));
            Assert.Equal(19.0, TensorTrainPacking.ContractAt(cores, 0, 0));
            Assert.Equal(22.0, TensorTrainPacking.ContractAt(cores, 0, 1));
            Assert.Equal(43.0, TensorTrainPacking.ContractAt(cores, 1, 0));
            Assert.Equal(50.0, TensorTrainPacking.ContractAt(cores, 1, 1));
            Assert.Equal(50.0, TensorTrainPacking.ContractAt(cores, new double[] { 1, 1 }));
            byte[] encoded = Encode(delegate (IBitOutputStream output) { TensorTrainPacking.Pack(output, cores); });
            TensorTrainPackingCore[] restored = Decode(TensorTrainPacking.Unpack, encoded);
            Assert.Equal(2, restored.Length);
            Assert.Equal(new double[] { 19, 22, 43, 50 }, TensorTrainPacking.Contract(restored));
            Assert.Empty(TensorTrainPacking.Contract(new TensorTrainPackingCore[0]));
            double[] firstValues = first.Values();
            firstValues[0] = 99;
            Assert.Equal(1.0, first.Values()[0]);

            TensorTrainPackingCore middle = new TensorTrainPackingCore(2, 2, 2, new double[] { 1, 0, 2, 0, 0, 3, 0, 4 });
            TensorTrainPackingCore last = new TensorTrainPackingCore(2, 2, 1, new double[] { 1, 2, 3, 4 });
            TensorTrainPackingCore[] three = new TensorTrainPackingCore[] { first, middle, last };
            double[] dense = TensorTrainPacking.Contract(three);
            Assert.Equal(new double[] { 19, 26, 26, 36, 39, 54, 54, 76 }, dense);
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Assert.Equal(dense[(x * 4) + (y * 2) + z], TensorTrainPacking.ContractAt(three, x, y, z));
                    }
                }
            }

            Assert.Throws<ArgumentOutOfRangeException>(delegate { new TensorTrainPackingCore(0, 2, 1, new double[0]); });
            Assert.Throws<ArgumentException>(delegate { new TensorTrainPackingCore(1, 2, 1, new double[] { 1 }); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { first.Value(-1, 0, 0); });
            Assert.Throws<ArgumentNullException>(delegate { TensorTrainPacking.Pack(null, cores); });
            Assert.Throws<ArgumentNullException>(delegate { TensorTrainPacking.Pack(new ByteArrayBitOutputStream(), null); });
            Assert.Throws<ArgumentNullException>(delegate { TensorTrainPacking.Contract(null); });
            Assert.Throws<ArgumentException>(delegate { TensorTrainPacking.Contract(new TensorTrainPackingCore[] { first }); });
            Assert.Throws<ArgumentNullException>(delegate { TensorTrainPacking.ContractAt(null, 0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { TensorTrainPacking.ContractAt(cores, 0, 2); });

            double[] gradient = new double[] { 0.1, -7.0, 0.2, 3.0, -0.05 };
            TopKSparseDeltaResult result = TopKSparseDeltaCodec.Encode(gradient, 2);
            Assert.Equal(gradient.Length, result.Length());
            Assert.Equal(2, result.Indices().Length);
            Assert.Equal(2, result.Values().Length);
            double[] sparse = TopKSparseDeltaCodec.Decode(result);
            double[] residual = result.Residual();
            Assert.Equal(-7.0, sparse[1]);
            Assert.Equal(3.0, sparse[3]);
            for (int index = 0; index < gradient.Length; index++)
            {
                AssertClose(gradient[index], sparse[index] + residual[index], 1e-6);
            }

            Assert.Equal(0.0, TopKSparseDeltaCodec.Decode(TopKSparseDeltaCodec.Encode(new double[] { 0, 0, 0 }, 2))[0]);
            Assert.Equal(0.0, TopKSparseDeltaCodec.Encode(new double[] { 0, 0, 0 }, 0).Residual()[0]);
            int[] denseClone = result.Indices();
            int original = denseClone[0];
            denseClone[0] = 99;
            Assert.Equal(original, result.Indices()[0]);
            Assert.Throws<ArgumentNullException>(delegate { TopKSparseDeltaCodec.Encode(null, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { TopKSparseDeltaCodec.Encode(gradient, -1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { TopKSparseDeltaCodec.Encode(gradient, gradient.Length + 1); });
            Assert.Throws<ArgumentNullException>(delegate { TopKSparseDeltaCodec.Decode(null); });
        }
    }
}
