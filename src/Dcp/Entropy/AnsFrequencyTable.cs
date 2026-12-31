using System;

namespace Dcp.Entropy
{
    /// <summary>Shared normalized ANS frequency table and cumulative table helpers.</summary>
    public static class AnsFrequencyTable
    {
        /// <summary>Number of byte symbols in a frequency table.</summary>
        public const int SymbolCount = 256;

        /// <summary>Number of bits in the normalized total frequency.</summary>
        public const int ScaleBits = 12;

        /// <summary>Normalized total frequency.</summary>
        public const int TotalFrequency = 4096;

        /// <summary>Normalizes 256 symbol counts into frequencies summing to <see cref="TotalFrequency"/>.</summary>
        public static int[] Normalize(int[] counts, int totalCount)
        {
            ValidateCounts(counts, "Counts");
            if (totalCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalCount), "Total count must be positive. Total count: " + totalCount);
            }

            int[] frequencies = new int[SymbolCount];
            int[] presentSymbols = new int[SymbolCount];
            int presentCount = 0;
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                if (counts[symbol] > 0)
                {
                    presentSymbols[presentCount++] = symbol;
                }
            }

            if (presentCount == 0)
            {
                throw new ArgumentException("At least one symbol count must be positive.", nameof(counts));
            }

            if (presentCount == 1)
            {
                frequencies[presentSymbols[0]] = TotalFrequency;
                return frequencies;
            }

            long sum = 0;
            for (int present = 0; present < presentCount; present++)
            {
                int symbol = presentSymbols[present];
                long quotient = ((long)counts[symbol] * TotalFrequency) / totalCount;
                frequencies[symbol] = (int)Math.Max(1L, quotient);
                sum += frequencies[symbol];
            }

            while (sum < TotalFrequency)
            {
                int bestSymbol = presentSymbols[0];
                for (int present = 0; present < presentCount; present++)
                {
                    int symbol = presentSymbols[present];
                    if (counts[symbol] > counts[bestSymbol] || (counts[symbol] == counts[bestSymbol] && symbol < bestSymbol))
                    {
                        bestSymbol = symbol;
                    }
                }

                frequencies[bestSymbol]++;
                sum++;
            }

            while (sum > TotalFrequency)
            {
                int bestSymbol = -1;
                for (int present = 0; present < presentCount; present++)
                {
                    int symbol = presentSymbols[present];
                    if (frequencies[symbol] > 1
                        && (bestSymbol == -1
                            || frequencies[symbol] > frequencies[bestSymbol]
                            || (frequencies[symbol] == frequencies[bestSymbol] && symbol < bestSymbol)))
                    {
                        bestSymbol = symbol;
                    }
                }

                if (bestSymbol == -1)
                {
                    throw new InvalidOperationException("Unable to normalize ANS frequencies.");
                }

                frequencies[bestSymbol]--;
                sum--;
            }

            return frequencies;
        }

        /// <summary>Computes the starting cumulative frequency for each symbol.</summary>
        public static int[] Cumulative(int[] frequencies)
        {
            if (frequencies == null)
            {
                throw new ArgumentNullException(nameof(frequencies));
            }

            if (frequencies.Length < SymbolCount)
            {
                throw new ArgumentException("Frequencies must contain at least " + SymbolCount + " entries.", nameof(frequencies));
            }

            int[] cumulative = new int[SymbolCount];
            int sum = 0;
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                if (frequencies[symbol] < 0)
                {
                    throw new ArgumentException("Frequencies must contain non-negative integers. Index: " + symbol, nameof(frequencies));
                }

                cumulative[symbol] = sum;
                sum += frequencies[symbol];
            }

            return cumulative;
        }

        private static void ValidateCounts(int[] counts, string label)
        {
            if (counts == null)
            {
                throw new ArgumentNullException(nameof(counts), label + " must not be null.");
            }

            if (counts.Length < SymbolCount)
            {
                throw new ArgumentException(label + " must contain at least " + SymbolCount + " entries.", nameof(counts));
            }

            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                if (counts[symbol] < 0)
                {
                    throw new ArgumentException(label + " must contain non-negative integers. Index: " + symbol, nameof(counts));
                }
            }
        }
    }
}
