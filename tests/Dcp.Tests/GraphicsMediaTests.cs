using System;
using System.Text;
using Dcp;
using Dcp.Audio;
using Dcp.Graphics;
using Dcp.IO;
using Dcp.Radio;
using Dcp.Video;
using Xunit;

namespace Dcp.Tests
{
    public sealed class GraphicsMediaTests
    {
        private static void AssertClose(double actual, double expected, double tolerance)
        {
            Assert.True(
                Math.Abs(actual - expected) <= tolerance,
                "Expected " + expected + " got " + actual);
        }

        private static string HexOf(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static void WriteBigEndianFloat(IBitOutputStream output, double value)
        {
            byte[] bytes = BitConverter.GetBytes((float)value);
            if (BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }

            output.WriteBytes(bytes, 0, bytes.Length);
        }

        private static double ReadBigEndianFloat(IBitInputStream input)
        {
            byte[] bytes = new byte[4];
            input.ReadBytes(bytes, 0, 4);
            if (BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }

            return BitConverter.ToSingle(bytes, 0);
        }

        [Fact]
        public void MortonBlendshapeAndSupportKnownValues()
        {
            int[][] points = new int[][]
            {
                new int[] { 0, 0, 0 },
                new int[] { 1, 0, 0 },
                new int[] { 0, 1, 0 },
                new int[] { 0, 0, 1 },
                new int[] { (1 << 21) - 1, (1 << 20) - 1, (1 << 19) - 1 }
            };
            for (int index = 0; index < points.Length; index++)
            {
                int[] point = points[index];
                long code = Morton3D.Encode(point[0], point[1], point[2]);
                Assert.Equal(point, Morton3D.Decode(code));
            }

            Assert.Equal(0L, Morton3D.Encode(0, 0, 0));
            Assert.Equal(7L, Morton3D.Encode(1, 1, 1));
            long maximumCode = Morton3D.Encode(points[4][0], points[4][1], points[4][2]);
            Assert.Equal(0x17ffffffU, (uint)(maximumCode >> 32));
            Assert.Equal(0xffffffffU, (uint)maximumCode);
            Assert.Equal(new int[] { 2047, 2047, 1023 }, Morton3D.Decode(0U, uint.MaxValue));
            Assert.Equal(new int[] { 0, 1, 2 }, Morton3D.SortOrder(new int[] { 0, 0, 0 }, new int[] { 0, 0, 0 }, new int[] { 0, 0, 0 }));

            int[][] groups = new int[][] { new int[] { 0, 1 }, new int[] { 2, 3, 4 } };
            Assert.True(BlendshapeMask.IsValid(0, groups));
            Assert.True(BlendshapeMask.IsValid((1 << 0) | (1 << 4), groups));
            Assert.False(BlendshapeMask.IsValid((1 << 0) | (1 << 1), groups));
            Assert.Equal((1 << 0) | (1 << 2), BlendshapeMask.Enforce((1 << 0) | (1 << 1) | (1 << 2) | (1 << 4), groups));
            Assert.Equal((1 << 0) | (1 << 2), BlendshapeMask.Combine(1 << 0, (1 << 1) | (1 << 2), groups));

            Assert.Equal((double)(float)0.6, GraphicsSupport.ToFloat32(0.6));
            Assert.True(GraphicsSupport.IsIntegerNumber(3.0));
            Assert.False(GraphicsSupport.IsIntegerNumber(3.5));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Morton3D.Encode(-1, 0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Morton3D.Encode(1 << 21, 0, 0); });
            Assert.Throws<ArgumentException>(delegate { Morton3D.SortOrder(new int[] { 0 }, new int[] { 0, 1 }, new int[] { 0 }); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BlendshapeMask.IsValid(-1, groups); });
            Assert.Throws<ArgumentException>(delegate { BlendshapeMask.IsValid(0, new int[][] { new int[] { 1, 1 } }); });
        }

        [Fact]
        public void OctahedralAndQuaternionKnownValuesAndTransforms()
        {
            double[][] normals = new double[][]
            {
                new double[] { 0, 0, 1 },
                new double[] { 0, 0, -1 },
                new double[] { 1, 0, 0 },
                new double[] { -1, 0, 0 },
                new double[] { 0, 1, 0 },
                new double[] { 0, -1, 0 },
                new double[] { 0.48, -0.64, 0.6 },
                new double[] { -0.3, 0.4, -0.8660254 },
                new double[] { 0, 0, 0 }
            };
            int[] expectedPacked = new int[]
            {
                524800, 1048575, 525311, 524288, 1048064, 512, 329358, 947331, 524800
            };
            for (int index = 0; index < normals.Length; index++)
            {
                double[] normal = normals[index];
                int packed = OctahedralNormal.Pack(normal[0], normal[1], normal[2], 10);
                Assert.Equal(expectedPacked[index], packed);
                double[] unpacked = OctahedralNormal.Unpack(packed, 10);
                if (index < 8)
                {
                    double dot = (unpacked[0] * normal[0]) + (unpacked[1] * normal[1]) + (unpacked[2] * normal[2]);
                    Assert.True(dot > 0.999, "normal dot " + dot);
                }
                else
                {
                    AssertClose(unpacked[2], 1.0, 0.01);
                }
            }

            int[] bitsValues = new int[] { 2, 8, 15 };
            for (int b = 0; b < bitsValues.Length; b++)
            {
                int bits = bitsValues[b];
                int packed = OctahedralNormal.Pack(0.48, -0.64, 0.6, bits);
                Assert.Equal(0, packed >> (2 * bits));
                double[] unpacked = OctahedralNormal.Unpack(packed, bits);
                double norm = Math.Sqrt((unpacked[0] * unpacked[0]) + (unpacked[1] * unpacked[1]) + (unpacked[2] * unpacked[2]));
                AssertClose(norm, 1.0, 1e-6);
            }

            Assert.Equal(OctahedralNormal.DefaultBits, 10);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { OctahedralNormal.Pack(0, 0, 1, 1); });
            Assert.Throws<ArgumentException>(delegate { OctahedralNormal.Pack(double.NaN, 0, 1, 8); });

