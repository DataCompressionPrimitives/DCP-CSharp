using System;
using Dcp.IO;
using Dcp.Primitives;
using Dcp.Utilities;
using DcpDecimal = Dcp.Primitives.Decimal;

namespace Dcp.Entropy
{
    /// <summary>
    /// Minimal VAE-style latent residual coder: prediction residuals are scalar-quantized,
    /// zigzag-mapped and arithmetic coded with a pluggable latent entropy model. Hyperprior scale
    /// side information is serialized before the residual stream.
    /// </summary>
    public static class LatentResidualCodec
    {
        private const int DefaultAlphabetSize = 256;
        private const double WeightScale = 1024.0;
        private const double MaximumTotalWeight = 1099511627776.0;

        /// <summary>Computes latents minus predictions and uniformly quantizes the residuals.</summary>
        public static int[] QuantizeResiduals(double[] latents, double[] predictions, double stepSize)
        {
            ValidatePair(latents, predictions, "Latents and predictions must have equal length.", nameof(latents), nameof(predictions));
            ValidateStep(stepSize);
            int[] quantized = new int[latents.Length];
            for (int index = 0; index < latents.Length; index++)
            {
                double residual = latents[index] - predictions[index];
                quantized[index] = QuantizeValue(residual, stepSize);
            }

            return quantized;
        }

        /// <summary>Dequantizes integer residuals and adds them back to the predictions.</summary>
        public static double[] Reconstruct(int[] residuals, double[] predictions, double stepSize)
        {
            ValidatePair(residuals, predictions, "Residuals and predictions must have equal length.", nameof(residuals), nameof(predictions));
            ValidateStep(stepSize);
            double[] result = new double[residuals.Length];
            for (int index = 0; index < residuals.Length; index++)
            {
                result[index] = predictions[index] + (residuals[index] * stepSize);
            }

            return result;
        }

        /// <summary>Dequantizes floating residuals and adds them back to the predictions.</summary>
        public static double[] Reconstruct(double[] residuals, double[] predictions, double stepSize)
        {
            ValidatePair(residuals, predictions, "Residuals and predictions must have equal length.", nameof(residuals), nameof(predictions));
            ValidateStep(stepSize);
            double[] result = new double[residuals.Length];
            for (int index = 0; index < residuals.Length; index++)
            {
                result[index] = predictions[index] + (residuals[index] * stepSize);
            }

            return result;
        }

        /// <summary>Writes quantized residuals with hyperprior side information before the residual stream.</summary>
        public static void WriteTo(
            IBitOutputStream output,
            double[] latents,
            double[] predictions,
            double stepSize,
            LatentHyperprior hyperprior)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (hyperprior == null)
            {
                throw new ArgumentNullException(nameof(hyperprior), "Hyperprior must not be null.");
            }

            ValidateStep(stepSize);
            new DcpDecimal(stepSize).WriteTo(output);
            hyperprior.WriteTo(output);
            WriteResiduals(
                output,
                QuantizeResiduals(latents, predictions, stepSize),
                new LaplaceLatentEntropyModel(DefaultAlphabetSize, hyperprior));
        }

