using System;

namespace Dcp.Entropy
{
    /// <summary>Laplace-style latent entropy model whose scale comes from hyperprior side information.</summary>
    public sealed class LaplaceLatentEntropyModel : LatentEntropyModel
    {
        private readonly int symbolCount;
        private readonly double scaleValue;

        /// <summary>Creates a Laplace model from a numeric scale.</summary>
        public LaplaceLatentEntropyModel(int alphabetSize, double scale)
        {
            ValidateAlphabetSize(alphabetSize);
            ValidateScale(scale);
            symbolCount = alphabetSize;
            scaleValue = scale;
        }

        /// <summary>Creates a Laplace model from a hyperprior.</summary>
        public LaplaceLatentEntropyModel(int alphabetSize, LatentHyperprior hyperprior)
        {
            ValidateAlphabetSize(alphabetSize);
            if (hyperprior == null)
            {
                throw new ArgumentNullException(nameof(hyperprior));
            }

            symbolCount = alphabetSize;
            scaleValue = hyperprior.Scale();
        }

        /// <summary>Returns the alphabet size.</summary>
        public int AlphabetSize()
        {
            return symbolCount;
        }

        /// <summary>Returns exp(-symbol / scale), or zero for out-of-alphabet symbols.</summary>
        public double Probability(int symbol)
        {
            if (symbol < 0 || symbol >= symbolCount)
            {
                return 0.0;
            }

            return Math.Exp(-symbol / scaleValue);
        }

        private static void ValidateAlphabetSize(int alphabetSize)
        {
            if (alphabetSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(alphabetSize), "Alphabet size must be positive.");
            }
        }

        private static void ValidateScale(double scale)
        {
            if (!(scale > 0.0) || double.IsInfinity(scale) || double.IsNaN(scale))
            {
                throw new ArgumentOutOfRangeException(nameof(scale), "Scale must be positive and finite.");
            }
        }
    }
}
