using System;
using System.IO;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Context Tree Weighting (CTW) style codec for byte arrays.</summary>
    public sealed class CtwCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const double ProbabilityScale = 65536.0;
        private const int BinaryTotal = 65536;
        private readonly int treeDepth;

        /// <summary>Creates a CTW codec with context tree depth in range 1-12 (default 8).</summary>
        public CtwCodec(int depth = 8)
        {
            if (depth < 1 || depth > 12)
            {
                throw new ArgumentOutOfRangeException(nameof(depth), "CTW depth must be in range 1-12. Depth: " + depth);
            }

            treeDepth = depth;
        }

        /// <summary>The configured context tree depth.</summary>
        public int Depth
        {
            get { return treeDepth; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "CTW");
            if (length == 0)
            {
                return;
            }

            BitUtil.WriteUnsigned(output, (ulong)treeDepth, 8);
            CtwModel model = new CtwModel(treeDepth);
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            ulong historyMask = (1UL << treeDepth) - 1UL;
            ulong history = 0;
            for (int index = 0; index < length; index++)
            {
                int inputByte = input.ReadByte();
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    int bit = (inputByte >> bitIndex) & 1;
                    model.PreparePath(history);
                    double before = model.Root.LogPw;
                    double zeroAfter = model.CandidateLogPw(0);
                    model.CandidateLogPw(1);
                    int zeroWeight = ScaledZeroProbability(before, zeroAfter);
                    if (bit == 0)
                    {
                        encoder.Encode(0, zeroWeight, BinaryTotal);
                    }
                    else
                    {
                        encoder.Encode(zeroWeight, BinaryTotal, BinaryTotal);
                    }

                    model.Commit(bit);
                    history = ((history * 2UL) + (ulong)bit) % (historyMask + 1UL);
                }
            }

            encoder.Finish();
            BitUtil.WriteUnsigned(output, 0, 32);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int length = CodecSupport.CheckedLength(hint, "CTW");
            if (length == 0)
            {
                return;
            }

            int streamDepth = (int)BitUtil.ReadUnsigned(input, 8);
            if (streamDepth < 1 || streamDepth > 12)
            {
                throw new InvalidDataException("CTW depth out of range. Depth: " + streamDepth);
            }

            CtwModel model = new CtwModel(streamDepth);
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            ulong historyMask = (1UL << streamDepth) - 1UL;
            ulong history = 0;
            for (int byteIndex = 0; byteIndex < length; byteIndex++)
            {
                int value = 0;
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    model.PreparePath(history);
                    double before = model.Root.LogPw;
                    double zeroAfter = model.CandidateLogPw(0);
                    model.CandidateLogPw(1);
                    int zeroWeight = ScaledZeroProbability(before, zeroAfter);
                    int symbolValue = decoder.Value(BinaryTotal);
                    int bit;
                    if (symbolValue < zeroWeight)
                    {
                        bit = 0;
                        decoder.Update(0, zeroWeight, BinaryTotal);
                    }
                    else
                    {
                        bit = 1;
                        decoder.Update(zeroWeight, BinaryTotal, BinaryTotal);
                    }

                    model.Commit(bit);
                    history = ((history * 2UL) + (ulong)bit) % (historyMask + 1UL);
                    value = (value << 1) | bit;
                }

                output.WriteByte((byte)value);
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        private static double Log1p(double x)
        {
            if (x == 0)
            {
                return 0;
            }

            double u = 1 + x;
            if (u == 1)
            {
                return x;
            }

            return (Math.Log(u) * x) / (u - 1);
        }

        private static double LogAddExp(double first, double second)
        {
            if (double.IsNegativeInfinity(first))
            {
                return second;
            }

            if (double.IsNegativeInfinity(second))
            {
                return first;
            }

            double maximum = Math.Max(first, second);
            return maximum + Log1p(Math.Exp(-Math.Abs(first - second)));
        }

        private static int ScaledZeroProbability(double beforeLogPw, double zeroLogPw)
        {
            double probabilityZero = Math.Exp(zeroLogPw - beforeLogPw);
            if (double.IsNaN(probabilityZero) || probabilityZero <= 0.0)
            {
                probabilityZero = 1.0 / ProbabilityScale;
            }
            else if (probabilityZero >= 1.0)
            {
                probabilityZero = 1.0 - (1.0 / ProbabilityScale);
            }

            int scaled = (int)Math.Round(probabilityZero * ProbabilityScale);
            if (scaled < 1)
            {
                scaled = 1;
            }

            if (scaled >= BinaryTotal)
            {
                scaled = BinaryTotal - 1;
            }

            return scaled;
        }

        private sealed class CtwNode
        {
            public int ZeroCount;
            public int OneCount;
            public double LogKt;
            public double LogPw;
            public CtwNode ChildZero;
            public CtwNode ChildOne;
        }

        private sealed class CtwModel
        {
            private readonly int depth;
            private readonly CtwNode[] path;
            private readonly int[] savedZero;
            private readonly int[] savedOne;
            private readonly double[] savedLogKt;
            private readonly double[] savedLogPw;

            public CtwModel(int depth)
            {
                this.depth = depth;
                Root = new CtwNode();
                path = new CtwNode[depth + 1];
                savedZero = new int[depth + 1];
                savedOne = new int[depth + 1];
                savedLogKt = new double[depth + 1];
                savedLogPw = new double[depth + 1];
            }

            public CtwNode Root { get; }

            public void PreparePath(ulong history)
            {
                path[0] = Root;
                CtwNode node = Root;
                for (int depthIndex = 1; depthIndex <= depth; depthIndex++)
                {
                    int branch = (int)((history >> (depthIndex - 1)) & 1UL);
                    CtwNode child = branch == 0 ? node.ChildZero : node.ChildOne;
                    if (child == null)
                    {
                        child = new CtwNode();
                        if (branch == 0)
                        {
                            node.ChildZero = child;
                        }
                        else
                        {
                            node.ChildOne = child;
                        }
                    }

                    path[depthIndex] = child;
                    node = child;
                }
            }

            public double CandidateLogPw(int bit)
            {
                SavePath();
                ApplyUpdate(bit);
                double result = Root.LogPw;
                RestorePath();
                return result;
            }

            public void Commit(int bit)
            {
                ApplyUpdate(bit);
            }

            private void SavePath()
            {
                for (int depthIndex = 0; depthIndex <= depth; depthIndex++)
                {
                    CtwNode node = path[depthIndex];
                    savedZero[depthIndex] = node.ZeroCount;
                    savedOne[depthIndex] = node.OneCount;
                    savedLogKt[depthIndex] = node.LogKt;
                    savedLogPw[depthIndex] = node.LogPw;
                }
            }

            private void RestorePath()
            {
                for (int depthIndex = 0; depthIndex <= depth; depthIndex++)
                {
                    CtwNode node = path[depthIndex];
                    node.ZeroCount = savedZero[depthIndex];
                    node.OneCount = savedOne[depthIndex];
                    node.LogKt = savedLogKt[depthIndex];
                    node.LogPw = savedLogPw[depthIndex];
                }
            }

            private void ApplyUpdate(int bit)
            {
                for (int depthIndex = 0; depthIndex <= depth; depthIndex++)
                {
                    CtwNode node = path[depthIndex];
                    int total = node.ZeroCount + node.OneCount;
                    int oldCount = bit == 0 ? node.ZeroCount : node.OneCount;
                    node.LogKt += Math.Log(oldCount + 0.5) - Math.Log(total + 1.0);
                    if (bit == 0)
                    {
                        node.ZeroCount++;
                    }
                    else
                    {
                        node.OneCount++;
                    }
                }

                for (int depthIndex = depth; depthIndex >= 0; depthIndex--)
                {
                    CtwNode node = path[depthIndex];
                    if (depthIndex == depth)
                    {
                        node.LogPw = node.LogKt;
                    }
                    else
                    {
                        double childZeroLogPw = node.ChildZero == null ? 0.0 : node.ChildZero.LogPw;
                        double childOneLogPw = node.ChildOne == null ? 0.0 : node.ChildOne.LogPw;
                        node.LogPw = LogAddExp(Math.Log(0.5) + node.LogKt, Math.Log(0.5) + childZeroLogPw + childOneLogPw);
                    }
                }
            }
        }
    }
}
