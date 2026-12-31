using System.Text;

namespace Dcp.Bits
{
    /// <summary>
    /// Mutable counters describing traffic through a bit stream implementation.
    /// </summary>
    public sealed class BitStreamMetrics
    {
        /// <summary>Creates a zeroed metrics instance.</summary>
        public BitStreamMetrics()
        {
        }

        /// <summary>Returns a new zeroed metrics instance.</summary>
        public static BitStreamMetrics Empty
        {
            get { return new BitStreamMetrics(); }
        }

        /// <summary>The total number of bits read.</summary>
        public long BitsRead { get; private set; }

        /// <summary>The total number of bits written.</summary>
        public long BitsWritten { get; private set; }

        /// <summary>The total number of bytes read.</summary>
        public long BytesRead { get; private set; }

        /// <summary>The total number of bytes written.</summary>
        public long BytesWritten { get; private set; }

        /// <summary>The number of flush operations performed.</summary>
        public long Flushes { get; private set; }

        /// <summary>Records one bit read.</summary>
        public void RecordBitRead()
        {
            BitsRead++;
        }

        /// <summary>Records a number of bits read.</summary>
        public void RecordBitsRead(long count)
        {
            BitsRead += count;
        }

        /// <summary>Records one byte read and its eight bits.</summary>
        public void RecordByteRead()
        {
            BytesRead++;
            BitsRead += 8;
        }

        /// <summary>Records a number of bytes read and their bits.</summary>
        public void RecordBytesRead(long count)
        {
            BytesRead += count;
            BitsRead += count * 8;
        }

        /// <summary>Records one bit written.</summary>
        public void RecordBitWrite()
        {
            BitsWritten++;
        }

        /// <summary>Records a number of bits written.</summary>
        public void RecordBitsWritten(long count)
        {
            BitsWritten += count;
        }

        /// <summary>Records one byte written and its eight bits.</summary>
        public void RecordByteWrite()
        {
            BytesWritten++;
            BitsWritten += 8;
        }

        /// <summary>Records a number of bytes written and their bits.</summary>
        public void RecordBytesWritten(long count)
        {
            BytesWritten += count;
            BitsWritten += count * 8;
        }

        /// <summary>Records one flush operation.</summary>
        public void RecordFlush()
        {
            Flushes++;
        }

        /// <summary>Resets all counters to zero.</summary>
        public void Reset()
        {
            BitsRead = 0;
            BitsWritten = 0;
            BytesRead = 0;
            BytesWritten = 0;
            Flushes = 0;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("BitsRead=").Append(BitsRead);
            builder.Append(", BitsWritten=").Append(BitsWritten);
            builder.Append(", BytesRead=").Append(BytesRead);
            builder.Append(", BytesWritten=").Append(BytesWritten);
            builder.Append(", Flushes=").Append(Flushes);
            return builder.ToString();
        }
    }
}
