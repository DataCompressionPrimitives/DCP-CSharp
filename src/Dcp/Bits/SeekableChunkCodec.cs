using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Dcp.IO;

namespace Dcp.Bits
{
    /// <summary>Non-generic handle returned by a synchronous chunk task executor.</summary>
    public interface IChunkTaskHandle
    {
        /// <summary>Returns the task result.</summary>
        object GetResult();

        /// <summary>Cancels an outstanding task.</summary>
        void Cancel(bool mayInterrupt);
    }

    /// <summary>Typed handle returned by a synchronous chunk task executor.</summary>
    /// <typeparam name="T">The task result type.</typeparam>
    public interface IChunkTaskHandle<T> : IChunkTaskHandle
    {
        /// <summary>Returns the task result.</summary>
        T Get();
    }

    /// <summary>Convenience synchronous task handle with an optional cancellation callback.</summary>
    /// <typeparam name="T">The task result type.</typeparam>
    public sealed class ChunkTaskHandle<T> : IChunkTaskHandle<T>
    {
        private readonly Func<T> getter;
        private readonly Action<bool> canceller;

        /// <summary>Creates a handle over a result getter.</summary>
        public ChunkTaskHandle(Func<T> getter)
            : this(getter, null)
        {
        }

        /// <summary>Creates a handle over a result getter and cancellation callback.</summary>
        public ChunkTaskHandle(Func<T> getter, Action<bool> canceller)
        {
            if (getter == null)
            {
                throw new ArgumentNullException(nameof(getter));
            }

            this.getter = getter;
            this.canceller = canceller;
        }

        /// <inheritdoc />
        public T Get()
        {
            return getter();
        }

        /// <inheritdoc />
        object IChunkTaskHandle.GetResult()
        {
            return getter();
        }

        /// <inheritdoc />
        public void Cancel(bool mayInterrupt)
        {
            if (canceller != null)
            {
                canceller(mayInterrupt);
            }
        }
    }

    /// <summary>Synchronous executor abstraction for independent chunk tasks.</summary>
    public interface IChunkTaskExecutor
    {
        /// <summary>Runs or schedules a task and returns its result or a gettable handle.</summary>
        object Submit<T>(Func<T> task);
    }

    /// <summary>Callback-style synchronous executor accepting a task function.</summary>
    public delegate object ChunkTaskFunction(Func<object> task);

    /// <summary>Immutable container hint: total logical bytes and chunk size in bytes.</summary>
    public sealed class SeekableChunkHint : IEquatable<SeekableChunkHint>
    {
        private const long MaximumSafe = 9007199254740991L;

        private readonly long totalLengthValue;
        private readonly int chunkSizeValue;

        /// <summary>Creates a hint with total logical length and positive chunk size.</summary>
        public SeekableChunkHint(long totalLength, int chunkSize)
        {
            if (totalLength < 0L || totalLength > MaximumSafe)
            {
                throw new ArgumentOutOfRangeException(nameof(totalLength), "Total length must be a non-negative safe integer: " + totalLength);
            }

            if (chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize), "Chunk size must be positive: " + chunkSize);
            }