            double[][] quaternions = new double[][]
            {
                new double[] { 0, 0, 0, 1 },
                new double[] { 0, 0, 0, -1 },
                new double[] { 0.5, 0.5, 0.5, 0.5 },
                new double[] { 0.1, -0.3, 0.7, -0.5 },
                new double[] { -0.7071, 0.7071, 0, 0 },
                new double[] { 0, 0, 0.999, 0.04 }
            };
            uint[] expectedQuaternionPacked = new uint[]
            {
                2149582851U, 2149582851U, 3665206692U, 491862330U, 2149580800U, 2267023362U
            };
            for (int index = 0; index < quaternions.Length; index++)
            {
                double[] q = quaternions[index];
                double norm = Math.Sqrt((q[0] * q[0]) + (q[1] * q[1]) + (q[2] * q[2]) + (q[3] * q[3]));
                int packed = SmallestThreeQuaternion.Pack(q[0] / norm, q[1] / norm, q[2] / norm, q[3] / norm);
                Assert.Equal(expectedQuaternionPacked[index], unchecked((uint)packed));
                double[] unpacked = SmallestThreeQuaternion.Unpack(packed);
                double dot = Math.Abs((unpacked[0] * q[0]) + (unpacked[1] * q[1]) + (unpacked[2] * q[2]) + (unpacked[3] * q[3])) / norm;
                Assert.True(dot > 0.995, "quaternion dot " + dot);
                double unpackedNorm = Math.Sqrt((unpacked[0] * unpacked[0]) + (unpacked[1] * unpacked[1]) + (unpacked[2] * unpacked[2]) + (unpacked[3] * unpacked[3]));
                AssertClose(unpackedNorm, 1.0, 0.01);
            }

            double[] identity = new double[] { 0, 0, 0, 1 };
            double[] rotation = new double[] { 0, Math.Sin(Math.PI / 4.0), 0, Math.Cos(Math.PI / 4.0) };
            double[] half = QuaternionSpline.Slerp(identity, rotation, 0.5);
            AssertClose(Math.Sqrt((half[0] * half[0]) + (half[1] * half[1]) + (half[2] * half[2]) + (half[3] * half[3])), 1.0, 1e-5);
            Assert.True(half[1] > 0 && half[3] > 0);
            AssertClose(half[1], 0.3826834323650898, 1e-5);
            AssertClose(half[3], 0.9238795325112867, 1e-5);
            Assert.Throws<ArgumentException>(delegate { QuaternionSpline.Slerp(identity, rotation, 1.1); });

            double[][] streamQuaternions = new double[][]
            {
                new double[] { 0, 0, 0, 1 },
                new double[] { 0.2, -0.4, 0.6, 0.66 },
                new double[] { 0.5, 0.5, 0.5, 0.5 }
            };
            ByteArrayBitOutputStream inputOutput = new ByteArrayBitOutputStream();
            for (int q = 0; q < streamQuaternions.Length; q++)
            {
                for (int component = 0; component < 4; component++)
                {
                    WriteBigEndianFloat(inputOutput, streamQuaternions[q][component]);
                }
            }

            byte[] inputBytes = inputOutput.ToByteArray();
            SmallestThreeQuaternionTransform quaternionTransform = new SmallestThreeQuaternionTransform();
            ByteArrayBitOutputStream packedOutput = new ByteArrayBitOutputStream();
            quaternionTransform.Forward(packedOutput, new ByteArrayBitInputStream(inputBytes), streamQuaternions.Length);
            byte[] packedBytes = packedOutput.ToByteArray();
            Assert.Equal(streamQuaternions.Length * 4, packedBytes.Length);
            ByteArrayBitOutputStream restoredOutput = new ByteArrayBitOutputStream();
            quaternionTransform.Inverse(restoredOutput, new ByteArrayBitInputStream(packedBytes), streamQuaternions.Length);
            ByteArrayBitInputStream originalReader = new ByteArrayBitInputStream(inputBytes);
            ByteArrayBitInputStream restoredReader = new ByteArrayBitInputStream(restoredOutput.ToByteArray());
            for (int q = 0; q < streamQuaternions.Length; q++)
            {
                double dot = 0.0;
                for (int component = 0; component < 4; component++)
                {
                    dot += ReadBigEndianFloat(originalReader) * ReadBigEndianFloat(restoredReader);
                }

                Assert.True(Math.Abs(dot) > 0.995, "transform quaternion dot " + dot);
            }

            Assert.Throws<ArgumentException>(delegate
            {
                quaternionTransform.Forward(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(new byte[1]), -1);
            });

            ByteArrayBitOutputStream normalOutput = new ByteArrayBitOutputStream();
            for (int n = 0; n < 3; n++)
            {
                for (int component = 0; component < 3; component++)
                {
                    WriteBigEndianFloat(normalOutput, normals[n][component]);
                }
            }

            byte[] normalBytes = normalOutput.ToByteArray();
            OctahedralNormalTransform normalTransform = new OctahedralNormalTransform();
            Assert.Equal(10, normalTransform.BitsPerComponent);
            ByteArrayBitOutputStream normalPackedOutput = new ByteArrayBitOutputStream();
            normalTransform.Forward(normalPackedOutput, new ByteArrayBitInputStream(normalBytes), 3);
            byte[] normalPacked = normalPackedOutput.ToByteArray();
            Assert.Equal(3 * 4, normalPacked.Length);
            ByteArrayBitOutputStream normalRestored = new ByteArrayBitOutputStream();
            normalTransform.Inverse(normalRestored, new ByteArrayBitInputStream(normalPacked), 3);
            ByteArrayBitInputStream normalOriginalReader = new ByteArrayBitInputStream(normalBytes);
            ByteArrayBitInputStream normalRestoredReader = new ByteArrayBitInputStream(normalRestored.ToByteArray());
            for (int n = 0; n < 3; n++)
            {
                double dot = 0.0;
                for (int component = 0; component < 3; component++)
                {
                    dot += ReadBigEndianFloat(normalOriginalReader) * ReadBigEndianFloat(normalRestoredReader);
                }

                Assert.True(dot > 0.995, "transform normal dot " + dot);
            }

