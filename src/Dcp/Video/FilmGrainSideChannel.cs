using System;

namespace Dcp.Video
{
    /// <summary>
    /// Autoregressive film-grain parameter side-channel state.
    /// Generates deterministic 8-bit grain samples from compact intensity, correlation and seed parameters.
    /// </summary>
    public sealed class FilmGrainSideChannel
    {
        private const int MaximumSymbolValue = 255;
        private const int SampleBias = 128;
        private const int NoiseShift = 56;
        private const int FixedPointShift = 8;
        private const ulong Gamma = 0x9e3779b97f4a7c15UL;

        private readonly int intensityValue;
        private readonly int correlationValue;
        private readonly long seedValue;

        /// <summary>Creates a film-grain side channel with intensity, correlation and seed.</summary>
        public FilmGrainSideChannel(int intensity, int correlation, long seed)
        {
            if (intensity < 0 || intensity > MaximumSymbolValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(intensity),
                    "Intensity must be in range 0-" + MaximumSymbolValue + ".");
            }

            if (correlation < 0 || correlation > MaximumSymbolValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(correlation),
                    "Correlation must be in range 0-" + MaximumSymbolValue + ".");
            }

            intensityValue = intensity;
            correlationValue = correlation;
            seedValue = seed;
        }

        /// <summary>Returns the grain intensity in range 0-255.</summary>
        public int Intensity()
        {
            return intensityValue;
        }

        /// <summary>Returns the grain temporal correlation in range 0-255.</summary>
        public int Correlation()
        {
            return correlationValue;
        }

        /// <summary>Returns the configured seed.</summary>
        public long Seed()
        {
            return seedValue;
        }

        /// <summary>Generates deterministic 8-bit grain samples in range 0-255.</summary>
        public int[] Generate(int sampleCount)
        {
            if (sampleCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleCount), "Sample count must be non-negative.");
            }

            int[] samples = new int[sampleCount];
            ulong seedBits = unchecked((ulong)seedValue);
            ulong state = seedBits == 0UL ? Gamma : seedBits;
            int previous = 0;
            for (int index = 0; index < sampleCount; index++)
            {
                state = Mix(state);
                int noise = (int)((state >> NoiseShift) & 0xffUL) - SampleBias;
                int correlated = (previous * correlationValue
                    + noise * (MaximumSymbolValue - correlationValue)) >> FixedPointShift;
                int sample = SampleBias + ((correlated * intensityValue) >> FixedPointShift);
                if (sample < 0)
                {
                    sample = 0;
                }
                else if (sample > MaximumSymbolValue)
                {
                    sample = MaximumSymbolValue;
                }

                samples[index] = sample;
                previous = correlated;
            }

            return samples;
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
    }
}