        /// <summary>Writes quantized residuals using a caller-supplied entropy model.</summary>
        public static void WriteTo(
            IBitOutputStream output,
            double[] latents,
            double[] predictions,
            double stepSize,
            LatentEntropyModel model)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model), "Model must not be null.");
            }

            ValidateStep(stepSize);
            new DcpDecimal(stepSize).WriteTo(output);
            WriteResiduals(output, QuantizeResiduals(latents, predictions, stepSize), model);
        }

        /// <summary>Reads residuals encoded with hyperprior side information and reconstructs predictions.</summary>
        public static double[] ReadFrom(IBitInputStream input, double[] predictions)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (predictions == null)
            {
                throw new ArgumentNullException(nameof(predictions), "Predictions must not be null.");
            }

            double stepSize = new DcpDecimal().ReadFrom(input).DoubleValue();
            LatentHyperprior hyperprior = new LatentHyperprior(1.0).ReadFrom(input);
            return ReadPredicted(
                input,
                predictions,
                stepSize,
                new LaplaceLatentEntropyModel(DefaultAlphabetSize, hyperprior));
        }

        /// <summary>Reads residuals encoded with a caller-supplied entropy model and reconstructs predictions.</summary>
        public static double[] ReadFrom(IBitInputStream input, double[] predictions, LatentEntropyModel model)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (predictions == null)
            {
                throw new ArgumentNullException(nameof(predictions), "Predictions and model must not be null.");
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model), "Predictions and model must not be null.");
            }

            double stepSize = new DcpDecimal().ReadFrom(input).DoubleValue();
            return ReadPredicted(input, predictions, stepSize, model);
        }

        /// <summary>Writes a framed, arithmetic-coded residual sequence for the given entropy model.</summary>
        public static void WriteResiduals(IBitOutputStream output, int[] residuals, LatentEntropyModel model)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (residuals == null)
            {
                throw new ArgumentNullException(nameof(residuals), "Residuals and model must not be null.");
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model), "Residuals and model must not be null.");
            }

            int[] weights;
            int total;
            NormalizedWeights(model, out weights, out total);
            new UnsignedInteger((ulong)residuals.Length, 32).WriteTo(output);
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            for (int index = 0; index < residuals.Length; index++)
            {
                int residual = residuals[index];
                uint symbol = ZigZagUtil.ZigZagEncode32(residual);
                if (symbol >= (uint)weights.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(residuals), "Latent residual outside model alphabet: " + residual);
                }

                int cumulative = 0;
                for (int weightIndex = 0; weightIndex < (int)symbol; weightIndex++)
                {
                    cumulative += weights[weightIndex];
                }

                encoder.Encode(cumulative, cumulative + weights[(int)symbol], total);
            }

            encoder.Finish();
            new UnsignedInteger(0UL, 32).WriteTo(output);
        }

        /// <summary>Reads a framed, arithmetic-coded residual sequence for the given entropy model.</summary>
        public static int[] ReadResiduals(IBitInputStream input, LatentEntropyModel model)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model), "Model must not be null.");
            }

            ulong countLong = new UnsignedInteger(32).ReadFrom(input).Value;
            if (countLong > (ulong)int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(input), "Latent count out of range: " + countLong);
            }

            int count = (int)countLong;
            int[] residuals = new int[count];
            if (count == 0)
            {
                return residuals;
            }

            int[] weights;
            int total;
            NormalizedWeights(model, out weights, out total);
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            for (int index = 0; index < count; index++)
            {
                int value = decoder.Value(total);
                int cumulative = 0;
                int symbol = -1;
                for (int candidate = 0; candidate < weights.Length; candidate++)
                {
                    int next = cumulative + weights[candidate];
                    if (value < next)
                    {
                        symbol = candidate;
                        decoder.Update(cumulative, next, total);
                        break;
                    }

                    cumulative = next;
                }

                if (symbol < 0)
                {
                    throw new InvalidOperationException("Latent entropy model failed to decode symbol.");
                }

                residuals[index] = ZigZagUtil.ZigZagDecode32((uint)symbol);
            }

            return residuals;
        }

        private static double[] ReadPredicted(IBitInputStream input, double[] predictions, double stepSize, LatentEntropyModel model)
        {
            int[] residuals = ReadResiduals(input, model);
            if (residuals.Length != predictions.Length)
            {
                throw new ArgumentException("Latent residual count does not match predictions.");
            }

            return Reconstruct(residuals, predictions, stepSize);
        }

        private static void NormalizedWeights(LatentEntropyModel model, out int[] weights, out int total)
        {
            int alphabetSize = model.AlphabetSize();
            if (alphabetSize < 1 || alphabetSize > 65536)
            {
                throw new ArgumentOutOfRangeException(nameof(model), "Unsupported latent alphabet size: " + alphabetSize);
            }

            weights = new int[alphabetSize];
            double totalValue = 0.0;
            for (int symbol = 0; symbol < alphabetSize; symbol++)
            {
                double probability = model.Probability(symbol);
                if (double.IsNaN(probability) || double.IsInfinity(probability) || probability < 0.0)
                {
                    throw new ArgumentException("Invalid latent probability for symbol: " + symbol, nameof(model));
                }

                double weight = Math.Max(1.0, NumericUtil.JavaRound(probability * WeightScale));
                if (!NumericUtil.IsSafeInteger(weight) || weight > int.MaxValue)
                {
                    throw new ArgumentException("Latent model total weight out of range.", nameof(model));
                }

                weights[symbol] = (int)weight;
                totalValue += weight;
            }

            if (totalValue <= 0.0 || totalValue > MaximumTotalWeight || !NumericUtil.IsSafeInteger(totalValue) ||
                totalValue > int.MaxValue)
            {
                throw new ArgumentException("Latent model total weight out of range.", nameof(model));
            }

            total = (int)totalValue;
        }

        private static int QuantizeValue(double value, double stepSize)
        {
            ValidateStep(stepSize);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite: " + value);
            }

            double quantized = NumericUtil.JavaRound(value / stepSize);
            if (quantized < int.MinValue || quantized > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Quantized value out of range: " + quantized);
            }

            return (int)quantized;
        }

        private static void ValidateStep(double stepSize)
        {
            if (!(stepSize > 0.0) || double.IsNaN(stepSize) || double.IsInfinity(stepSize))
            {
                throw new ArgumentOutOfRangeException(nameof(stepSize), "Step size must be positive and finite.");
            }
        }

        private static void ValidatePair<TLeft, TRight>(
            TLeft[] left,
            TRight[] right,
            string message,
            string leftName,
            string rightName)
        {
            if (left == null)
            {
                throw new ArgumentNullException(leftName, message);
            }

            if (right == null)
            {
                throw new ArgumentNullException(rightName, message);
            }

            if (left.Length != right.Length)
            {
                throw new ArgumentException(message);
            }
        }
    }
}
