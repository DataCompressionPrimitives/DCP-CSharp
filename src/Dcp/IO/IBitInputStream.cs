using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Streaming bit and byte input abstraction with metrics.
    /// </summary>
    public interface IBitInputStream
    {
        /// <summary>Reads one bit from the stream.</summary>
        Bit ReadBit();

        /// <summary>Reads one byte from the stream.</summary>
        byte ReadByte();

        /// <summary>Reads bytes into the destination range.</summary>
        void ReadBytes(byte[] destination, int offset, int length);

        /// <summary>Reads a fixed number of bits.</summary>
        Bit[] ReadBits(int count);

        /// <summary>Skips a fixed number of bits.</summary>
        void SkipBits(int count);

        /// <summary>Returns live counters for this stream.</summary>
        BitStreamMetrics Metrics { get; }
    }
}