            Assert.Throws<ArgumentOutOfRangeException>(delegate { new OctahedralNormalTransform(1); });
        }

        [Fact]
        public void SplatLodAtlasMeshletAndGeometryHelpers()
        {
            GaussianSplatLod.Splat[] splats = new GaussianSplatLod.Splat[]
            {
                new GaussianSplatLod.Splat(new double[] { 3, 0, 1 }, new double[] { 1, 1, 1 }, 1, 0.5, new double[] { 1, 2, 3 }),
                new GaussianSplatLod.Splat(new double[] { 0, 0, 0 }, new double[] { 2, 2, 2 }, 2, 0.8, new double[] { 2, 4, 6 }),
                new GaussianSplatLod.Splat(new double[] { 1, 2, 3 }, new double[] { 3, 3, 3 }, 3, 0.3, new double[] { 3, 6, 9 }),
                new GaussianSplatLod.Splat(new double[] { 2, 1, 2 }, new double[] { 4, 4, 4 }, 4, 0.9, new double[] { 4, 8, 12 })
            };
            GaussianSplatLod.Splat[] sorted = GaussianSplatLod.SortByMorton(splats);
            Assert.Equal(4, sorted.Length);
            Assert.Equal(new double[] { 0, 0, 0 }, sorted[0].Position());
            GaussianSplatLod.Cluster[] clusters = GaussianSplatLod.BuildClusters(splats, 2);
            Assert.Equal(2, clusters.Length);
            for (int clusterIndex = 0; clusterIndex < clusters.Length; clusterIndex++)
            {
                GaussianSplatLod.Cluster cluster = clusters[clusterIndex];
                Assert.Equal(2, cluster.ChildCount());
                double[][] reconstructed = cluster.ReconstructChildPositions();
                GaussianSplatLod.Splat[] children = cluster.Children();
                for (int child = 0; child < children.Length; child++)
                {
                    Assert.Equal(children[child].Position(), reconstructed[child]);
                }

                Assert.Equal(3, cluster.PositionResiduals()[0].Length);
                Assert.Equal(3, cluster.Parent().SphericalHarmonics().Length);
            }

            SplatAttributeAtlas direct = SplatAttributeAtlas.FromSplats(new GaussianSplatLod.Splat[]
            {
                new GaussianSplatLod.Splat(new double[] { 1, 2, 3 }, new double[] { 0.1, 0.2, 0.3 }, 1, 0.5, new double[] { 1, 2, 3 }),
                new GaussianSplatLod.Splat(new double[] { 2, 3, 4 }, new double[] { 0.4, 0.5, 0.6 }, 2, 0.7, new double[] { 4, 5, 6 }),
                new GaussianSplatLod.Splat(new double[] { 3, 4, 5 }, new double[] { 0.7, 0.8, 0.9 }, 3, 0.9, new double[] { 7, 8, 9 })
            });
            Assert.Equal(2, direct.Width());
            Assert.Equal(2, direct.Height());
            Assert.Equal(10, direct.Channels());
            Assert.Equal(new double[] { 1, 2, 3, 0 }, direct.Plane(0));
            Assert.Equal(new double[] { 1, 4, 7, 0 }, direct.Plane(7));
            SplatAttributeAtlas forward = direct.WaveletForward();
            double[] forwardPlane = forward.Plane(0);
            AssertClose(forwardPlane[0], 0.5, 1e-6);
            AssertClose(forwardPlane[1], 2.5, 1e-6);
            AssertClose(forwardPlane[2], 0.0, 1e-6);
            AssertClose(forwardPlane[3], -2.0, 1e-6);
            SplatAttributeAtlas inverse = forward.WaveletInverse();
            for (int channel = 0; channel < direct.Channels(); channel++)
            {
                double[] original = direct.Plane(channel);
                double[] restored = inverse.Plane(channel);
                for (int index = 0; index < original.Length; index++)
                {
                    AssertClose(restored[index], original[index], 1e-4);
                }
            }

            SplatAttributeAtlas odd = new SplatAttributeAtlas(1, 1, 1, new double[][] { new double[] { 7 } });
            Assert.Equal(new double[] { 7 }, odd.WaveletForward().Plane(0));

            int[] globalIndices = new int[] { 10, 11, 10, 12 };
            double[] globalPositions = new double[13 * 3];
            for (int vertex = 0; vertex < 13; vertex++)
            {
                globalPositions[vertex * 3] = vertex;
                globalPositions[(vertex * 3) + 1] = vertex * 2.0;
                globalPositions[(vertex * 3) + 2] = vertex * -1.0;
            }

            MeshletClusterPage page = MeshletClusterPage.Build(3, 4, globalIndices, globalPositions);
            Assert.Equal(3, page.PageId());
            Assert.Equal(3, page.VertexCount());
            Assert.Equal(new int[] { 0, 1, 0, 2 }, page.LocalIndices());
            Assert.Equal(new int[] { 0, 1, 0, 2 }, page.Predictors());
            Assert.Equal(new double[] { 11, 22, -11 }, page.Position(1));
            Assert.Equal(new double[] { 12, 24, -12 }, page.Position(2));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { MeshletClusterPage.Build(-1, 4, globalIndices, globalPositions); });
            Assert.Throws<ArgumentException>(delegate { MeshletClusterPage.Build(0, 1, new int[] { 0, 1 }, globalPositions); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { page.Position(3); });

            int[] selectors = new int[16];
            for (int index = 0; index < 16; index++)
            {
                selectors[index] = index % 4;
            }

            TextureBlockTranscoder block = new TextureBlockTranscoder(0xf800, 0x07e0, selectors);
            byte[] payload = block.Transcode(TextureBlockFormat.BC7);
            Assert.Equal(9, payload.Length);
            Assert.Equal(new byte[] { 1, 0xf8, 0x00, 0x07, 0xe0, 0xe4, 0xe4, 0xe4, 0xe4 }, payload);
            TextureBlockTranscoder restoredBlock = TextureBlockTranscoder.FromTranscoded(payload);
            Assert.Equal(block.Endpoint0(), restoredBlock.Endpoint0());
            Assert.Equal(block.Endpoint1(), restoredBlock.Endpoint1());
            Assert.Equal(selectors, restoredBlock.Selectors());
            Assert.Equal(2, block.Transcode("ASTC")[0]);
            Assert.Equal(3, block.Transcode(3)[0]);
            Assert.Equal("ETC2", TextureBlockFormat.ValueOf("ETC2").ToString());
            Assert.Throws<ArgumentException>(delegate { TextureBlockTranscoder.FromTranscoded(new byte[8]); });

            byte[] delta = VirtualTextureMipDelta.Delta(new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 5, 3, 6 });
            Assert.Equal(new byte[] { 0, 7, 0, 2 }, delta);
            Assert.Equal(new byte[] { 1, 5, 3, 6 }, VirtualTextureMipDelta.Apply(new byte[] { 1, 2, 3, 4 }, delta));
            Assert.Throws<ArgumentException>(delegate { VirtualTextureMipDelta.Delta(new byte[] { 1 }, new byte[] { 1, 2 }); });

