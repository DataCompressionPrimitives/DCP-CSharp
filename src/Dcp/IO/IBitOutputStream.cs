using System;
using System.Collections.Generic;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Streaming bit and byte output abstraction with metrics.
    /// </summary>
    public interface IBitOutputStream : IDisposable
    {
        /// <summary>Writes one bit to the stream.</summary>
        void WriteBit(Bit bit);

        /// <summary>Writes one byte to the stream.</summary>
        void WriteByte(byte value);

        /// <summary>Writes bytes from the source range.</summary>
        void WriteBytes(byte[] data, int offset, int length);

        /// <summary>Writes a sequence of bits.</summary>
        void WriteBits(IEnumerable<Bit> bits);

        /// <summary>Flushes any partial byte and buffered output.</summary>
        void FlushBits();

        /// <summary>Returns live counters for this stream.</summary>
        BitStreamMetrics Metrics { get; }
    }
}
