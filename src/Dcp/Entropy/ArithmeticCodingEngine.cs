using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Entropy
{
    /// <summary>Shared 32-bit arithmetic coding engine for multi-symbol and binary codecs.</summary>
    public static class ArithmeticCodingEngine
    {
        /// <summary>Bit mask for the 32-bit coding state.</summary>
        public const ulong Mask = 4294967295UL;

        /// <summary>Half of the 32-bit coding range.</summary>
        public const ulong Half = 2147483648UL;

        /// <summary>Quarter of the 32-bit coding range.</summary>
        public const ulong Quarter = 1073741824UL;

        /// <summary>Three quarters of the 32-bit coding range.</summary>
        public const ulong ThreeQuarters = 3221225472UL;

        private static void ValidateInterval(int symbolLow, int symbolHigh, int total)
        {
            if (symbolLow < 0 || symbolHigh < 0 || total <= 0 || symbolLow >= symbolHigh || symbolHigh > total)
            {
                throw new ArgumentOutOfRangeException(nameof(symbolLow), "Invalid arithmetic coding interval.");
            }
        }

        private static void ValidateTotal(int total)
        {
            if (total <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total), "Total must be positive. Total: " + total);
            }
        }

        /// <summary>Streaming arithmetic encoder writing bits to a bit output stream.</summary>
        public sealed class Encoder
        {
            private readonly IBitOutputStream output;
            private ulong low;
            private ulong high = Mask;
            private int pendingBits;

            /// <summary>Creates an encoder writing to the given bit output stream.</summary>
            public Encoder(IBitOutputStream output)
            {
                if (output == null)
                {
                    throw new ArgumentNullException(nameof(output));
                }

                this.output = output;
            }

            /// <summary>Encodes a symbol interval [symbolLow, symbolHigh) out of total.</summary>
            public void Encode(int symbolLow, int symbolHigh, int total)
            {
                ValidateInterval(symbolLow, symbolHigh, total);
                ulong range = high - low + 1UL;
                ulong newLow = low + ((range * (ulong)symbolLow) / (ulong)total);
                ulong newHigh = low + ((range * (ulong)symbolHigh) / (ulong)total) - 1UL;
                low = newLow;
                high = newHigh;
                while (true)
                {
                    if (high < Half)
                    {
                        OutputBit(false);
                        OutputPendingBits(true);
                    }
                    else if (low >= Half)
                    {
                        OutputBit(true);
                        OutputPendingBits(false);
                        low -= Half;
                        high -= Half;
                    }
                    else if (low >= Quarter && high < ThreeQuarters)
                    {
                        pendingBits++;
                        low -= Quarter;
                        high -= Quarter;
                    }
                    else
                    {
                        break;
                    }

                    low = (low * 2UL) & Mask;
                    high = ((high * 2UL) + 1UL) & Mask;
                }
            }

            /// <summary>Flushes the final pending bits to the output stream.</summary>
            public void Finish()
            {
                pendingBits++;
                if (low < Quarter)
                {
                    OutputBit(false);
                    OutputPendingBits(true);
                }
                else
                {
                    OutputBit(true);
                    OutputPendingBits(false);
                }
            }

            private void OutputPendingBits(bool bitValue)
            {
                for (int pending = 0; pending < pendingBits; pending++)
                {
                    OutputBit(bitValue);
                }

                pendingBits = 0;
            }

            private void OutputBit(bool bitValue)
            {
                output.WriteBit(bitValue ? Bit.True : Bit.False);
            }
        }

        /// <summary>Streaming arithmetic decoder reading bits from a bit input stream.</summary>
        public sealed class Decoder
        {
            private readonly IBitInputStream input;
            private ulong low;
            private ulong high = Mask;
            private ulong code;

            /// <summary>Creates a decoder reading from the given bit input stream.</summary>
            public Decoder(IBitInputStream input)
            {
                if (input == null)
                {
                    throw new ArgumentNullException(nameof(input));
                }

                this.input = input;
                for (int bitIndex = 0; bitIndex < 32; bitIndex++)
                {
                    code = ((code * 2UL) + (ulong)input.ReadBit().IntValue) & Mask;
                }
            }

            /// <summary>Returns the decoded cumulative value in [0, total).</summary>
            public int Value(int total)
            {
                ValidateTotal(total);
                ulong range = high - low + 1UL;
                ulong scaledValue = code - low + 1UL;
                if (scaledValue == 0)
                {
                    throw new InvalidOperationException("Arithmetic coding state is out of range.");
                }

                ulong value = (((scaledValue * (ulong)total) - 1UL) / range);
                if (value > int.MaxValue)
                {
                    throw new InvalidDataException("Arithmetic coding value out of range.");
                }

                return (int)value;
            }

            /// <summary>Updates the decoder state with the decoded symbol interval [symbolLow, symbolHigh).</summary>
            public void Update(int symbolLow, int symbolHigh, int total)
            {
                ValidateInterval(symbolLow, symbolHigh, total);
                ulong range = high - low + 1UL;
                ulong newLow = low + ((range * (ulong)symbolLow) / (ulong)total);
                ulong newHigh = low + ((range * (ulong)symbolHigh) / (ulong)total) - 1UL;
                low = newLow;
                high = newHigh;
                while (true)
                {
                    if (high < Half)
                    {
                    }
                    else if (low >= Half)
                    {
                        low -= Half;
                        high -= Half;
                        code -= Half;
                    }
                    else if (low >= Quarter && high < ThreeQuarters)
                    {
                        low -= Quarter;
                        high -= Quarter;
                        code -= Quarter;
                    }
                    else
                    {
                        break;
                    }

                    low = (low * 2UL) & Mask;
                    high = ((high * 2UL) + 1UL) & Mask;
                    code = ((code * 2UL) + (ulong)input.ReadBit().IntValue) & Mask;
                }
            }
        }
    }
}
