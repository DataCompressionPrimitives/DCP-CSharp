using System;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Entropy
{
    /// <summary>Lightweight hyperprior side information: the scale of a Laplace latent residual model.</summary>
    public sealed class LatentHyperprior : IBitStreamSerializable<LatentHyperprior>
    {
        private readonly double scaleValue;

        /// <summary>Creates a hyperprior with a positive finite scale.</summary>
        public LatentHyperprior(double scale)
        {
            if (!(scale > 0.0) || double.IsInfinity(scale) || double.IsNaN(scale))
            {
                throw new ArgumentOutOfRangeException(nameof(scale), "Hyperprior scale must be positive and finite.");
            }

            scaleValue = scale;
        }

        /// <summary>Returns the positive finite scale.</summary>
        public double Scale()
        {
            return scaleValue;
        }

        /// <summary>Reads a hyperprior scale from a bit stream as a 64-bit Decimal.</summary>
        public LatentHyperprior ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            return new LatentHyperprior(new Dcp.Primitives.Decimal().ReadFrom(input).DoubleValue());
        }

        /// <summary>Writes the hyperprior scale to a bit stream as a 64-bit Decimal.</summary>
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            new Dcp.Primitives.Decimal(scaleValue).WriteTo(output);
        }
    }
}
