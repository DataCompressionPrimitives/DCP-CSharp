using System;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Signal;
using Dcp.Specialized;
using Dcp.Succinct;
using Xunit;

namespace Dcp.Tests
{
    public sealed class SignalSuccinctSpecializedTests
    {
        [Fact]
        public void FourierTransformRoundTripsAndMatchesImpulse()
        {
            double[] real = new double[] { 1.0, 2.0, 3.0, 4.0 };
            double[] imaginary = new double[] { 0.0, 0.0, 0.0, 0.0 };
            double[] expectedReal = (double[])real.Clone();

            FastFourierTransform.Forward(real, imaginary);
            FastFourierTransform.Inverse(real, imaginary);

            AssertClose(expectedReal, real, 1e-9);
            AssertClose(new double[] { 0.0, 0.0, 0.0, 0.0 }, imaginary, 1e-9);

            double[] impulseReal = new double[] { 1.0, 0.0, 0.0, 0.0 };
            double[] impulseImaginary = new double[] { 0.0, 0.0, 0.0, 0.0 };
            FastFourierTransform.Forward(impulseReal, impulseImaginary);
            AssertClose(new double[] { 1.0, 1.0, 1.0, 1.0 }, impulseReal, 1e-9);
            AssertClose(new double[] { 0.0, 0.0, 0.0, 0.0 }, impulseImaginary, 1e-9);

            Assert.Throws<ArgumentNullException>(delegate { FastFourierTransform.Forward(null, new double[0]); });
            Assert.Throws<ArgumentException>(delegate { FastFourierTransform.Forward(new double[3], new double[3]); });
            Assert.Throws<ArgumentException>(delegate { FastFourierTransform.Forward(new double[1], new double[2]); });
        }

        [Fact]
        public void CosineAndHadamardTransformsProduceKnownValuesAndRoundTrip()
        {
            double[] constant = new double[] { 2.0, 2.0, 2.0, 2.0 };
            double[] spectrum = DiscreteCosineTransform.Forward(constant);
            AssertClose(new double[] { 4.0, 0.0, 0.0, 0.0 }, spectrum, 1e-9);
            AssertClose(constant, DiscreteCosineTransform.Inverse(spectrum), 1e-9);

            double[] block = new double[] { 1.0, 2.0, 3.0, 4.0 };
            double[] blockSpectrum = DiscreteCosineTransform.Forward2D(block, 2);
            AssertClose(block, DiscreteCosineTransform.Inverse2D(blockSpectrum, 2), 1e-9);

            double[] input = new double[] { 1.0, 2.0, 3.0, 4.0 };
            double[] transformed = HadamardTransform.Forward(input);
            AssertClose(input, HadamardTransform.Inverse(transformed), 1e-9);
            AssertClose(new double[] { 0.5, 0.5, 0.5, 0.5 }, HadamardTransform.Forward(new double[] { 1.0, 0.0, 0.0, 0.0 }), 1e-9);
            Assert.Throws<ArgumentException>(delegate { HadamardTransform.Forward(new double[3]); });
            Assert.Throws<ArgumentNullException>(delegate { DiscreteCosineTransform.Forward(null); });
        }

        [Fact]
        public void WaveletTransformsRoundTripAndHaarKnownValues()
        {
            AssertClose(new double[] { 3.0, 2.0 }, DiscreteWaveletTransform.HaarForward(new double[] { 2.0, 4.0 }), 1e-12);
            AssertClose(new double[] { 2.0, 4.0 }, DiscreteWaveletTransform.HaarInverse(new double[] { 3.0, 2.0 }), 1e-12);

            double[] signal = new double[] { 1.5, -2.0, 3.25, 0.0, 7.0, -1.0, 2.5, 4.0 };
            AssertClose(signal, DiscreteWaveletTransform.HaarInverse(DiscreteWaveletTransform.HaarForward(signal)), 1e-9);
            AssertClose(signal, DiscreteWaveletTransform.Lift53Inverse(DiscreteWaveletTransform.Lift53Forward(signal)), 1e-9);
            AssertClose(signal, DiscreteWaveletTransform.Lift97Inverse(DiscreteWaveletTransform.Lift97Forward(signal)), 1e-9);

            int[] integers = new int[] { 4, -3, 17, 0, 8, 9, -100, 55 };
            Assert.Equal(integers, DiscreteWaveletTransform.HaarInverseInt(DiscreteWaveletTransform.HaarForwardInt(integers)));
            Assert.Equal(integers, DiscreteWaveletTransform.Lift53InverseInt(DiscreteWaveletTransform.Lift53ForwardInt(integers)));
            Assert.Throws<ArgumentException>(delegate { DiscreteWaveletTransform.HaarForward(new double[3]); });
        }

