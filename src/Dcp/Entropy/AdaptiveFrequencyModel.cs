using System;

namespace Dcp.Entropy
{
    /// <summary>Shared adaptive order-0 frequency model initialized uniformly over byte symbols.</summary>
    public sealed class AdaptiveFrequencyModel
    {
        /// <summary>The number of byte symbols tracked by the model.</summary>
        public const int SymbolCount = 256;
        private const int RescaleThreshold = 32768;

        private readonly int[] frequencies;
        private int totalFrequency;

        /// <summary>Creates a model with frequency 1 for every byte symbol.</summary>
        public AdaptiveFrequencyModel()
        {
            frequencies = new int[SymbolCount];
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                frequencies[symbol] = 1;
                totalFrequency++;
            }
        }

        /// <summary>The sum of all symbol frequencies.</summary>
        public int Total
        {
            get { return totalFrequency; }
        }

        /// <summary>Returns the current frequency of a byte symbol.</summary>
        public int Frequency(int symbol)
        {
            ValidateSymbol(symbol);
            return frequencies[symbol];
        }

        /// <summary>Returns the cumulative frequency of all symbols strictly below the given symbol.</summary>
        public int Cumulative(int symbol)
        {
            ValidateSymbol(symbol);
            int cumulative = 0;
            for (int index = 0; index < symbol; index++)
            {
                cumulative += frequencies[index];
            }

            return cumulative;
        }

        /// <summary>Resolves a cumulative value in [0, total) to its byte symbol.</summary>
        public int SymbolForValue(int value)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Adaptive model value out of range. Value: " + value);
            }

            int cumulative = 0;
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                int next = cumulative + frequencies[symbol];
                if (value < next)
                {
                    return symbol;
                }

                cumulative = next;
            }

            throw new ArgumentOutOfRangeException(nameof(value), "Adaptive model value out of range. Value: " + value);
        }

        /// <summary>Increments a symbol's frequency, rescaling all frequencies when the threshold is reached.</summary>
        public void Update(int symbol)
        {
            ValidateSymbol(symbol);
            frequencies[symbol]++;
            totalFrequency++;
            if (totalFrequency >= RescaleThreshold)
            {
                totalFrequency = 0;
                for (int index = 0; index < SymbolCount; index++)
                {
                    frequencies[index] = (frequencies[index] + 1) / 2;
                    totalFrequency += frequencies[index];
                }
            }
        }

        private static void ValidateSymbol(int symbol)
        {
            if (symbol < 0 || symbol >= SymbolCount)
            {
                throw new ArgumentOutOfRangeException(nameof(symbol), "Symbol out of range. Symbol: " + symbol);
            }
        }
    }
}
