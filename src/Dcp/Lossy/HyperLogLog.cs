using System;
using System.IO;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Lossy
{
    /// <summary>HyperLogLog cardinality estimator with register SerDe.</summary>
    public sealed class HyperLogLog
    {
        private static readonly LongBits MurmurMultiplier1 = new LongBits(0xff51afd7U, 0xed558ccdU);
        private static readonly LongBits MurmurMultiplier2 = new LongBits(0xc4ceb9feU, 0x1a85ec53U);

        private readonly int precisionValue;
        private readonly byte[] registers;

        /// <summary>Creates a HyperLogLog sketch with precision in the range 4-16.</summary>
        public HyperLogLog(int precision)
        {
            if (precision < 4 || precision > 16)
            {
                throw new ArgumentOutOfRangeException(nameof(precision), "Precision must be in range 4-16: " + precision);
            }

            precisionValue = precision;
            registers = new byte[1 << precision];
        }

        private static LongBits Mix64(LongBits value)
        {
            LongBits hashed = LossySupport.ToLongBits(value);
            hashed = LossySupport.MultiplyLongBits(
                LossySupport.XorLongBits(hashed, LossySupport.ShiftRightUnsignedLongBits(hashed, 33)),
                MurmurMultiplier1);
            hashed = LossySupport.MultiplyLongBits(
                LossySupport.XorLongBits(hashed, LossySupport.ShiftRightUnsignedLongBits(hashed, 33)),
                MurmurMultiplier2);
            return LossySupport.XorLongBits(hashed, LossySupport.ShiftRightUnsignedLongBits(hashed, 33));
        }

        /// <summary>Adds a 64-bit value to the sketch.</summary>
        public void Add(LongBits value)
        {
            LongBits hashed = Mix64(value);
            int index = (int)LossySupport.ShiftRightUnsignedLongBits(hashed, 64 - precisionValue).Lo;
            LongBits remaining = LossySupport.ShiftLeftLongBits(hashed, precisionValue);
            int leadingZeros = remaining.Hi == 0U && remaining.Lo == 0U
                ? 64 - precisionValue + 1
                : LossySupport.NumberOfLeadingZerosLongBits(remaining) + 1;
            if (leadingZeros > (registers[index] & 0xff))
            {
                registers[index] = (byte)Math.Min(255, leadingZeros);
            }
        }

        /// <summary>Adds a safe integer value to the sketch.</summary>
        public void Add(long value)
        {
            Add(LossySupport.ToLongBits(value));
        }

        /// <summary>Returns the HyperLogLog cardinality estimate.</summary>
        public double Estimate()
        {
            int registerCount = registers.Length;
            double alpha;
            if (registerCount == 16)
            {
                alpha = 0.673;
            }
            else if (registerCount == 32)
            {
                alpha = 0.697;
            }
            else if (registerCount == 64)
            {
                alpha = 0.709;
            }
            else
            {
                alpha = 0.7213 / (1.0 + (1.079 / registerCount));
            }

            double sum = 0.0;
            int zeroCount = 0;
            for (int index = 0; index < registers.Length; index++)
            {
                int value = registers[index] & 0xff;
                int shift = value & 63;
                double divisor = shift == 63 ? -9223372036854775808.0 : Math.Pow(2.0, shift);
                sum += 1.0 / divisor;
                if (value == 0)
                {
                    zeroCount++;
                }
            }

            double estimate = alpha * registerCount * registerCount / sum;
            if (estimate <= 2.5 * registerCount && zeroCount > 0)
            {
                estimate = registerCount * Math.Log(registerCount / (double)zeroCount);
            }

            return estimate;
        }

        /// <summary>Writes the precision and register bytes.</summary>
        public void WriteTo(IBitOutputStream output)
        {
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            new UnsignedInteger((ulong)precisionValue, 16).WriteTo(outStream);
            outStream.WriteBytes(registers, 0, registers.Length);
        }

        /// <summary>Reads a HyperLogLog sketch written by <see cref="WriteTo"/>.</summary>
        public static HyperLogLog ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            ulong precision = new UnsignedInteger(16).ReadFrom(source).Value;
            if (precision < 4UL || precision > 16UL)
            {
                throw new InvalidDataException("Invalid HyperLogLog precision: " + precision);
            }

            HyperLogLog decoded = new HyperLogLog((int)precision);
            source.ReadBytes(decoded.registers, 0, decoded.registers.Length);
            return decoded;
        }
    }
}