        [Fact]
        public void ModifiedCosineTransformFastPathsMatchDirectAndWindowIsSine()
        {
            double[] frame = new double[] { 1.0, 2.0, -1.0, 0.5, 3.0, -2.0, 0.25, 4.0 };
            double[] direct = ModifiedDiscreteCosineTransform.Forward(frame);
            double[] fast = ModifiedDiscreteCosineTransform.ForwardFast(frame);
            AssertClose(direct, fast, 1e-8);

            double[] inverseDirect = ModifiedDiscreteCosineTransform.Inverse(direct);
            double[] inverseFast = ModifiedDiscreteCosineTransform.InverseFast(direct);
            AssertClose(inverseDirect, inverseFast, 1e-8);
            double[] doubled = new double[direct.Length];
            for (int index = 0; index < direct.Length; index++)
            {
                doubled[index] = direct[index] * 2.0;
            }

            AssertClose(doubled, ModifiedDiscreteCosineTransform.Forward(inverseDirect), 1e-8);

            double[] window = ModifiedDiscreteCosineTransform.SineWindow(4);
            Assert.Equal(4, window.Length);
            Assert.True(Math.Abs(window[0] - window[3]) < 1e-12);
            Assert.True(Math.Abs(window[1] - window[2]) < 1e-12);
            Assert.True(Math.Abs((window[0] * window[0]) + (window[1] * window[1]) - 1.0) < 1e-12);
            Assert.Throws<ArgumentException>(delegate { ModifiedDiscreteCosineTransform.Forward(new double[3]); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { ModifiedDiscreteCosineTransform.SineWindow(0); });
        }

        [Fact]
        public void RankSelectBitVectorSupportsRankAndSelectAcrossWords()
        {
            bool[] bits = new bool[35];
            int[] onePositions = new int[] { 0, 2, 3, 31, 32, 34 };
            for (int index = 0; index < onePositions.Length; index++)
            {
                bits[onePositions[index]] = true;
            }

            RankSelectBitVector vector = new RankSelectBitVector(bits);
            Assert.Equal(35, vector.Length);
            Assert.Equal(6, vector.Cardinality);
            Assert.True(vector.Get(31));
            Assert.False(vector.Get(30));
            Assert.Equal(0, vector.Rank1(0));
            Assert.Equal(1, vector.Rank1(1));
            Assert.Equal(2, vector.Rank1(3));
            Assert.Equal(3, vector.Rank1(4));
            Assert.Equal(4, vector.Rank1(32));
            Assert.Equal(5, vector.Rank1(33));
            Assert.Equal(6, vector.Rank1(35));
            Assert.Equal(29, vector.Rank0(35));
            Assert.Equal(0, vector.Select1(1));
            Assert.Equal(2, vector.Select1(2));
            Assert.Equal(31, vector.Select1(4));
            Assert.Equal(34, vector.Select1(6));
            Assert.Equal(1, vector.Select0(1));
            Assert.Equal(4, vector.Select0(2));
            Assert.Equal(33, vector.Select0(29));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { vector.Get(35); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { vector.Rank1(36); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { vector.Select1(7); });
            Assert.Throws<ArgumentNullException>(delegate { new RankSelectBitVector((bool[])null); });
        }

        [Fact]
        public void WaveletTreeSupportsAccessRankRangeCountAndQuantile()
        {
            int[] values = new int[] { 3, 1, 4, 1, 5, 9, 2, 6 };
            WaveletTree tree = new WaveletTree(values);
            Assert.Equal(8, tree.Size);
            Assert.Equal(9, tree.MaxValue);
            for (int index = 0; index < values.Length; index++)
            {
                Assert.Equal(values[index], tree.Access(index));
            }

            Assert.Equal(2, tree.Rank(1, 8));
            Assert.Equal(2, tree.Rank(1, 4));
            Assert.Equal(1, tree.Rank(1, 3));
            Assert.Equal(0, tree.Rank(99, 8));
            Assert.Equal(5, tree.RangeCount(1, 4, 0, 8));
            Assert.Equal(1, tree.RangeCount(1, 3, 8));
            Assert.Equal(1, tree.Quantile(0, 8, 0));
            Assert.Equal(9, tree.Quantile(0, 8, 7));
            Assert.Equal(4, tree.Quantile(1, 5, 2));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { tree.Access(8); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { tree.Quantile(0, 8, 8); });
            Assert.Throws<ArgumentException>(delegate { new WaveletTree(new int[] { 1, -1 }); });
            Assert.Throws<ArgumentException>(delegate { tree.RangeCount(5, 1, 0, 8); });
        }

        [Fact]
        public void CompressedQuerySupportQueriesTreesBitVectorsAndBitmaps()
        {
            WaveletTree tree = new WaveletTree(new int[] { 3, 1, 4, 1, 5, 9, 2, 6 });
            Assert.Equal(5, CompressedQuerySupport.RangeCount(tree, 1, 4, 0, 8));
            Assert.Equal(3, CompressedQuerySupport.Quantile(tree, 0, 8, 3));
            Assert.Equal(2, CompressedQuerySupport.EqualityCount(tree, 1, 0, 8));
            Assert.Equal(new int[] { 1, 3 }, CompressedQuerySupport.EqualityFilter(tree, 1));

            bool[] bits = new bool[35];
            int[] onePositions = new int[] { 0, 2, 3, 31, 32, 34 };
            for (int index = 0; index < onePositions.Length; index++)
            {
                bits[onePositions[index]] = true;
            }

            RankSelectBitVector vector = new RankSelectBitVector(bits);
            Assert.Equal(3, CompressedQuerySupport.RangeCountOnes(vector, 2, 32));
            Assert.Equal(1, CompressedQuerySupport.RangeCountZeros(vector, 0, 4));
            Assert.Equal(onePositions, CompressedQuerySupport.EqualityFilter(vector, true));
            int[] zeros = CompressedQuerySupport.EqualityFilter(vector, false);
            Assert.Equal(29, zeros.Length);
            Assert.Equal(1, zeros[0]);
            Assert.Equal(4, zeros[1]);

            TestBitmap bitmap = new TestBitmap(new int[] { 1, 3, 7, 10 });
            Assert.Equal(2, CompressedQuerySupport.RangeCount(bitmap, 3, 7));
            Assert.Equal(7, CompressedQuerySupport.Quantile(bitmap, 2));
            Assert.True(CompressedQuerySupport.Contains(bitmap, 7));
            Assert.False(CompressedQuerySupport.Contains(bitmap, 8));
            Assert.Throws<ArgumentNullException>(delegate { CompressedQuerySupport.Contains(null, 1); });
        }

        [Fact]
        public void BackgroundFinderAndColorConversionProduceKnownValues()
        {
            byte[] data = new byte[] { 5, 5, 7, 5, 7, 9 };
            Assert.Equal(5, BackgroundValueFinder.FindBackgroundValue(data));
            Assert.Equal(3, BackgroundValueFinder.CountBackground(data, 5));
            Assert.Equal(new int[] { 2, 4, 5 }, BackgroundValueFinder.FindForegroundIndices(data, 5));
            Assert.Equal(2, BackgroundValueFinder.FindBackgroundValue(new byte[] { 9, 2 }));
            Assert.Throws<ArgumentException>(delegate { BackgroundValueFinder.FindBackgroundValue(new byte[0]); });

            byte[] white = ColorFormatConvertor.RgbToYcbcr(new byte[] { 255, 255, 255 });
            Assert.Equal(new byte[] { 255, 128, 128 }, white);
            Assert.Equal(new byte[] { 255 }, ColorFormatConvertor.RgbToGrayscale(new byte[] { 255, 255, 255 }));
            byte[] red = ColorFormatConvertor.RgbToYcbcr(new byte[] { 255, 0, 0 });
            Assert.Equal(new byte[] { 76, 85, 255 }, red);
            byte[] redRgb = ColorFormatConvertor.YcbcrToRgb(red);
            Assert.True(Math.Abs(redRgb[0] - 255) <= 1);
            Assert.True(redRgb[1] <= 1);
            Assert.True(redRgb[2] <= 1);
            Assert.Throws<ArgumentException>(delegate { ColorFormatConvertor.RgbToYcbcr(new byte[2]); });
            Assert.Throws<ArgumentNullException>(delegate { ColorFormatConvertor.RgbToGrayscale(null); });
        }

        [Fact]
        public void RollingHashAndContentDefinedChunkerWorkDeterministically()
        {
            RollingHash rolling = new RollingHash(2, 10L);
            Assert.Equal(1.0, rolling.Append(1));
            Assert.Equal(12.0, rolling.Append(2));
            Assert.Equal(23.0, rolling.Slide(1, 3));
            Assert.Equal(23u, rolling.LowBits());
            rolling.Reset();
            Assert.Equal(0.0, rolling.Value());
            Assert.Equal(5.0, rolling.Append(5));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new RollingHash(0, 10L); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new RollingHash(2, 1L); });

            byte[] data = new byte[200];
            for (int index = 0; index < data.Length; index++)
            {
                data[index] = (byte)(((index * 37) + 11) & 0xff);
            }

            ContentDefinedChunker.ChunkDescriptor[] chunks = ContentDefinedChunker.Chunk(data, 8, 32, 16, 257L);
            Assert.True(chunks.Length > 1);
            int offset = 0;
            for (int index = 0; index < chunks.Length; index++)
            {
                Assert.Equal(offset, chunks[index].Offset);
                Assert.True(chunks[index].Length > 0);
                Assert.True(chunks[index].Length <= 32);
                if (index < chunks.Length - 1)
                {
                    Assert.True(chunks[index].Length >= 8);
                }

                offset += chunks[index].Length;
            }

            Assert.Equal(data.Length, offset);
            ContentDefinedChunker.ChunkDescriptor[] again = ContentDefinedChunker.Chunk(data, 8, 32, 16, 257L);
            Assert.Equal(chunks.Length, again.Length);
            for (int index = 0; index < chunks.Length; index++)
            {
                Assert.Equal(chunks[index].Offset, again[index].Offset);
                Assert.Equal(chunks[index].Length, again[index].Length);
            }
        }