            totalLengthValue = totalLength;
            chunkSizeValue = chunkSize;
        }

        /// <summary>Returns the total logical length in bytes.</summary>
        public long TotalLength()
        {
            return totalLengthValue;
        }

        /// <summary>Returns the chunk size in bytes.</summary>
        public int ChunkSize()
        {
            return chunkSizeValue;
        }

        /// <inheritdoc />
        public bool Equals(SeekableChunkHint other)
        {
            if (ReferenceEquals(other, null))
            {
                return false;
            }

            return ReferenceEquals(this, other) ||
                (totalLengthValue == other.totalLengthValue && chunkSizeValue == other.chunkSizeValue);
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as SeekableChunkHint);
        }

        /// <summary>Returns a hash code compatible with the Java Long.hashCode and hint fields.</summary>
        public int HashCode()
        {
            uint high = (uint)((ulong)totalLengthValue >> 32);
            uint low = (uint)(totalLengthValue & 0xffffffffL);
            int longHash = unchecked((int)(low ^ high));
            return unchecked((31 * longHash) + chunkSizeValue);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return HashCode();
        }

        /// <summary>Returns a descriptive hint string.</summary>
        public override string ToString()
        {
            return "SeekableChunkCodec.Hint{totalLength=" +
                totalLengthValue.ToString(CultureInfo.InvariantCulture) +
                ", chunkSize=" + chunkSizeValue.ToString(CultureInfo.InvariantCulture) + "}";
        }
    }

    /// <summary>
    /// Independent-chunk container wrapping any bit-stream codec with seekable chunk hints.
    /// </summary>
    public sealed class SeekableChunkCodec : IBitStreamCodec<SeekableChunkHint>
    {
        private const byte Magic0 = 68;
        private const byte Magic1 = 67;
        private const byte Magic2 = 75;
        private const byte Magic3 = 49;
        private const int Version = 1;
        private const int MagicBytes = 4;
        private const int VersionBytes = 1;
        private const int BytesInAnInt = 4;
        private const int BytesInALong = 8;
        private const int HeaderBytes = MagicBytes + VersionBytes + BytesInAnInt + BytesInAnInt + BytesInALong;
        private const int OffsetBytes = BytesInALong;
        private const long MaximumSafe = 9007199254740991L;

        private readonly IBitStreamCodec<long?> delegateCodec;

        /// <summary>Creates a seekable chunk codec over a stateless delegate codec.</summary>
        public SeekableChunkCodec(IBitStreamCodec<long?> delegateCodec)
        {
            if (delegateCodec == null)
            {
                throw new ArgumentNullException(nameof(delegateCodec), "Delegate codec must not be null.");
            }

            this.delegateCodec = delegateCodec;
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, SeekableChunkHint hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Seekable chunk hint must not be null.");
            }

            if (hint.TotalLength() > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(hint), "Seekable chunk encode length exceeds array limit: " + hint.TotalLength());
            }

            int length = (int)hint.TotalLength();
            byte[] data = new byte[length];
            input.ReadBytes(data, 0, length);
            byte[] container = Encode(data, hint.ChunkSize());
            output.WriteBytes(container, 0, container.Length);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, SeekableChunkHint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int chunkSize;
            int chunkCount;
            long totalLength;
            try
            {
                byte[] magic = new byte[MagicBytes];
                input.ReadBytes(magic, 0, MagicBytes);
                ValidateMagic(magic);
                int version = input.ReadByte() & 0xff;
                if (version != Version)
                {
                    throw new InvalidDataException("Unsupported seekable chunk container version: " + version);
                }

                chunkSize = ReadIntFromStream(input);
                chunkCount = ReadIntFromStream(input);
                totalLength = ReadLongFromStream(input);
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException("Truncated seekable chunk container header.");
            }

            ValidateHeader(chunkSize, chunkCount, totalLength);
            if (totalLength > int.MaxValue)
            {
                throw new InvalidDataException("Seekable chunk decode length exceeds array limit: " + totalLength);
            }

            int expectedChunkCount = ChunkCountFor(totalLength, chunkSize);
            if (chunkCount != expectedChunkCount)
            {
                throw new InvalidDataException("Seekable chunk count does not match container lengths.");
            }

            if (hint != null && (hint.TotalLength() != totalLength || hint.ChunkSize() != chunkSize))
            {
                throw new ArgumentException("Seekable chunk hint does not match container header.", nameof(hint));
            }

            long[] offsets = new long[chunkCount + 1];
            try
            {
                for (int index = 0; index <= chunkCount; index++)
                {
                    offsets[index] = ReadLongFromStream(input);
                }
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException("Truncated seekable chunk container offset table.");
            }

            ValidateOffsets(offsets);
            long decodedTotal = 0L;
            for (int index = 0; index < chunkCount; index++)
            {
                long encodedLengthLong = offsets[index + 1] - offsets[index];
                if (encodedLengthLong < 0L || encodedLengthLong > int.MaxValue)
                {
                    throw new InvalidDataException("Seekable chunk encoded length out of range.");
                }

                int encodedLength = (int)encodedLengthLong;
                byte[] encoded = new byte[encodedLength];
                try
                {
                    input.ReadBytes(encoded, 0, encodedLength);
                }
                catch (EndOfStreamException)
                {
                    throw new InvalidDataException("Truncated seekable chunk container.");
                }

                long rawLengthLong = RawChunkLength(totalLength, chunkSize, chunkCount, index);
                if (rawLengthLong < 0L || rawLengthLong > int.MaxValue)
                {
                    throw new InvalidDataException("Seekable chunk raw length out of range.");
                }

                byte[] decoded = DecodeChunkBytes(encoded, 0, encodedLength, (int)rawLengthLong);
                output.WriteBytes(decoded, 0, decoded.Length);
                decodedTotal += decoded.Length;
            }

            if (decodedTotal != totalLength)
            {
                throw new InvalidDataException(
                    "Seekable chunk decoded length mismatch. Expected: " + totalLength +
                    " Actual: " + decodedTotal);
            }
        }

        /// <summary>Encodes all chunks sequentially.</summary>
        public byte[] Encode(byte[] data, int chunkSize)
        {
            return EncodeWithExecutor(data, chunkSize, null);
        }

        /// <summary>Encodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] EncodeWithExecutor(byte[] data, int chunkSize, object executor)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize), "Chunk size must be positive: " + chunkSize);
            }

            int chunkCount = ChunkCountFor(data.Length, chunkSize);
            List<byte[]> encodedChunks = MapTasks<byte[]>(
                chunkCount,
                executor,
                delegate (int chunkIndex)
                {
                    return delegate { return EncodeSingleChunk(data, chunkIndex, chunkSize); };
                });
            return BuildContainer(data.Length, chunkSize, chunkCount, encodedChunks);
        }

        /// <summary>Encodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] EncodeChunks(byte[] data, int chunkSize)
        {
            return EncodeWithExecutor(data, chunkSize, null);
        }

        /// <summary>Encodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] EncodeChunks(byte[] data, int chunkSize, object executor)
        {
            return EncodeWithExecutor(data, chunkSize, executor);
        }

        /// <summary>Decodes all chunks sequentially.</summary>
        public byte[] Decode(byte[] container)
        {
            return DecodeWithExecutor(container, null);
        }

        /// <summary>Decodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] DecodeWithExecutor(byte[] container, object executor)
        {
            if (container == null)
            {
                throw new ArgumentNullException(nameof(container));
            }

            Layout layout = ParseContainer(container);
            if (layout.TotalLength > int.MaxValue)
            {
                throw new InvalidDataException("Seekable chunk decode length exceeds array limit: " + layout.TotalLength);
            }

            byte[] result = new byte[(int)layout.TotalLength];
            if (layout.ChunkCount == 0)
            {
                return result;
            }

            List<byte[]> decodedChunks = MapTasks<byte[]>(
                layout.ChunkCount,
                executor,
                delegate (int chunkIndex)
                {
                    return delegate { return DecodeChunkInternal(container, layout, chunkIndex); };
                });
            for (int index = 0; index < layout.ChunkCount; index++)
            {
                byte[] decoded = decodedChunks[index];
                int rawOffset = (int)ChunkRawOffset(layout.ChunkSize, index);
                Buffer.BlockCopy(decoded, 0, result, rawOffset, decoded.Length);
            }

            return result;
        }

        /// <summary>Decodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] DecodeChunks(byte[] container)
        {
            return DecodeWithExecutor(container, null);
        }

        /// <summary>Decodes all chunks, optionally using a synchronous executor abstraction.</summary>
        public byte[] DecodeChunks(byte[] container, object executor)
        {
            return DecodeWithExecutor(container, executor);
        }

        /// <summary>Decodes one independently encoded chunk at chunkIndex.</summary>
        public byte[] DecodeChunk(byte[] container, int chunkIndex)
        {
            if (container == null)
            {
                throw new ArgumentNullException(nameof(container));
            }

            Layout layout = ParseContainer(container);
            return DecodeChunkInternal(container, layout, chunkIndex);
        }

        /// <summary>Returns the number of chunks declared by a container.</summary>
        public int ChunkCount(byte[] container)
        {
            return ParseContainer(container).ChunkCount;
        }

        /// <summary>Returns the chunk size declared by a container.</summary>
        public int ChunkSize(byte[] container)
        {
            return ParseContainer(container).ChunkSize;
        }

        /// <summary>Returns the total logical length declared by a container.</summary>
        public long TotalLength(byte[] container)
        {
            return ParseContainer(container).TotalLength;
        }

        private sealed class Layout
        {
            public int ChunkSize;
            public int ChunkCount;
            public long TotalLength;
            public int PayloadStart;
            public long[] Offsets;
        }

        private static byte[] BuildContainer(
            long totalLength,
            int chunkSize,
            int chunkCount,
            IList<byte[]> encodedChunks)
        {
            long tableBytes = ((long)chunkCount + 1L) * OffsetBytes;
            long totalBytesLong = AddExact(HeaderBytes, tableBytes, "Seekable chunk container too large.");
            for (int index = 0; index < encodedChunks.Count; index++)
            {
                totalBytesLong = AddExact(totalBytesLong, encodedChunks[index].Length, "Seekable chunk container too large.");
            }

            if (totalBytesLong > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(encodedChunks), "Seekable chunk container exceeds array limit: " + totalBytesLong);
            }

            byte[] container = new byte[(int)totalBytesLong];
            int position = 0;
            container[position++] = Magic0;
            container[position++] = Magic1;
            container[position++] = Magic2;
            container[position++] = Magic3;
            container[position++] = (byte)Version;
            WriteInt(container, position, chunkSize);
            position += BytesInAnInt;
            WriteInt(container, position, chunkCount);
            position += BytesInAnInt;
            WriteLong(container, position, totalLength);
            position += BytesInALong;
            long offset = 0L;
            for (int index = 0; index <= chunkCount; index++)
            {
                WriteLong(container, position, offset);
                position += OffsetBytes;
                if (index < chunkCount)
                {
                    offset += encodedChunks[index].Length;
                }
            }

            for (int index = 0; index < encodedChunks.Count; index++)
            {
                byte[] chunk = encodedChunks[index];
                Buffer.BlockCopy(chunk, 0, container, position, chunk.Length);
                position += chunk.Length;
            }

            return container;
        }

        private static Layout ParseContainer(byte[] container)
        {
            if (container == null)
            {
                throw new ArgumentNullException(nameof(container), "Container must not be null.");
            }

            if (container.Length < HeaderBytes)
            {
                throw new InvalidDataException("Truncated seekable chunk container header.");
            }

            byte[] magic = new byte[MagicBytes];
            Buffer.BlockCopy(container, 0, magic, 0, MagicBytes);
            ValidateMagic(magic);
            int version = container[MagicBytes] & 0xff;
            if (version != Version)
            {
                throw new InvalidDataException("Unsupported seekable chunk container version: " + version);
            }

            int position = MagicBytes + VersionBytes;
            int chunkSize = ReadInt(container, position);
            position += BytesInAnInt;
            int chunkCount = ReadInt(container, position);
            position += BytesInAnInt;
            long totalLength = ReadLong(container, position);
            position += BytesInALong;
            ValidateHeader(chunkSize, chunkCount, totalLength);
            int expectedChunkCount = ChunkCountFor(totalLength, chunkSize);
            if (chunkCount != expectedChunkCount)
            {
                throw new InvalidDataException("Seekable chunk count does not match container lengths.");
            }

            long tableBytes = ((long)chunkCount + 1L) * OffsetBytes;
            long payloadStartLong = HeaderBytes + tableBytes;
            if (payloadStartLong > container.Length)
            {
                throw new InvalidDataException("Truncated seekable chunk offset table.");
            }

            long[] offsets = new long[chunkCount + 1];
            for (int index = 0; index <= chunkCount; index++)
            {
                offsets[index] = ReadLong(container, position);
                position += OffsetBytes;
            }

            ValidateOffsets(offsets);
            int payloadStart = (int)payloadStartLong;
            if (offsets[chunkCount] > container.Length - payloadStart)
            {
                throw new InvalidDataException("Truncated seekable chunk payload.");
            }

            if (payloadStart + offsets[chunkCount] != container.Length)
            {
                throw new InvalidDataException("Seekable chunk container has trailing bytes.");
            }

            Layout layout = new Layout();
            layout.ChunkSize = chunkSize;
            layout.ChunkCount = chunkCount;
            layout.TotalLength = totalLength;
            layout.PayloadStart = payloadStart;
            layout.Offsets = offsets;
            return layout;
        }

        private static void ValidateHeader(int chunkSize, int chunkCount, long totalLength)
        {
            if (chunkSize <= 0)
            {
                throw new InvalidDataException("Chunk size must be positive: " + chunkSize);
            }

            if (chunkCount < 0)
            {
                throw new InvalidDataException("Chunk count must be non-negative: " + chunkCount);
            }

            if (totalLength < 0L)
            {
                throw new InvalidDataException("Total length must be non-negative: " + totalLength);
            }
        }

        private static void ValidateOffsets(long[] offsets)
        {
            if (offsets.Length == 0 || offsets[0] != 0L)
            {
                throw new InvalidDataException("Seekable chunk offset table must start at zero.");
            }

            for (int index = 1; index < offsets.Length; index++)
            {
                if (offsets[index] < offsets[index - 1])
                {
                    throw new InvalidDataException("Seekable chunk offsets must be non-decreasing.");
                }

                long length = offsets[index] - offsets[index - 1];
                if (length > int.MaxValue)
                {
                    throw new InvalidDataException("Seekable chunk encoded length out of range.");
                }
            }
        }

        private static void ValidateMagic(byte[] magic)
        {
            if (magic.Length < MagicBytes ||
                magic[0] != Magic0 || magic[1] != Magic1 || magic[2] != Magic2 || magic[3] != Magic3)
            {
                throw new InvalidDataException("Invalid seekable chunk container magic.");
            }
        }

        private static int ChunkCountFor(long totalLength, int chunkSize)
        {
            if (totalLength == 0L)
            {
                return 0;
            }

            long remainder = totalLength % chunkSize;
            long count = ((totalLength - remainder) / chunkSize) + (remainder == 0L ? 0L : 1L);
            if (count > int.MaxValue)
            {
                throw new InvalidDataException("Seekable chunk count exceeds array limit: " + count);
            }

            return (int)count;
        }

        private static long RawChunkLength(long totalLength, int chunkSize, int chunkCount, int index)
        {
            if (index < chunkCount - 1)
            {
                return chunkSize;
            }

            return totalLength - ((long)(chunkCount - 1) * chunkSize);
        }

        private static long ChunkRawOffset(int chunkSize, int index)
        {
            return (long)index * chunkSize;
        }

        private static long AddExact(long left, long right, string message)
        {
            if (left > MaximumSafe - right)
            {
                throw new ArgumentOutOfRangeException(nameof(right), message);
            }

            return left + right;
        }

        private static int ReadInt(byte[] source, int offset)
        {
            int value = 0;
            for (int index = 0; index < BytesInAnInt; index++)
            {
                value = (value << 8) | (source[offset + index] & 0xff);
            }

            return value;
        }

        private static long ReadLong(byte[] source, int offset)
        {
            long hi = 0L;
            for (int index = 0; index < 4; index++)
            {
                hi = (hi * 256L) + (source[offset + index] & 0xff);
            }

            long lo = 0L;
            for (int index = 0; index < 4; index++)
            {
                lo = (lo * 256L) + (source[offset + 4 + index] & 0xff);
            }

            return LongFromWords(hi, lo);
        }

        private static void WriteInt(byte[] destination, int offset, int value)
        {
            for (int index = 0; index < BytesInAnInt; index++)
            {
                destination[offset + index] = (byte)((value >> (8 * (BytesInAnInt - 1 - index))) & 0xff);
            }
        }

        private static void WriteLong(byte[] destination, int offset, long value)
        {
            if (value < 0L || value > MaximumSafe)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Seekable chunk long value out of range.");
            }

            long high = value / 4294967296L;
            long low = value % 4294967296L;
            for (int index = 0; index < 4; index++)
            {
                destination[offset + index] = (byte)((high >> (8 * (3 - index))) & 0xff);
            }

            for (int index = 0; index < 4; index++)
            {
                destination[offset + 4 + index] = (byte)((low >> (8 * (3 - index))) & 0xff);
            }
        }

        private static long ReadLongFromStream(IBitInputStream input)
        {
            long hi = 0L;
            for (int index = 0; index < 4; index++)
            {
                hi = (hi * 256L) + (input.ReadByte() & 0xff);
            }

            long lo = 0L;
            for (int index = 0; index < 4; index++)
            {
                lo = (lo * 256L) + (input.ReadByte() & 0xff);
            }

            return LongFromWords(hi, lo);
        }

        private static int ReadIntFromStream(IBitInputStream input)
        {
            int value = 0;
            for (int index = 0; index < BytesInAnInt; index++)
            {
                value = (value << 8) | (input.ReadByte() & 0xff);
            }

            return value;
        }

        private static long LongFromWords(long hi, long lo)
        {
            long signedHi = hi >= 2147483648L ? hi - 4294967296L : hi;
            long value = (signedHi * 4294967296L) + lo;
            if (value < -MaximumSafe || value > MaximumSafe)
            {
                throw new InvalidDataException("Seekable chunk long value out of range.");
            }

            return value;
        }

        private byte[] EncodeSingleChunk(byte[] data, int chunkIndex, int chunkSize)
        {
            int rawOffset = (int)ChunkRawOffset(chunkSize, chunkIndex);
            int rawLength = Math.Min(chunkSize, data.Length - rawOffset);
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            delegateCodec.EncodeTo(output, new ByteArrayBitInputStream(data, rawOffset, rawLength), rawLength);
            return output.ToByteArray();
        }

        private byte[] DecodeChunkInternal(byte[] container, Layout layout, int chunkIndex)
        {
            if (chunkIndex < 0 || chunkIndex >= layout.ChunkCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(chunkIndex),
                    "Chunk index out of range. Index: " + chunkIndex + " Chunk count: " + layout.ChunkCount);
            }

            long encodedOffsetLong = layout.PayloadStart + layout.Offsets[chunkIndex];
            long encodedLengthLong = layout.Offsets[chunkIndex + 1] - layout.Offsets[chunkIndex];
            if (encodedOffsetLong < 0L || encodedOffsetLong > container.Length ||
                encodedLengthLong < 0L || encodedLengthLong > int.MaxValue)
            {
                throw new InvalidDataException("Seekable chunk offset table is invalid.");
            }

            int encodedOffset = (int)encodedOffsetLong;
            int encodedLength = (int)encodedLengthLong;
            if (encodedOffset + encodedLength > container.Length)
            {
                throw new InvalidDataException("Seekable chunk offset table is invalid.");
            }

            long rawLengthLong = RawChunkLength(layout.TotalLength, layout.ChunkSize, layout.ChunkCount, chunkIndex);
            if (rawLengthLong < 0L || rawLengthLong > int.MaxValue)
            {
                throw new InvalidDataException("Seekable chunk raw length out of range.");
            }

            return DecodeChunkBytes(container, encodedOffset, encodedLength, (int)rawLengthLong);
        }

        private byte[] DecodeChunkBytes(byte[] encoded, int encodedOffset, int encodedLength, int expectedRawLength)
        {
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            try
            {
                delegateCodec.DecodeFrom(
                    new ByteArrayBitInputStream(encoded, encodedOffset, encodedLength),
                    output,
                    expectedRawLength);
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException("Truncated seekable chunk payload.");
            }

            byte[] decoded = output.ToByteArray();
            if (decoded.Length != expectedRawLength)
            {
                throw new InvalidDataException(
                    "Seekable chunk raw length mismatch. Expected: " + expectedRawLength +
                    " Actual: " + decoded.Length);
            }

            return decoded;
        }

        private static List<T> MapTasks<T>(int count, object executor, Func<int, Func<T>> taskAt)
        {
            List<T> results = new List<T>(count);
            if (count == 0)
            {
                return results;
            }

            if (executor == null)
            {
                for (int index = 0; index < count; index++)
                {
                    results.Add(taskAt(index)());
                }

                return results;
            }

            List<object> handles = new List<object>(count);
            try
            {
                for (int index = 0; index < count; index++)
                {
                    Func<T> task = taskAt(index);
                    object raw = SubmitTask(executor, task);
                    if (raw is Task)
                    {
                        throw new ArgumentException("Asynchronous chunk executors are not supported.", nameof(executor));
                    }

                    handles.Add(raw);
                }

                for (int index = 0; index < handles.Count; index++)
                {
                    results.Add(ResolveTaskResult<T>(handles[index]));
                }

                return results;
            }
            catch
            {
                CancelTasks(handles);
                throw;
            }
        }

        private static object SubmitTask<T>(object executor, Func<T> task)
        {
            ChunkTaskFunction function = executor as ChunkTaskFunction;
            if (function != null)
            {
                return function(delegate { return (object)task(); });
            }

            IChunkTaskExecutor taskExecutor = executor as IChunkTaskExecutor;
            if (taskExecutor != null)
            {
                return taskExecutor.Submit<T>(task);
            }

            throw new ArgumentException("Chunk executor must provide submit(task).", nameof(executor));
        }

        private static T ResolveTaskResult<T>(object raw)
        {
            if (raw == null)
            {
                return default(T);
            }

            IChunkTaskHandle handle = raw as IChunkTaskHandle;
            if (handle != null)
            {
                return (T)handle.GetResult();
            }

            Delegate action = raw as Delegate;
            if (action != null)
            {
                return (T)action.DynamicInvoke();
            }

            return (T)raw;
        }

        private static void CancelTasks(List<object> handles)
        {
            for (int index = 0; index < handles.Count; index++)
            {
                IChunkTaskHandle handle = handles[index] as IChunkTaskHandle;
                if (handle != null)
                {
                    try
                    {
                        handle.Cancel(true);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }
}
