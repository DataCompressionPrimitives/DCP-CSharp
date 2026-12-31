using System;
using System.Collections.Generic;

namespace Dcp.Specialized
{
    /// <summary>Content-defined chunking using a polynomial rolling hash boundary condition.</summary>
    public static class ContentDefinedChunker
    {
        /// <summary>Splits data into deterministic chunks bounded by minimum and maximum sizes.</summary>
        public static ChunkDescriptor[] Chunk(byte[] data, int minimumChunkSize, int maximumChunkSize, int averageChunkSize, long baseValue)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (minimumChunkSize < 1 || maximumChunkSize < minimumChunkSize)
            {
                throw new ArgumentException("Invalid content-defined chunk bounds.");
            }

            if (averageChunkSize < 1 || (averageChunkSize & (averageChunkSize - 1)) != 0)
            {
                throw new ArgumentException("Average chunk size must be a power of two.", nameof(averageChunkSize));
            }

            int mask = averageChunkSize - 1;
            int windowSize = Math.Min(32, minimumChunkSize);
            List<ChunkDescriptor> chunks = new List<ChunkDescriptor>();
            int start = 0;
            while (start < data.Length)
            {
                int remaining = data.Length - start;
                int limit = maximumChunkSize > remaining ? data.Length : start + maximumChunkSize;
                RollingHash rolling = new RollingHash(windowSize, baseValue);
                int end = limit;
                for (int position = start; position < limit; position++)
                {
                    if (position - start < windowSize)
                    {
                        rolling.Append(data[position]);
                    }
                    else
                    {
                        rolling.Slide(data[position - windowSize], data[position]);
                    }

                    int length = position - start + 1;
                    if (length >= minimumChunkSize &&
                        (((rolling.LowBits() & (uint)mask) == 0) || length == maximumChunkSize))
                    {
                        end = position + 1;
                        break;
                    }
                }

                chunks.Add(new ChunkDescriptor(start, end - start));
                start = end;
            }

            return chunks.ToArray();
        }

        /// <summary>Immutable offset-length chunk descriptor.</summary>
        public sealed class ChunkDescriptor
        {
            /// <summary>Creates a chunk descriptor.</summary>
            public ChunkDescriptor(int offset, int length)
            {
                Offset = offset;
                Length = length;
            }

            /// <summary>The chunk offset in bytes.</summary>
            public int Offset { get; private set; }

            /// <summary>The chunk length in bytes.</summary>
            public int Length { get; private set; }
        }
    }
}
