using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Radio
{
    /// <summary>A single XOR fountain symbol (seed plus fixed-size payload).</summary>
    public sealed class XorFountainSymbol
    {
        private readonly int seedValue;
        private readonly byte[] dataValue;

        /// <summary>Creates a symbol from a seed and payload bytes.</summary>
        public XorFountainSymbol(int seed, byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            seedValue = seed;
            dataValue = new byte[data.Length];
            Array.Copy(data, dataValue, data.Length);
        }

        /// <summary>Returns the symbol seed.</summary>
        public int Seed()
        {
            return seedValue;
        }

        /// <summary>Returns a copy of the symbol payload bytes.</summary>
        public byte[] Data()
        {
            byte[] copy = new byte[dataValue.Length];
            Array.Copy(dataValue, copy, dataValue.Length);
            return copy;
        }
    }

    /// <summary>Incremental Gaussian-elimination decoder for XOR fountain symbols.</summary>
    public sealed class XorFountainDecoder
    {
        private readonly int blockCountValue;
        private readonly int blockSizeValue;
        private readonly bool[] pivotPresent;
        private readonly bool[][] pivotCoefficients;
        private readonly byte[][] pivotData;
        private int rankValue;

        /// <summary>Creates a decoder for a fixed block count and block size.</summary>
        public XorFountainDecoder(int blockCount, int blockSize)
        {
            if (blockCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockCount), "Block count must be positive.");
            }

            if (blockSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize), "Block size must be positive.");
            }

            blockCountValue = blockCount;
            blockSizeValue = blockSize;
            pivotPresent = new bool[blockCount];
            pivotCoefficients = new bool[blockCount][];
            pivotData = new byte[blockCount][];
            for (int column = 0; column < blockCount; column++)
            {
                pivotCoefficients[column] = new bool[blockCount];
                pivotData[column] = new byte[blockSize];
            }
        }

        /// <summary>Returns the expected source block count.</summary>
        public int BlockCount()
        {
            return blockCountValue;
        }

        /// <summary>Returns the block payload size in bytes.</summary>
        public int BlockSize()
        {
            return blockSizeValue;
        }

        /// <summary>Returns the current rank of accepted independent symbols.</summary>
        public int Rank()
        {
            return rankValue;
        }

        /// <summary>Reports whether all source blocks are recoverable.</summary>
        public bool IsComplete()
        {
            return rankValue == blockCountValue;
        }

        /// <summary>Adds one symbol, returning whether it increased the decoder rank.</summary>
        public bool AddSymbol(XorFountainSymbol symbol)
        {
            if (symbol == null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            byte[] data = symbol.Data();
            if (data.Length != blockSizeValue)
            {
                throw new ArgumentException("Symbol size does not match block size.", nameof(symbol));
            }

            bool[] coefficients = XorFountainCodec.SubsetForSymbol(blockCountValue, symbol.Seed());
            int column = NextSetBit(coefficients, 0);
            while (column >= 0)
            {
                if (!pivotPresent[column])
                {
                    pivotCoefficients[column] = coefficients;
                    pivotData[column] = data;
                    pivotPresent[column] = true;
                    rankValue++;
                    return true;
                }

                XorBooleans(coefficients, pivotCoefficients[column]);
                XorBytes(data, pivotData[column]);
                column = NextSetBit(coefficients, column + 1);
            }

            if (!IsZeroBytes(data))
            {
                throw new InvalidDataException("Inconsistent fountain symbols.");
            }

            return false;
        }

        /// <summary>Reconstructs the source blocks recoverable so far, with null for unrecovered blocks.</summary>
        public byte[][] DecodePartial()
        {
            byte[][] blocks = new byte[blockCountValue][];
            for (int column = blockCountValue - 1; column >= 0; column--)
            {
                if (!pivotPresent[column])
                {
                    continue;
                }

                byte[] data = CopyBytes(pivotData[column]);
                bool solvable = true;
                for (int other = column + 1; other < blockCountValue; other++)
                {
                    if (pivotCoefficients[column][other])
                    {
                        byte[] otherBlock = blocks[other];
                        if (otherBlock == null)
                        {
                            solvable = false;
                            break;
                        }

                        XorBytes(data, otherBlock);
                    }
                }

                if (solvable)
                {
                    blocks[column] = data;
                }
            }

            return blocks;
        }

        /// <summary>Reconstructs all source blocks, throwing when full rank has not been reached.</summary>
        public byte[][] Decode()
        {
            if (!IsComplete())
            {
                throw new InvalidOperationException("Not enough independent fountain symbols.");
            }

            byte[][] partial = DecodePartial();
            byte[][] blocks = new byte[blockCountValue][];
            for (int block = 0; block < blockCountValue; block++)
            {
                if (partial[block] == null)
                {
                    throw new InvalidOperationException("Not enough independent fountain symbols.");
                }

                blocks[block] = partial[block];
            }

            return blocks;
        }

        /// <summary>Reconstructs all source blocks and truncates to the original length.</summary>
        public byte[] Decode(int originalLength)
        {
            long capacity = (long)blockCountValue * blockSizeValue;
            if (originalLength < 0 || originalLength > capacity)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(originalLength),
                    "Original length is out of range.");
            }

            byte[][] blocks = Decode();
            byte[] joined = new byte[blockCountValue * blockSizeValue];
            for (int block = 0; block < blockCountValue; block++)
            {
                Array.Copy(blocks[block], 0, joined, block * blockSizeValue, blockSizeValue);
            }

            byte[] result = new byte[originalLength];
            Array.Copy(joined, 0, result, 0, originalLength);
            return result;
        }

        private static int NextSetBit(bool[] coefficients, int start)
        {
            for (int column = start; column < coefficients.Length; column++)
            {
                if (coefficients[column])
                {
                    return column;
                }
            }

            return -1;
        }

        private static void XorBooleans(bool[] target, bool[] source)
        {
            for (int index = 0; index < target.Length; index++)
            {
                target[index] = target[index] != source[index];
            }
        }

        private static void XorBytes(byte[] target, byte[] source)
        {
            for (int index = 0; index < target.Length; index++)
            {
                target[index] ^= source[index];
            }
        }

        private static bool IsZeroBytes(byte[] data)
        {
            for (int index = 0; index < data.Length; index++)
            {
                if (data[index] != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static byte[] CopyBytes(byte[] source)
        {
            byte[] copy = new byte[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }
    }

    /// <summary>Immutable hint for <see cref="XorFountainStreamCodec"/>; parameters are validated at construction.</summary>
    public sealed class XorFountainHint
    {
        private readonly int blockSizeValue;
        private readonly int originalLengthValue;
        private readonly int symbolCountValue;
        private readonly long seedValue;
        private readonly int blockCountValue;

        /// <summary>Creates a fountain stream hint.</summary>
        public XorFountainHint(int blockSize, int originalLength, int symbolCount, long seed)
        {
            if (blockSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize), "Block size must be positive.");
            }

            if (originalLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(originalLength), "Original length must be positive.");
            }

            int blocks = ComputeBlockCount(originalLength, blockSize);
            if (symbolCount < blocks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(symbolCount),
                    "Need at least one symbol per source block.");
            }

            blockSizeValue = blockSize;
            originalLengthValue = originalLength;
            symbolCountValue = symbolCount;
            seedValue = seed;
            blockCountValue = blocks;
        }

        /// <summary>Returns the source block payload size in bytes.</summary>
        public int BlockSize()
        {
            return blockSizeValue;
        }

        /// <summary>Returns the original input byte length.</summary>
        public int OriginalLength()
        {
            return originalLengthValue;
        }

        /// <summary>Returns the number of fountain symbols carried by the stream.</summary>
        public int SymbolCount()
        {
            return symbolCountValue;
        }

        /// <summary>Returns the seed used to generate non-systematic symbols.</summary>
        public long Seed()
        {
            return seedValue;
        }

        /// <summary>Returns the derived source block count.</summary>
        public int BlockCount()
        {
            return blockCountValue;
        }

        private static int ComputeBlockCount(int originalLength, int blockSize)
        {
            return ((originalLength - 1) / blockSize) + 1;
        }
    }

    /// <summary>Streaming adapter for fountain symbols parameterized by an immutable hint.</summary>
    public sealed class XorFountainStreamCodec : IBitStreamCodec<XorFountainHint>
    {
        private const int Version = 1;

        private static readonly byte[] Magic = new byte[]
        {
            68, 67, 80, 70, 79, 85, 78, 84
        };

        /// <summary>Encodes input bytes as a magic/version header followed by fountain symbols.</summary>
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, XorFountainHint hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }

            byte[] data = new byte[hint.OriginalLength()];
            input.ReadBytes(data, 0, data.Length);
            XorFountainSymbol[] symbols = XorFountainCodec.Encode(
                data,
                hint.BlockSize(),
                hint.SymbolCount(),
                hint.Seed());
            output.WriteBytes(Magic, 0, Magic.Length);
            BitUtil.WriteUnsigned(output, Version, 8);
            for (int index = 0; index < symbols.Length; index++)
            {
                XorFountainSymbol symbol = symbols[index];
                BitUtil.WriteUnsigned(output, unchecked((uint)symbol.Seed()), 32);
                byte[] payload = symbol.Data();
                output.WriteBytes(payload, 0, payload.Length);
            }
        }

        /// <summary>Decodes a magic/version stream of fountain symbols back into original bytes.</summary>
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, XorFountainHint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }

            byte[] magic = new byte[Magic.Length];
            input.ReadBytes(magic, 0, magic.Length);
            for (int index = 0; index < Magic.Length; index++)
            {
                if (magic[index] != Magic[index])
                {
                    throw new InvalidDataException("Invalid fountain stream magic.");
                }
            }

            int version = (int)BitUtil.ReadUnsigned(input, 8);
            if (version != Version)
            {
                throw new InvalidDataException("Unsupported fountain stream version: " + version);
            }

            XorFountainDecoder decoder = new XorFountainDecoder(hint.BlockCount(), hint.BlockSize());
            for (int index = 0; index < hint.SymbolCount(); index++)
            {
                int seed = unchecked((int)(uint)BitUtil.ReadUnsigned(input, 32));
                byte[] payload = new byte[hint.BlockSize()];
                input.ReadBytes(payload, 0, payload.Length);
                decoder.AddSymbol(new XorFountainSymbol(seed, payload));
            }

            byte[] decoded = decoder.Decode(hint.OriginalLength());
            output.WriteBytes(decoded, 0, decoded.Length);
        }
    }

    /// <summary>
    /// Systematic LT-style XOR fountain code with a Raptor-like systematic prefix.
    /// Source data is split into fixed-size blocks; the first blockCount symbols are pure systematic
    /// blocks and later symbols carry a pseudo-random XOR subset selected from a symbol seed.
    /// </summary>
    public static class XorFountainCodec
    {
        private const double DegreeOneThreshold = 0.2;
        private const double DegreeTwoThreshold = 0.5;
        private const double DegreeThreeThreshold = 0.75;
        private const int MaximumRandomDegree = 8;
        private const int DegreeOne = 1;
        private const int DegreeTwo = 2;
        private const int DegreeThree = 3;
        private const int DegreeFour = 4;
        private const int SeedMask = 0x7fffffff;
        private const int SeedShift = 33;
        private const int IntegerMaxValue = 2147483647;
        private const ulong Gamma = 0x9e3779b97f4a7c15UL;

        private static int ComputeBlockCount(int originalLength, int blockSize)
        {
            return ((originalLength - 1) / blockSize) + 1;
        }

        /// <summary>Encodes data into systematic followed by pseudo-random XOR fountain symbols.</summary>
        public static XorFountainSymbol[] Encode(
            byte[] data,
            int blockSize,
            int symbolCount,
            long seed)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length == 0)
            {
                throw new ArgumentException("Data must not be null or empty.", nameof(data));
            }

            if (blockSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize), "Block size must be positive.");
            }

            int blockCount = ComputeBlockCount(data.Length, blockSize);
            if (symbolCount < blockCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(symbolCount),
                    "Need at least one symbol per source block.");
            }

            ulong seedBits = unchecked((ulong)seed);
            byte[][] blocks = new byte[blockCount][];
            for (int block = 0; block < blockCount; block++)
            {
                byte[] padded = new byte[blockSize];
                int offset = block * blockSize;
                int length = Math.Min(blockSize, data.Length - offset);
                Array.Copy(data, offset, padded, 0, length);
                blocks[block] = padded;
            }

            XorFountainSymbol[] symbols = new XorFountainSymbol[symbolCount];
            for (int index = 0; index < symbolCount; index++)
            {
                int symbolSeed = index < blockCount
                    ? index
                    : RandomSeed(blockCount, seedBits, index);
                bool[] coefficients = SubsetForSymbol(blockCount, symbolSeed);
                byte[] payload = new byte[blockSize];
                for (int block = 0; block < blockCount; block++)
                {
                    if (coefficients[block])
                    {
                        XorBytes(payload, blocks[block]);
                    }
                }

                symbols[index] = new XorFountainSymbol(symbolSeed, payload);
            }

            return symbols;
        }

        /// <summary>Selects the source block subset XORed into a symbol with the given seed.</summary>
        public static bool[] SubsetForSymbol(int blockCount, int symbolSeed)
        {
            if (blockCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockCount), "Block count must be positive.");
            }

            if (symbolSeed >= 0 && symbolSeed < blockCount)
            {
                bool[] systematic = new bool[blockCount];
                systematic[symbolSeed] = true;
                return systematic;
            }

            ulong state = Mix(unchecked((ulong)(uint)symbolSeed ^ Gamma));
            int[] indices = new int[blockCount];
            for (int index = 0; index < blockCount; index++)
            {
                indices[index] = index;
            }

            double selector = UnitDouble(state);
            state = Mix(unchecked(state + 1UL));
            int degree;
            if (selector < DegreeOneThreshold)
            {
                degree = DegreeOne;
            }
            else if (selector < DegreeTwoThreshold)
            {
                degree = DegreeTwo;
            }
            else if (selector < DegreeThreeThreshold)
            {
                degree = DegreeThree;
            }
            else
            {
                int maximum = Math.Min(blockCount, MaximumRandomDegree);
                degree = DegreeFour
                    + (maximum > DegreeFour ? BoundedInt(state, maximum - DegreeThree) : 0);
            }

            degree = Math.Max(DegreeOne, Math.Min(degree, blockCount));
            ulong currentState = state;
            for (int selected = 0; selected < degree; selected++)
            {
                int remaining = blockCount - selected;
                ulong swapState = Mix(
                    unchecked(currentState + (ulong)(uint)(selected + 1)));
                int swap = selected + BoundedInt(swapState, remaining);
                int temporary = indices[selected];
                indices[selected] = indices[swap];
                indices[swap] = temporary;
            }

            bool[] result = new bool[blockCount];
            for (int selected = 0; selected < degree; selected++)
            {
                result[indices[selected]] = true;
            }

            return result;
        }

        private static int RandomSeed(int blockCount, ulong seed, int index)
        {
            ulong term = unchecked((ulong)(uint)index * Gamma);
            ulong mixed = Mix(unchecked(seed + term));
            ulong shifted = mixed >> SeedShift;
            int candidate = (int)(shifted & (ulong)SeedMask);
            int range = IntegerMaxValue - blockCount;
            if (range <= 0)
            {
                return Math.Max(blockCount, candidate);
            }

            return blockCount + (candidate % range);
        }

        private static ulong Mix(ulong value)
        {
            unchecked
            {
                ulong mixed = value + Gamma;
                mixed = (mixed ^ (mixed >> 30)) * 0xbf58476d1ce4e5b9UL;
                mixed = (mixed ^ (mixed >> 27)) * 0x94d049bb133111ebUL;
                return mixed ^ (mixed >> 31);
            }
        }

        private static double UnitDouble(ulong state)
        {
            return (double)(state >> 11) * (1.0 / 9007199254740992.0);
        }

        private static int BoundedInt(ulong state, int bound)
        {
            return (int)(state % (ulong)bound);
        }

        private static void XorBytes(byte[] target, byte[] source)
        {
            for (int index = 0; index < target.Length; index++)
            {
                target[index] ^= source[index];
            }
        }
    }
}