        [Fact]
        public void QuadtreeAndEventCameraRoundTrip()
        {
            Quadtree.Block[] allSplit = Quadtree.Partition(4, 4, 2, 4, delegate (Quadtree.Block block) { return true; });
            Assert.Equal(4, allSplit.Length);
            for (int index = 0; index < allSplit.Length; index++)
            {
                Assert.Equal(2, allSplit[index].Size);
            }

            Quadtree.Block[] unsplit = Quadtree.Partition(4, 4, 2, 4, delegate (Quadtree.Block block) { return false; });
            Assert.Single(unsplit);
            Assert.Equal(4, unsplit[0].Size);
            Assert.Throws<ArgumentNullException>(delegate { Quadtree.Partition(4, 4, 2, 4, null); });

            EventCameraQuadtree.Event[] events = new EventCameraQuadtree.Event[]
            {
                new EventCameraQuadtree.Event(1, 1, 10, true),
                new EventCameraQuadtree.Event(1, 2, 5, false),
                new EventCameraQuadtree.Event(2, 1, 20, true)
            };
            EventCameraQuadtree.Result result = EventCameraQuadtree.Encode(events, 8, 8, 4, 4);
            Assert.Equal(3, result.EventCount);
            Assert.Equal(4, result.BlockCount);
            EventCameraQuadtree.Event[] decoded = EventCameraQuadtree.Decode(result);
            Assert.Equal(3, decoded.Length);
            Assert.Equal(1, decoded[0].X);
            Assert.Equal(2, decoded[0].Y);
            Assert.Equal(5, decoded[0].Timestamp);
            Assert.False(decoded[0].Polarity);
            Assert.Equal(10, decoded[1].Timestamp);
            Assert.Equal(20, decoded[2].Timestamp);
            Assert.True(decoded[2].Polarity);
            Assert.Throws<ArgumentException>(delegate
            {
                EventCameraQuadtree.Encode(new EventCameraQuadtree.Event[] { new EventCameraQuadtree.Event(8, 0, 1, true) }, 8, 8, 4, 4);
            });
        }

