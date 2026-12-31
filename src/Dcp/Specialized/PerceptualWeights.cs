using System;

namespace Dcp.Specialized
{
    /// <summary>Perceptual frequency weights and masking-threshold hooks for lossy quantizers.</summary>
    public sealed class PerceptualWeights
    {
        private readonly double[] weights;

        /// <summary>Creates perceptual weights from positive finite per-bin values.</summary>
        public PerceptualWeights(double[] weights)
        {
            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            if (weights.Length == 0)
            {
                throw new ArgumentException("Weights must not be null or empty.", nameof(weights));
            }

            this.weights = new double[weights.Length];
            for (int index = 0; index < weights.Length; index++)
            {
                double value = weights[index];
                if (!(value > 0.0) || IsNonFinite(value))
                {
                    throw new ArgumentException("Perceptual weights must be positive and finite.");
                }

                this.weights[index] = value;
            }
        }

        /// <summary>Builds linearly interpolated weights from a low- to high-frequency endpoint.</summary>
        public static PerceptualWeights Linear(int binCount, double lowFrequencyWeight, double highFrequencyWeight)
        {
            if (binCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(binCount), "Bin count must be positive: " + binCount);
            }

            if (!(lowFrequencyWeight > 0.0) || !(highFrequencyWeight > 0.0) ||
                IsNonFinite(lowFrequencyWeight) || IsNonFinite(highFrequencyWeight))
            {
                throw new ArgumentException("Endpoint weights must be positive and finite.");
            }

            double[] weights = new double[binCount];
            for (int bin = 0; bin < binCount; bin++)
            {
                double fraction = binCount == 1 ? 0.0 : (double)bin / (binCount - 1);
                weights[bin] = lowFrequencyWeight + (fraction * (highFrequencyWeight - lowFrequencyWeight));
            }

            return new PerceptualWeights(weights);
        }

        /// <summary>Returns the number of bins.</summary>
        public int Size
        {
            get { return weights.Length; }
        }

        /// <summary>Returns the weight for a bin, rejecting out-of-range bins.</summary>
        public double Weight(int bin)
        {
            if (bin < 0 || bin >= weights.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(bin), "Perceptual bin out of range: " + bin);
            }

            return weights[bin];
        }

        /// <summary>Scales a base masking threshold by the inverse of the bin weight.</summary>
        public double MaskingThreshold(int bin, double baseThreshold)
        {
            return baseThreshold / Weight(bin);
        }

        /// <summary>Multiplies coefficients by the perceptual weights.</summary>
        public double[] Apply(double[] coefficients)
        {
            if (coefficients == null)
            {
                throw new ArgumentNullException(nameof(coefficients));
            }

            if (coefficients.Length != weights.Length)
            {
                throw new ArgumentException("Coefficient count does not match perceptual weights.", nameof(coefficients));
            }

            double[] result = new double[coefficients.Length];
            for (int index = 0; index < coefficients.Length; index++)
            {
                result[index] = coefficients[index] * weights[index];
            }

            return result;
        }

        /// <summary>Divides weighted coefficients by the perceptual weights.</summary>
        public double[] Inverse(double[] weightedCoefficients)
        {
            if (weightedCoefficients == null)
            {
                throw new ArgumentNullException(nameof(weightedCoefficients));
            }

            if (weightedCoefficients.Length != weights.Length)
            {
                throw new ArgumentException("Coefficient count does not match perceptual weights.", nameof(weightedCoefficients));
            }

            double[] result = new double[weightedCoefficients.Length];
            for (int index = 0; index < weightedCoefficients.Length; index++)
            {
                result[index] = weightedCoefficients[index] / weights[index];
            }

            return result;
        }

        private static bool IsNonFinite(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value);
        }
    }
}