            double[] identity = PoseSpaceDeformation.Identity();
            Assert.Equal(new double[] { 2, 3, 4 }, PoseSpaceDeformation.TransformPoint(identity, 2, 3, 4));
            double[] translation = new double[] { 1, 0, 0, 10, 0, 1, 0, 20, 0, 0, 1, 30, 0, 0, 0, 1 };
            double[] mixed = PoseSpaceDeformation.BlendMatrices(
                new double[][] { identity, translation },
                new double[] { 0.5, 0.5 });
            double[] transformed = PoseSpaceDeformation.TransformPoint(mixed, 1, 1, 1);
            AssertClose(transformed[0], 6.0, 1e-5);
            AssertClose(transformed[1], 11.0, 1e-5);
            AssertClose(transformed[2], 16.0, 1e-5);
            double[] perspective = new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0 };
            Assert.Throws<ArgumentException>(delegate { PoseSpaceDeformation.TransformPoint(perspective, 0, 0, 0); });
        }

        [Fact]
        public void MotionMatchingAndSphericalHarmonicsKnownValues()
        {
            MotionMatchingIndex index = new MotionMatchingIndex(new double[][]
            {
                new double[] { 0, 0 },
                new double[] { 1, 0 },
                new double[] { 4, 5 },
                new double[] { 1, 1 }
            });
            Assert.Equal(4, index.Size());
            Assert.Equal(2, index.Dimensions());
            MotionMatchingIndex.Match nearest = index.FindNearest(new double[] { 0.9, 0.1 });
            Assert.Equal(1, nearest.Index());
            AssertClose(nearest.Distance(), Math.Sqrt(0.02), 1e-6);
            Assert.Equal(0, index.FindNearest(new double[] { 0.5, 0 }).Index());
            Assert.Throws<ArgumentException>(delegate { index.FindNearest(new double[] { 1 }); });

            SphericalHarmonicProbe constantProbe = new SphericalHarmonicProbe(new double[] { 1, 0, 0, 0, 0, 0, 0, 0, 0 });
            AssertClose(constantProbe.Evaluate(0, 0, 1), 0.28209479177387814, 1e-12);
            SphericalHarmonicProbe directionalProbe = new SphericalHarmonicProbe(new double[] { 0, 0, 0, 1, 0, 0, 0, 0, 0 });
            double alongX = directionalProbe.Evaluate(1, 0, 0);
            double opposite = directionalProbe.Evaluate(-1, 0, 0);
            AssertClose(alongX, -opposite, 1e-12);
            AssertClose(alongX, 0.4886025119029199, 1e-12);
            double[] coefficients = constantProbe.Coefficients();
            coefficients[0] = 99;
            Assert.Equal(1.0, constantProbe.Coefficients()[0]);
            Assert.Equal(9, SphericalHarmonicProbe.CoefficientCount);
            Assert.Throws<ArgumentException>(delegate { new SphericalHarmonicProbe(new double[8]); });
            Assert.Throws<ArgumentException>(delegate { directionalProbe.Evaluate(0, 0, 0); });
        }

        [Fact]
        public void FilmGrainAndLatentTemporalConditioningKnownValues()
        {
            FilmGrainSideChannel grain = new FilmGrainSideChannel(100, 64, 42);
            Assert.Equal(100, grain.Intensity());
            Assert.Equal(64, grain.Correlation());
            Assert.Equal(42L, grain.Seed());
            int[] expected = new int[]
            {
                145, 120, 117, 144, 153, 142, 135, 151, 121, 121, 149, 150, 106, 103, 99, 155
            };
            Assert.Equal(expected, grain.Generate(16));
            Assert.Equal(expected, grain.Generate(16));
            int[] silent = new FilmGrainSideChannel(0, 64, 1).Generate(4);
            Assert.Equal(new int[] { 128, 128, 128, 128 }, silent);
            Assert.Empty(grain.Generate(0));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new FilmGrainSideChannel(-1, 0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new FilmGrainSideChannel(0, 256, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { grain.Generate(-1); });

            short[] frames = new short[32];
            for (int frame = 0; frame < 16; frame++)
            {
                frames[frame * 2] = (short)(frame * 100);
                frames[(frame * 2) + 1] = (short)(frame * -50);
            }

            int[] latent = LatentTemporalConditioner.Downsample8(frames, 2);
            Assert.Equal(4, latent.Length);
            Assert.Equal(350, latent[0]);
            Assert.Equal(-175, latent[1]);
            short[] expanded = LatentTemporalConditioner.Upsample8(latent, 16, 2);
            Assert.Equal(frames.Length, expanded.Length);
            for (int frame = 0; frame < 16; frame++)
            {
                Assert.Equal(latent[(frame / 8) * 2], expanded[frame * 2]);
            }

            short[] inter = new short[] { 1, 1, 2, 2, 3, 3 };
            short[] intra = new short[] { 9, 9, 8, 8, 7, 7 };
            Assert.Equal(
                new short[] { 9, 9, 2, 2, 7, 7 },
                LatentTemporalConditioner.BlendRefresh(inter, intra, 2, new bool[] { true, false, true }));
            Assert.Throws<ArgumentNullException>(delegate { LatentTemporalConditioner.Downsample8(null, 2); });
            Assert.Throws<ArgumentException>(delegate { LatentTemporalConditioner.Downsample8(new short[3], 2); });
            Assert.Throws<ArgumentException>(delegate { LatentTemporalConditioner.Upsample8(new int[0], 8, 2); });
            Assert.Throws<ArgumentException>(delegate { LatentTemporalConditioner.BlendRefresh(inter, intra, 2, new bool[] { true, false }); });
        }

        [Fact]
        public void FactorizedAndSemanticAudioRvqRoundTrips()
        {
            double[][][] codebooks = new double[][][]
            {
                new double[][] { new double[] { 1, 0 }, new double[] { 0, 1 } },
                new double[][] { new double[] { 0.5, 0.5 }, new double[] { -0.5, 0.5 } }
            };
            FactorizedRvqResult result = FactorizedRvq.Quantize(new double[] { 1.25, 0.75 }, codebooks);
            Assert.Equal(new int[] { 0, 0 }, result.Indices());
            Assert.Equal(new double[] { 1.5, 0.5 }, result.Reconstruction());
            Assert.Equal(new double[] { 1.5, 0.5 }, FactorizedRvq.Reconstruct(result.Indices(), codebooks));
            FactorizedRvqResult exact = FactorizedRvq.Quantize(new double[] { 1.0, 0.0 }, codebooks);
            Assert.Equal(new int[] { 0, FactorizedRvq.Skip }, exact.Indices());
            Assert.Equal(new double[] { 1.0, 0.0 }, exact.Reconstruction());
            double[] normalized = FactorizedRvq.Normalize(new double[] { 3, 4 });
            AssertClose(normalized[0], 0.6, 1e-6);
            AssertClose(normalized[1], 0.8, 1e-6);
            Assert.Throws<ArgumentException>(delegate { FactorizedRvq.Normalize(new double[] { 0, 0 }); });
            Assert.Throws<ArgumentException>(delegate { FactorizedRvq.Quantize(new double[] { 1, 0 }, new double[][][] { null }); });

            double[][] semantic = new double[][]
            {
                new double[] { 1.0, 0.0 },
                new double[] { 0.0, 1.0 }
            };
            double[][][][] scales = new double[][][][]
            {
                new double[][][] { new double[][] { new double[] { 0.5, 0.5 } } },
                new double[][][] { new double[][] { new double[] { 0.25, 0.25 } } }
            };
            double[] vector = new double[] { 1.75, 0.75 };
            SemanticAudioRvqFrame frame = SemanticAudioRvq.QuantizeFrame(vector, semantic, scales);
            Assert.Equal(2, frame.Dimension());
            Assert.Equal(0, frame.SemanticIndex());
            Assert.Equal(new int[] { 0 }, frame.ScaleIndices()[0]);
            Assert.Equal(new int[] { 0 }, frame.ScaleIndices()[1]);
            double[][] prefixes = SemanticAudioRvq.ProgressiveReconstruction(frame, semantic, scales);
            Assert.Equal(new double[] { 1.0, 0.0 }, prefixes[0]);
            Assert.Equal(new double[] { 1.5, 0.5 }, prefixes[1]);
            Assert.Equal(new double[] { 1.75, 0.75 }, prefixes[2]);
            Assert.Equal(vector, SemanticAudioRvq.Reconstruct(frame, semantic, scales));

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            SemanticAudioRvq.WriteFrame(output, frame);
            byte[] encoded = output.ToByteArray();
            Assert.Equal("0002000002010000010000", HexOf(encoded));
            SemanticAudioRvqFrame decoded = SemanticAudioRvq.ReadFrame(new ByteArrayBitInputStream(encoded));
            Assert.Equal(frame.Dimension(), decoded.Dimension());
            Assert.Equal(frame.SemanticIndex(), decoded.SemanticIndex());
            Assert.Equal(new int[] { 0 }, decoded.ScaleIndices()[0]);
            Assert.Equal(new int[] { 0 }, decoded.ScaleIndices()[1]);
            Assert.Equal(vector, SemanticAudioRvq.Reconstruct(decoded, semantic, scales));

            SemanticAudioRvqFrame exactFrame = SemanticAudioRvq.QuantizeFrame(new double[] { 1.0, 0.0 }, semantic, scales);
            Assert.Equal(FactorizedRvq.Skip, exactFrame.ScaleIndices()[0][0]);
            Assert.Equal(FactorizedRvq.Skip, exactFrame.ScaleIndices()[1][0]);
            Assert.Equal(new double[] { 1.0, 0.0 }, SemanticAudioRvq.Reconstruct(exactFrame, semantic, scales));
            ByteArrayBitOutputStream exactOutput = new ByteArrayBitOutputStream();
            SemanticAudioRvq.WriteFrame(exactOutput, exactFrame);
            SemanticAudioRvqFrame exactDecoded = SemanticAudioRvq.ReadFrame(new ByteArrayBitInputStream(exactOutput.ToByteArray()));
            Assert.Equal(FactorizedRvq.Skip, exactDecoded.ScaleIndices()[0][0]);

            ProgressiveHint semanticOnly = new ProgressiveHint(2, ProgressiveHint.Unbounded, 0);
            ProgressiveHint firstScale = new ProgressiveHint(2, ProgressiveHint.Unbounded, 1);
            Assert.Single(SemanticAudioRvq.ProgressiveReconstruction(frame, semantic, scales, semanticOnly));
            Assert.Equal(2, SemanticAudioRvq.ProgressiveReconstruction(frame, semantic, scales, firstScale).Length);
            Assert.Equal(new double[] { 1.0, 0.0 }, SemanticAudioRvq.Reconstruct(frame, semantic, scales, semanticOnly));
            SemanticAudioRvqFrame prefix = SemanticAudioRvq.ReadFrame(new ByteArrayBitInputStream(encoded), firstScale);
            Assert.Single(prefix.ScaleIndices());
            Assert.Equal(new int[] { 0 }, prefix.ScaleIndices()[0]);
            ByteArrayBitOutputStream prefixOutput = new ByteArrayBitOutputStream();
            SemanticAudioRvq.WriteFrame(prefixOutput, frame, firstScale);
            SemanticAudioRvqFrame prefixRead = SemanticAudioRvq.ReadFrame(new ByteArrayBitInputStream(prefixOutput.ToByteArray()));
            Assert.Single(prefixRead.ScaleIndices());
            SemanticAudioRvqFrame semanticFrame = SemanticAudioRvq.ReadFrame(new ByteArrayBitInputStream(prefixOutput.ToByteArray()), semanticOnly);
            Assert.Empty(semanticFrame.ScaleIndices());
            Assert.Equal(new double[] { 1.0, 0.0 }, SemanticAudioRvq.Reconstruct(semanticFrame, semantic, scales));
            Assert.Throws<ArgumentNullException>(delegate { SemanticAudioRvq.WriteFrame(null, frame); });
            Assert.Throws<ArgumentNullException>(delegate { SemanticAudioRvq.WriteFrame(new ByteArrayBitOutputStream(), null); });
            Assert.Throws<ArgumentNullException>(delegate { SemanticAudioRvq.ReadFrame(null); });
            Assert.Throws<ArgumentNullException>(delegate { SemanticAudioRvq.ProgressiveReconstruction(frame, semantic, scales, null); });
        }

        [Fact]
        public void SinusoidalVocoderAnalyzesSynthesizesAndFrames()
        {
            ByteArrayBitOutputStream wireOutput = new ByteArrayBitOutputStream();
            SinusoidalVocoder.EncodeTo(
                wireOutput,
                new SinusoidalVocoderFrame(
                    8000,
                    16,
                    new SinusoidalVocoderSinusoid[] { new SinusoidalVocoderSinusoid(100, 1000, 0) }));
            byte[] wire = wireOutput.ToByteArray();
            Assert.Equal("00001f4000000010010064000027108000", HexOf(wire));
            SinusoidalVocoderFrame wireDecoded = SinusoidalVocoder.DecodeFrom(new ByteArrayBitInputStream(wire));
            Assert.Equal(8000, wireDecoded.SampleRate());
            Assert.Equal(16, wireDecoded.SampleCount());
            Assert.Single(wireDecoded.Sinusoids());
            AssertClose(wireDecoded.Sinusoids()[0].FrequencyHz(), 1000.0, 1e-9);

            int sampleRate = 8000;
            int frameLength = 256;
            double[] frequencies = new double[]
            {
                (14.0 * sampleRate) / frameLength,
                (35.0 * sampleRate) / frameLength,
                (54.0 * sampleRate) / frameLength
            };
            double[] amplitudes = new double[] { 12000.0, 6000.0, 3000.0 };
            double[] phases = new double[] { 0.3, -0.7, 1.1 };
            short[] samples = new short[frameLength];
            for (int sample = 0; sample < frameLength; sample++)
            {
                double value = 0.0;
                for (int tone = 0; tone < frequencies.Length; tone++)
                {
                    value += amplitudes[tone] * Math.Sin(
                        ((2.0 * Math.PI * frequencies[tone] * sample) / sampleRate) + phases[tone]);
                }

                samples[sample] = (short)Math.Floor(value + 0.5);
            }

            SinusoidalVocoderFrame frame = SinusoidalVocoder.Analyze(samples, sampleRate, frequencies.Length);
            Assert.Equal(frameLength, frame.SampleCount());
            Assert.Equal(sampleRate, frame.SampleRate());
            Assert.Equal(frequencies.Length, frame.Sinusoids().Length);
            bool[] matched = new bool[frequencies.Length];
            SinusoidalVocoderSinusoid[] sinusoids = frame.Sinusoids();
            for (int index = 0; index < sinusoids.Length; index++)
            {
                for (int tone = 0; tone < frequencies.Length; tone++)
                {
                    if (!matched[tone] && Math.Abs(sinusoids[index].FrequencyHz() - frequencies[tone]) < 1.0)
                    {
                        matched[tone] = true;
                        Assert.True(Math.Abs(sinusoids[index].Amplitude() - amplitudes[tone]) <= 50.0);
                        break;
                    }
                }
            }

            for (int tone = 0; tone < matched.Length; tone++)
            {
                Assert.True(matched[tone]);
            }

            short[] synthesized = SinusoidalVocoder.Synthesize(frame);
            Assert.True(SignalToNoise(samples, synthesized) > 25.0, "vocoder synthesis SNR");
            ByteArrayBitOutputStream encodedOutput = new ByteArrayBitOutputStream();
            SinusoidalVocoder.EncodeTo(encodedOutput, frame);
            SinusoidalVocoderFrame decoded = SinusoidalVocoder.DecodeFrom(
                new ByteArrayBitInputStream(encodedOutput.ToByteArray()));
            Assert.Equal(sampleRate, decoded.SampleRate());
            Assert.Equal(frameLength, decoded.SampleCount());
            Assert.Equal(frequencies.Length, decoded.Sinusoids().Length);
            Assert.True(SignalToNoise(samples, SinusoidalVocoder.Synthesize(decoded)) > 20.0, "vocoder coded SNR");
            Assert.Throws<ArgumentException>(delegate { SinusoidalVocoder.Analyze(new short[0], 8000, 3); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { SinusoidalVocoder.Analyze(new short[32], 8000, 0); });
            Assert.Throws<ArgumentNullException>(delegate { SinusoidalVocoder.Synthesize(null); });
            Assert.Throws<ArgumentException>(delegate { new SinusoidalVocoderSinusoid(-1, 1, 0); });
            Assert.Throws<ArgumentException>(delegate { new SinusoidalVocoderSinusoid(1, 1, double.NaN); });
        }

        private static double SignalToNoise(short[] expected, short[] actual)
        {
            double signal = 0.0;
            double noise = 0.0;
            for (int index = 0; index < expected.Length; index++)
            {
                signal += expected[index] * expected[index];
                double difference = expected[index] - actual[index];
                noise += difference * difference;
            }

            if (noise == 0.0)
            {
                return 99.0;
            }

            return 10.0 * Math.Log10(signal / noise);
        }

        [Fact]
        public void AprsFt8CrcAndFt8LdpcKnownVectors()
        {
            Assert.Equal("!!!!", AprsBase91.Encode(0, 4));
            Assert.Equal(0L, AprsBase91.Decode("!!!!"));
            int[] values = new int[] { 1, 90, 91, 123456, 753570 };
            for (int index = 0; index < values.Length; index++)
            {
                string encoded = AprsBase91.Encode(values[index], 4);
                Assert.Equal(4, encoded.Length);
                Assert.Equal(values[index], AprsBase91.Decode(encoded));
            }

            Assert.Equal("!!!!\"ilI\"", AprsBase91.Encode(123456789, 9));
            Assert.Equal(123456789L, AprsBase91.Decode("!!!!\"ilI\""));
            Assert.Equal(0L, AprsBase91.Decode("!!!!!"));
            Assert.Equal(0L, AprsBase91.Decode("!!!!!!!!!!"));
            long large = (5L * 4294967296L) + 0xf5e100ffL;
            string encodedLarge = AprsBase91.Encode(large, 9);
            Assert.Equal(large, AprsBase91.Decode(encodedLarge));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { AprsBase91.Encode(-1, 4); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { AprsBase91.Encode(0, 10); });
            Assert.Throws<OverflowException>(delegate { AprsBase91.Decode("{{{{{{{{{{"); });
            Assert.Throws<ArgumentException>(delegate { AprsBase91.Decode("!!!! "); });

            byte[] published = new byte[]
            {
                0x00, 0x00, 0x00, 0x20, 0x4d, 0xef, 0x1a, 0x8a, 0x19, 0x88
            };
            bool[] payload = new bool[Ft8CrcFrame.PayloadBits];
            for (int bit = 0; bit < payload.Length; bit++)
            {
                payload[bit] = ((published[bit / 8] >> (7 - (bit % 8))) & 1) != 0;
            }

            Assert.Equal(0xb2e, Ft8CrcFrame.ComputeCrc(payload));
            bool[] message = Ft8CrcFrame.AppendCrc(payload);
            Assert.Equal(91, message.Length);
            int crc = 0;
            for (int bit = Ft8CrcFrame.PayloadBits; bit < Ft8CrcFrame.MessageBits; bit++)
            {
                crc = (crc << 1) | (message[bit] ? 1 : 0);
            }

            Assert.Equal(0xb2e, crc);
            Assert.True(Ft8CrcFrame.Verify(message));
            message[3] = !message[3];
            Assert.False(Ft8CrcFrame.Verify(message));
            Assert.Throws<ArgumentException>(delegate { Ft8CrcFrame.ComputeCrc(new bool[76]); });

            bool[] ldpcMessage = new bool[Ft8Ldpc.MessageBits];
            for (int bit = 0; bit < ldpcMessage.Length; bit++)
            {
                ldpcMessage[bit] = ((bit * 37) % 5) == 0;
            }

            bool[] parity = Ft8Ldpc.ParityBits(ldpcMessage);
            Assert.Equal(83, parity.Length);
            byte[] packed = new byte[11];
            for (int bit = 0; bit < parity.Length; bit++)
            {
                if (parity[bit])
                {
                    packed[bit / 8] |= (byte)(0x80 >> (bit % 8));
                }
            }

            Assert.Equal("0ad6c350876ab6cf1075e0", HexOf(packed));
            bool[] codeword = Ft8Ldpc.Encode(ldpcMessage);
            Assert.Equal(174, codeword.Length);
            Assert.True(Ft8Ldpc.Verify(codeword));
            codeword[173] = !codeword[173];
            Assert.False(Ft8Ldpc.Verify(codeword));
            bool[] allZero = new bool[91];
            bool[] zeroCodeword = Ft8Ldpc.Encode(allZero);
            Assert.True(Ft8Ldpc.Verify(zeroCodeword));
            bool[] cqCodeword = Ft8Ldpc.Encode(Ft8CrcFrame.AppendCrc(payload));
            Assert.True(Ft8Ldpc.Verify(cqCodeword));
            byte[] cqParity = new byte[11];
            for (int bit = 0; bit < 83; bit++)
            {
                if (cqCodeword[91 + bit])
                {
                    cqParity[bit / 8] |= (byte)(0x80 >> (bit % 8));
                }
            }

            Assert.Equal("a8246f0f03a5be9a4294c0", HexOf(cqParity));
            Assert.Throws<ArgumentException>(delegate { Ft8Ldpc.ParityBits(new bool[90]); });
            Assert.Throws<ArgumentException>(delegate { Ft8Ldpc.Verify(new bool[173]); });
        }

        [Fact]
        public void XorFountainEncodingDecodingAndKnownSubsets()
        {
            byte[] data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            XorFountainSymbol[] symbols = XorFountainCodec.Encode(data, 4, 4, 7);
            XorFountainDecoder decoder = new XorFountainDecoder(3, 4);
            Assert.True(decoder.AddSymbol(symbols[0]));
            Assert.True(decoder.AddSymbol(symbols[1]));
            byte[][] partial = decoder.DecodePartial();
            Assert.Equal(3, partial.Length);
            Assert.Equal(symbols[0].Data(), partial[0]);
            Assert.Equal(symbols[1].Data(), partial[1]);
            Assert.Null(partial[2]);
            Assert.True(decoder.AddSymbol(symbols[2]));
            Assert.Equal(data, decoder.Decode(data.Length));

            byte[] large = new byte[1000];
            for (int index = 0; index < large.Length; index++)
            {
                large[index] = (byte)((index * 31) + 7);
            }

            int blockCount = 16;
            XorFountainSymbol[] ltSymbols = XorFountainCodec.Encode(large, 64, blockCount * 5, 12345);
            Assert.Equal(blockCount * 5, ltSymbols.Length);
            for (int index = 0; index < blockCount; index++)
            {
                Assert.Equal(index, ltSymbols[index].Seed());
            }

            Assert.Equal(1684327959, ltSymbols[16].Seed());
            XorFountainDecoder ltDecoder = new XorFountainDecoder(blockCount, 64);
            for (int index = blockCount; index < ltSymbols.Length; index++)
            {
                ltDecoder.AddSymbol(ltSymbols[index]);
            }

            Assert.True(ltDecoder.IsComplete());
            Assert.Equal(large, ltDecoder.Decode(large.Length));

            bool[] subset = XorFountainCodec.SubsetForSymbol(20, 9999);
            Assert.Equal(20, subset.Length);
            for (int index = 0; index < subset.Length; index++)
            {
                Assert.Equal(index == 2, subset[index]);
            }

            Assert.Equal(new bool[] { false, true, false }, XorFountainCodec.SubsetForSymbol(3, 1));

            byte[] duplicateData = new byte[] { 1, 2, 3, 4, 5 };
            XorFountainSymbol[] duplicateSymbols = XorFountainCodec.Encode(duplicateData, 4, 4, 7);
            XorFountainDecoder duplicateDecoder = new XorFountainDecoder(2, 4);
            Assert.True(duplicateDecoder.AddSymbol(duplicateSymbols[0]));
            Assert.False(duplicateDecoder.AddSymbol(duplicateSymbols[0]));
            Assert.Equal(1, duplicateDecoder.Rank());
            Assert.Throws<InvalidOperationException>(delegate { new XorFountainDecoder(2, 4).Decode(); });
            Assert.Throws<ArgumentNullException>(delegate { duplicateDecoder.AddSymbol(null); });
            Assert.Throws<ArgumentException>(delegate { duplicateDecoder.AddSymbol(new XorFountainSymbol(0, new byte[3])); });
            XorFountainDecoder conflicting = new XorFountainDecoder(1, 2);
            Assert.True(conflicting.AddSymbol(new XorFountainSymbol(0, new byte[] { 1, 2 })));
            Assert.Throws<System.IO.InvalidDataException>(delegate
            {
                conflicting.AddSymbol(new XorFountainSymbol(5, new byte[] { 3, 4 }));
            });

            byte[] wireData = new byte[200];
            for (int index = 0; index < wireData.Length; index++)
            {
                wireData[index] = (byte)((index * 13) + 5);
            }

            XorFountainHint hint = new XorFountainHint(32, 200, 10, 12345);
            XorFountainStreamCodec codec = new XorFountainStreamCodec();
            ByteArrayBitOutputStream wireOutput = new ByteArrayBitOutputStream();
            codec.EncodeTo(wireOutput, new ByteArrayBitInputStream(wireData), hint);
            byte[] encoded = wireOutput.ToByteArray();
            Assert.Equal("444350464f554e5401", HexOf(new byte[]
            {
                encoded[0], encoded[1], encoded[2], encoded[3],
                encoded[4], encoded[5], encoded[6], encoded[7], encoded[8]
            }));
            ByteArrayBitOutputStream decodedOutput = new ByteArrayBitOutputStream();
            codec.DecodeFrom(new ByteArrayBitInputStream(encoded), decodedOutput, hint);
            Assert.Equal(wireData, decodedOutput.ToByteArray());
            byte[] badMagic = new byte[encoded.Length];
            Array.Copy(encoded, badMagic, encoded.Length);
            badMagic[0] = 88;
            Assert.Throws<System.IO.InvalidDataException>(delegate
            {
                codec.DecodeFrom(new ByteArrayBitInputStream(badMagic), new ByteArrayBitOutputStream(), hint);
            });
            byte[] badVersion = new byte[encoded.Length];
            Array.Copy(encoded, badVersion, encoded.Length);
            badVersion[8] = 2;
            Assert.Throws<System.IO.InvalidDataException>(delegate
            {
                codec.DecodeFrom(new ByteArrayBitInputStream(badVersion), new ByteArrayBitOutputStream(), hint);
            });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new XorFountainHint(0, 200, 10, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new XorFountainHint(32, 1500, 23, 1); });
            Assert.Throws<ArgumentNullException>(delegate
            {
                codec.EncodeTo(null, new ByteArrayBitInputStream(wireData), hint);
            });
            Assert.Throws<ArgumentNullException>(delegate
            {
                codec.DecodeFrom(new ByteArrayBitInputStream(encoded), new ByteArrayBitOutputStream(), null);
            });
        }
    }
}
