using System;

namespace Dcp.Specialized
{
    /// <summary>Reversible scanline predictors used by PNG-like delta filters: None, Sub, Up, Average and Paeth.</summary>
    public static class PredictiveFilter
    {
        /// <summary>No prediction.</summary>
        public const int NONE = 0;

        /// <summary>Sub (left) prediction.</summary>
        public const int SUB = 1;

        /// <summary>Up prediction.</summary>
        public const int UP = 2;

        /// <summary>Average prediction.</summary>
        public const int AVERAGE = 3;

        /// <summary>Paeth prediction.</summary>
        public const int PAETH = 4;

        /// <summary>Returns the predictor value for the filter and neighboring reconstructed samples.</summary>
        public static int Predict(int filter, int left, int up, int upLeft)
        {
            switch (filter)
            {
                case NONE:
                    return 0;
                case SUB:
                    return left;
                case UP:
                    return up;
                case AVERAGE:
                    return unchecked((int)((uint)(left + up) >> 1));
                case PAETH:
                    return Paeth(left, up, upLeft);
                default:
                    throw new ArgumentOutOfRangeException(nameof(filter), "Unknown predictive filter: " + filter);
            }
        }

        /// <summary>Encodes one byte as the modulo-256 difference from the predictor.</summary>
        public static int Encode(int filter, int value, int left, int up, int upLeft)
        {
            return (value - Predict(filter, left, up, upLeft)) & 0xff;
        }

        /// <summary>Decodes one byte by adding the modulo-256 predictor value.</summary>
        public static int Decode(int filter, int value, int left, int up, int upLeft)
        {
            return (value + Predict(filter, left, up, upLeft)) & 0xff;
        }

        /// <summary>Computes the Paeth predictor choosing the closest of left, up and up-left.</summary>
        public static int Paeth(int left, int up, int upLeft)
        {
            int estimate = left + up - upLeft;
            int leftDistance = Math.Abs(estimate - left);
            int upDistance = Math.Abs(estimate - up);
            int upLeftDistance = Math.Abs(estimate - upLeft);
            if (leftDistance <= upDistance && leftDistance <= upLeftDistance)
            {
                return left;
            }

            if (upDistance <= upLeftDistance)
            {
                return up;
            }

            return upLeft;
        }
    }
}