        [Fact]
        public void IntraPredictorLoopFilterAndMotionPredictorWork()
        {
            byte[] frame = new byte[16];
            for (int index = 0; index < frame.Length; index++)
            {
                frame[index] = (byte)(index * 10);
            }

            byte[] fallback = IntraPredictor.Predict(frame, 4, 4, 0, 0, 2, IntraPredictor.DC, 77);
            Assert.Equal(77, fallback[0]);
            Assert.Equal(77, fallback[3]);
            byte[] vertical = IntraPredictor.Predict(frame, 4, 4, 2, 2, 2, IntraPredictor.VERTICAL, 0);
            Assert.Equal(new byte[] { 60, 70, 60, 70 }, vertical);
            byte[] horizontal = IntraPredictor.Predict(frame, 4, 4, 2, 2, 2, IntraPredictor.HORIZONTAL, 0);
            Assert.Equal(new byte[] { 90, 90, 130, 130 }, horizontal);
            byte[] planar = IntraPredictor.Predict(frame, 4, 4, 2, 2, 2, IntraPredictor.PLANAR, 0);
            Assert.Equal(new byte[] { 75, 80, 95, 100 }, planar);
            byte[] dc = IntraPredictor.Predict(frame, 4, 4, 2, 2, 2, IntraPredictor.DC, 0);
            Assert.Equal(new byte[] { 88, 88, 88, 88 }, dc);

            byte[] filterFrame = new byte[16];
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    filterFrame[(y * 4) + x] = x < 2 ? (byte)100 : (byte)0;
                }
            }

