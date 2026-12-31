using System;

namespace Dcp.Codecs
{
    /// <summary>A match found by the LZ77 sliding-window match finder.</summary>
    public sealed class Lz77Match
    {
        /// <summary>An empty match.</summary>
        public static readonly Lz77Match None = new Lz77Match(0, 0);

        /// <summary>Creates a match with the given length and backward distance.</summary>
        public Lz77Match(int length, int distance)
        {
            Length = length;
            Distance = distance;
        }

        /// <summary>The match length in bytes.</summary>
        public int Length { get; }

        /// <summary>The backward distance in bytes.</summary>
        public int Distance { get; }

        /// <summary>Returns true when a non-empty match was found.</summary>
        public bool Found
        {
            get { return Length > 0; }
        }
    }

    /// <summary>LZ77 sliding-window match finder using 3-byte hash chains.</summary>
    public sealed class Lz77MatchFinder
    {
        private const int HashBits = 16;
        private const int HashSize = 1 << HashBits;
        private const uint HashMultiplier = 0x1e35a7bdU;

        private readonly byte[] input;
        private readonly int windowSize;
        private readonly int minimumMatch;
        private readonly int maximumMatch;
        private readonly int chainLimit;
        private readonly int[] head;
        private readonly int[] previous;

        /// <summary>Creates a match finder over the given input.</summary>
        public Lz77MatchFinder(byte[] input, int windowSize, int minimumMatch, int maximumMatch, int chainLimit = 64)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (windowSize < 1 || minimumMatch < 1 || maximumMatch < minimumMatch || chainLimit < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(windowSize), "Invalid LZ77 match finder parameters.");
            }

            this.input = input;
            this.windowSize = windowSize;
            this.minimumMatch = minimumMatch;
            this.maximumMatch = maximumMatch;
            this.chainLimit = chainLimit;
            head = new int[HashSize];
            for (int index = 0; index < head.Length; index++)
            {
                head[index] = -1;
            }

            previous = new int[input.Length];
        }

        /// <summary>Finds the longest earlier match for the supplied position.</summary>
        public Lz77Match FindLongestMatch(int position)
        {
            ValidatePosition(position);
            if (position + 3 > input.Length)
            {
                return Lz77Match.None;
            }

            int maximumLength = Math.Min(maximumMatch, input.Length - position);
            int bestLength = 0;
            int bestDistance = 0;
            int candidate = head[Hash(position)];
            int chain = 0;
            while (candidate >= 0 && chain < chainLimit)
            {
                if (candidate < position && position - candidate <= windowSize)
                {
                    if (input[candidate + bestLength] == input[position + bestLength])
                    {
                        int length = 0;
                        while (length < maximumLength && input[candidate + length] == input[position + length])
                        {
                            length++;
                        }

                        if (length > bestLength)
                        {
                            bestLength = length;
                            bestDistance = position - candidate;
                            if (length == maximumLength)
                            {
                                break;
                            }
                        }
                    }
                }

                candidate = previous[candidate];
                chain++;
            }

            return bestLength >= minimumMatch ? new Lz77Match(bestLength, bestDistance) : Lz77Match.None;
        }

        /// <summary>Inserts a position into the hash chains.</summary>
        public void Insert(int position)
        {
            ValidatePosition(position);
            if (position + 3 > input.Length)
            {
                return;
            }

            int hash = Hash(position);
            previous[position] = head[hash];
            head[hash] = position;
        }

        private void ValidatePosition(int position)
        {
            if (position < 0 || position >= input.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(position), "Position out of range: " + position);
            }
        }

        private int Hash(int position)
        {
            uint value = ((uint)input[position] << 16)
                | ((uint)input[position + 1] << 8)
                | input[position + 2];
            return (int)(unchecked(value * HashMultiplier) >> (32 - HashBits));
        }
    }
}
