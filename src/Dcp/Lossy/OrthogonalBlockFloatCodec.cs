using System;

namespace Dcp.Lossy
{
    /// <summary>Immutable orthogonal block configuration.</summary>
    public sealed class OrthogonalBlockFloatHint
    {
        private readonly int blockSizeValue;
        private readonly double maxAbsoluteErrorValue;

        /// <summary>Creates a block hint after validating the block size and error bound.</summary>
        public OrthogonalBlockFloatHint(int blockSize, double maxAbsoluteError)
        {
            if (blockSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize), "Block size must be positive: " + blockSize);
            }

            if (!(maxAbsoluteError > 0.0) || !LossySupport.IsFiniteNumber(maxAbsoluteError))
            {
                throw new ArgumentOutOfRangeException(nameof(maxAbsoluteError), "Max absolute error must be positive and finite.");
            }

            blockSizeValue = blockSize;
            maxAbsoluteErrorValue = maxAbsoluteError;
        }

        /// <summary>Returns the block size.</summary>
        public int BlockSize()
        {
            return blockSizeValue;
        }

        /// <summary>Returns the maximum absolute error bound.</summary>
        public double MaxAbsoluteError()
        {
            return maxAbsoluteErrorValue;
        }

        /// <summary>Returns the coefficient quantization step size.</summary>
        public double StepSize()
        {
            return 2.0 * maxAbsoluteErrorValue / Math.Sqrt(blockSizeValue);
        }
    }

    /// <summary>Immutable quantized DCT coefficient result.</summary>
    public sealed class OrthogonalBlockFloatResult
    {
        private readonly int valueCountValue;
        private readonly int blockSizeValue;
        private readonly double maxAbsoluteErrorValue;
        private readonly double stepSizeValue;
        private readonly int[] coefficientsValue;

        /// <summary>Creates an immutable result with defensive coefficient copy.</summary>
        public OrthogonalBlockFloatResult(
            int valueCount,
            int blockSize,
            double maxAbsoluteError,
            double stepSize,
            int[] coefficients)
        {
            valueCountValue = valueCount;
            blockSizeValue = blockSize;
            maxAbsoluteErrorValue = maxAbsoluteError;
            stepSizeValue = stepSize;
            coefficientsValue = LossySupport.CopyIntNumbers(coefficients);
        }

        /// <summary>Returns the number of original values.</summary>
        public int ValueCount()
        {
            return valueCountValue;
        }

        /// <summary>Returns the block size.</summary>
        public int BlockSize()
        {
            return blockSizeValue;
        }

        /// <summary>Returns the maximum absolute error bound.</summary>
        public double MaxAbsoluteError()
        {
            return maxAbsoluteErrorValue;
        }

        /// <summary>Returns the coefficient step size.</summary>
        public double StepSize()
        {
            return stepSizeValue;
        }

        /// <summary>Returns a defensive copy of quantized coefficients.</summary>
        public int[] Coefficients()
        {
            return LossySupport.CopyIntNumbers(coefficientsValue);
        }

        /// <summary>Returns the number of full and partial blocks.</summary>
        public int BlockCount()
        {
            return coefficientsValue.Length / blockSizeValue;
        }

        internal int[] RawCoefficients
        {
            get { return coefficientsValue; }
        }
    }

    /// <summary>Error-bounded orthogonal block float compression using an orthonormal DCT and quantization.</summary>
    public static class OrthogonalBlockFloatCodec
    {
        private static double[] DctForward(double[] input)
        {
            int size = input.Length;
            double[] output = new double[size];
            if (size == 0)
            {
                return output;
            }

            double zeroScale = Math.Sqrt(1.0 / size);
            double scale = Math.Sqrt(2.0 / size);
            for (int k = 0; k < size; k++)
            {
                double sum = 0.0;
                for (int n = 0; n < size; n++)
                {
                    sum += input[n] * Math.Cos((Math.PI * (n + 0.5) * k) / size);
                }

                output[k] = sum * (k == 0 ? zeroScale : scale);
            }

            return output;
        }

        private static double[] DctInverse(double[] coefficients)
        {
            int size = coefficients.Length;
            double[] output = new double[size];
            if (size == 0)
            {
                return output;
            }

            double zeroScale = Math.Sqrt(1.0 / size);
            double scale = Math.Sqrt(2.0 / size);
            for (int n = 0; n < size; n++)
            {
                double sum = coefficients[0] * zeroScale;
                for (int k = 1; k < size; k++)
                {
                    sum += coefficients[k] * scale * Math.Cos((Math.PI * (n + 0.5) * k) / size);
                }

                output[n] = sum;
            }

            return output;
        }

        /// <summary>Transforms blocks with an orthonormal DCT and quantizes coefficients.</summary>
        public static OrthogonalBlockFloatResult Compress(double[] values, OrthogonalBlockFloatHint hint)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Hint must not be null.");
            }

            int blockSize = hint.BlockSize();
            int blockCount = values.Length == 0
                ? 0
                : ((values.Length - 1) / blockSize) + 1;
            double[] inputBlock = new double[blockSize];
            int[] coefficients = new int[blockCount * blockSize];
            double step = hint.StepSize();
            for (int block = 0; block < blockCount; block++)
            {
                for (int index = 0; index < blockSize; index++)
                {
                    int sourceIndex = (block * blockSize) + index;
                    inputBlock[index] = sourceIndex < values.Length
                        ? LossySupport.NormalizeFloat(values[sourceIndex])
                        : 0.0;
                }

                double[] transformed = DctForward(inputBlock);
                for (int index = 0; index < blockSize; index++)
                {
                    coefficients[(block * blockSize) + index] = ScalarQuantizer.Quantize(transformed[index], step);
                }
            }

            return new OrthogonalBlockFloatResult(
                values.Length,
                blockSize,
                hint.MaxAbsoluteError(),
                step,
                coefficients);
        }

        /// <summary>Dequantizes coefficients and inverts the DCT to restore values.</summary>
        public static double[] Decompress(OrthogonalBlockFloatResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result), "Result must not be null.");
            }

            int valueCount = result.ValueCount();
            int blockSize = result.BlockSize();
            int[] coefficients = result.RawCoefficients;
            double[] restored = new double[valueCount];
            double[] work = new double[blockSize];
            int blockCount = result.BlockCount();
            double step = result.StepSize();
            for (int block = 0; block < blockCount; block++)
            {
                for (int index = 0; index < blockSize; index++)
                {
                    work[index] = ScalarQuantizer.Dequantize(
                        coefficients[(block * blockSize) + index],
                        step);
                }

                double[] spatial = DctInverse(work);
                for (int index = 0; index < blockSize; index++)
                {
                    int destination = (block * blockSize) + index;
                    if (destination < restored.Length)
                    {
                        restored[destination] = LossySupport.NormalizeFloat(spatial[index]);
                    }
                }
            }

            return restored;
        }
    }
}