            LoopFilter.Deblock(filterFrame, 4, 4, 2, 200.0);
            Assert.Equal((byte)100, filterFrame[0]);
            Assert.Equal((byte)75, filterFrame[1]);
            Assert.Equal((byte)25, filterFrame[2]);
            Assert.Equal((byte)0, filterFrame[3]);

            byte[] previous = new byte[16];
            for (int index = 0; index < previous.Length; index++)
            {
                previous[index] = (byte)((index * 17) + 3);
            }

            byte[] predicted = MotionPredictor.Predict(previous, 4, 4, 1, 0);
            Assert.Equal((byte)0, predicted[0]);
            Assert.Equal(previous[0], predicted[1]);
            Assert.Equal(previous[8], predicted[9]);
            int[] best = MotionPredictor.FindBestTranslation(previous, previous, 4, 4, 2);
            Assert.Equal(new int[] { 0, 0 }, best);
            byte[] current = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
            byte[] residual = MotionPredictor.Residual(previous, current, 4, 4, 1, 0);
            byte[] reconstructed = MotionPredictor.Reconstruct(previous, residual, 4, 4, 1, 0);
            Assert.Equal(current, reconstructed);
        }

        [Fact]
        public void KeyframeDecimatorReconstructsLinearSamples()
        {
            double[] times = new double[] { 0.0, 1.0, 2.0, 3.0 };
            double[][] values = new double[][]
            {
                new double[] { 0.0 },
                new double[] { 1.0 },
                new double[] { 2.0 },
                new double[] { 3.0 }
            };
            int[] keyframes = KeyframeDecimator.SelectKeyframes(times, values, 0.0);
            Assert.Equal(new int[] { 0, 3 }, keyframes);
            double[][] reconstructed = KeyframeDecimator.Reconstruct(times, values, keyframes);
            Assert.Equal(4, reconstructed.Length);
            for (int index = 0; index < 4; index++)
            {
                Assert.True(Math.Abs(reconstructed[index][0] - index) < 1e-12);
            }

            double[][] bent = new double[][]
            {
                new double[] { 0.0 },
                new double[] { 2.0 },
                new double[] { 0.0 }
            };
            Assert.Equal(new int[] { 0, 1, 2 }, KeyframeDecimator.SelectKeyframes(new double[] { 0.0, 1.0, 2.0 }, bent, 0.5));
            Assert.Throws<ArgumentException>(delegate { KeyframeDecimator.Reconstruct(times, values, new int[] { 0, 0 }); });
        }

        [Fact]
        public void PerceptualWeightsPredictiveFilterShapeBinnerAndXorDeltaWork()
        {
            PerceptualWeights weights = PerceptualWeights.Linear(3, 1.0, 3.0);
            Assert.Equal(3, weights.Size);
            Assert.Equal(1.0, weights.Weight(0));
            Assert.Equal(2.0, weights.Weight(1));
            Assert.Equal(3.0, weights.Weight(2));
            Assert.Equal(5.0, weights.MaskingThreshold(1, 10.0));
            double[] applied = weights.Apply(new double[] { 2.0, 3.0, 4.0 });
            AssertClose(new double[] { 2.0, 6.0, 12.0 }, applied, 1e-12);
            AssertClose(new double[] { 2.0, 3.0, 4.0 }, weights.Inverse(applied), 1e-12);
            Assert.Equal(5.0, PerceptualWeights.Linear(1, 5.0, 9.0).Weight(0));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { weights.Weight(3); });
            Assert.Throws<ArgumentException>(delegate { new PerceptualWeights(new double[] { 1.0, 0.0 }); });

            Assert.Equal(10, PredictiveFilter.Paeth(10, 20, 30));
            Assert.Equal(75, PredictiveFilter.Paeth(100, 50, 75));
            for (int filter = 0; filter <= 4; filter++)
            {
                int encoded = PredictiveFilter.Encode(filter, 200, 150, 100, 120);
                Assert.Equal(200, PredictiveFilter.Decode(filter, encoded, 150, 100, 120));
            }

            Assert.Equal(125, PredictiveFilter.Predict(PredictiveFilter.AVERAGE, 150, 100, 120));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { PredictiveFilter.Predict(9, 1, 2, 3); });

            int[] histogram = ShapeBinner.Bin(new double[] { 0, 1, 2, 3, 4, 10 }, 0, 9, 5);
            Assert.Equal(new int[] { 2, 2, 1, 0, 1 }, histogram);

            byte[] baseState = new byte[] { 1, 2, 3, 4 };
            byte[] currentState = new byte[] { 1, 5, 3, 8 };
            byte[] delta = XorRollbackDelta.Delta(baseState, currentState);
            Assert.Equal(new byte[] { 0, 7, 0, 12 }, delta);
            Assert.Equal(currentState, XorRollbackDelta.Apply(baseState, delta));
            Assert.Equal(baseState, XorRollbackDelta.Apply(currentState, delta));
            Assert.Throws<ArgumentException>(delegate { XorRollbackDelta.Delta(baseState, new byte[3]); });
        }

        [Fact]
        public void SymplecticIntegratorAndWaveGeneratorProduceKnownValues()
        {
            SymplecticIntegrator.Result freeResult = SymplecticIntegrator.Simulate(
                new double[] { 0.0, 0.0 },
                new double[] { 1.0, 0.0 },
                4,
                0.5,
                delegate (int step, int dimension, double[] positions) { return 0.0; });
            AssertClose(new double[] { 2.0, 0.0 }, freeResult.Positions(), 1e-12);
            AssertClose(new double[] { 1.0, 0.0 }, freeResult.Velocities(), 1e-12);
            Assert.True(Math.Abs(freeResult.InitialEnergy - 0.5) < 1e-12);
            Assert.True(Math.Abs(freeResult.FinalEnergy - 0.5) < 1e-12);
            Assert.True(Math.Abs(freeResult.InitialMomentum - 1.0) < 1e-12);
            Assert.True(Math.Abs(freeResult.FinalMomentum - 1.0) < 1e-12);

            SymplecticIntegrator.Result interfaceResult = SymplecticIntegrator.Simulate(
                new double[] { 0.0 },
                new double[] { 2.0 },
                2,
                1.0,
                new ZeroAcceleration());
            AssertClose(new double[] { 4.0 }, interfaceResult.Positions(), 1e-12);

            AssertClose(new double[] { 0.0, 2.0, 0.0, -2.0 }, WaveGenerator.GenerateSine(4, 1.0, 4.0, 2.0), 1e-9);
            AssertClose(new double[] { 2.0, 2.0, -2.0, -2.0 }, WaveGenerator.GenerateSquare(4, 1.0, 4.0, 2.0), 1e-9);
            AssertClose(new double[] { -2.0, 0.0, 2.0, 0.0 }, WaveGenerator.GenerateTriangle(4, 1.0, 4.0, 2.0), 1e-9);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { WaveGenerator.GenerateSine(-1, 1.0, 4.0, 1.0); });
        }

        [Fact]
        public void TimeSeriesCodecTransformsAndRoundTripsBitStreams()
        {
            long[] timestamps = new long[] { 1000, 1010, 1021, 1031, 1045 };
            long[] deltaOfDelta = TimeSeriesCodec.DeltaOfDelta(timestamps);
            Assert.Equal(new long[] { 1000, 10, 1, -1, 4 }, deltaOfDelta);
            Assert.Equal(timestamps, TimeSeriesCodec.InverseDeltaOfDelta(deltaOfDelta));

            ByteArrayBitOutputStream deltaOutput = new ByteArrayBitOutputStream();
            TimeSeriesCodec.WriteDeltaOfDelta(deltaOutput, timestamps);
            long[] decodedTimestamps = TimeSeriesCodec.ReadDeltaOfDelta(new ByteArrayBitInputStream(deltaOutput.ToByteArray()));
            Assert.Equal(timestamps, decodedTimestamps);

            double[] doubles = new double[] { 0.0, -0.0, 1.0, 1.0, Math.PI, -2.25, 1e100 };
            ByteArrayBitOutputStream xorOutput = new ByteArrayBitOutputStream();
            TimeSeriesCodec.WriteXorDoubles(xorOutput, doubles);
            double[] decodedDoubles = TimeSeriesCodec.ReadXorDoubles(new ByteArrayBitInputStream(xorOutput.ToByteArray()));
            Assert.Equal(doubles.Length, decodedDoubles.Length);
            for (int index = 0; index < doubles.Length; index++)
            {
                Assert.Equal(BitConverter.DoubleToInt64Bits(doubles[index]), BitConverter.DoubleToInt64Bits(decodedDoubles[index]));
            }

            ByteArrayBitOutputStream emptyOutput = new ByteArrayBitOutputStream();
            TimeSeriesCodec.WriteXorDoubles(emptyOutput, new double[0]);
            Assert.Empty(TimeSeriesCodec.ReadXorDoubles(new ByteArrayBitInputStream(emptyOutput.ToByteArray())));
            Assert.Throws<ArgumentNullException>(delegate { TimeSeriesCodec.WriteDeltaOfDelta(null, timestamps); });
        }

        private static void AssertClose(double[] expected, double[] actual, double tolerance)
        {
            Assert.Equal(expected.Length, actual.Length);
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.True(
                    Math.Abs(expected[index] - actual[index]) <= tolerance,
                    "Mismatch at index " + index + ": expected " + expected[index] + " actual " + actual[index]);
            }
        }

        private sealed class TestBitmap : IRoaringBitmapLike
        {
            private readonly int[] values;

            public TestBitmap(int[] values)
            {
                this.values = values;
            }

            public int[] ToArray()
            {
                return (int[])values.Clone();
            }

            public bool Contains(int value)
            {
                for (int index = 0; index < values.Length; index++)
                {
                    if (values[index] == value)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private sealed class ZeroAcceleration : SymplecticIntegrator.IAcceleration
        {
            public double Accelerate(int step, int dimension, double[] positions)
            {
                return 0.0;
            }
        }
    }
}
