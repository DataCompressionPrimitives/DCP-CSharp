using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Zstandard frame codec using the valid raw and RLE block subset.</summary>
    public sealed class ZstandardCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const byte Magic0 = 0x28;
        private const byte Magic1 = 0xb5;
        private const byte Magic2 = 0x2f;
        private const byte Magic3 = 0xfd;
        private const int FrameHeaderFcsFlag = 2;
        private const int FrameHeaderSingleSegment = 1;
        private const int FrameHeaderFcsBytes = 4;
        private const long MaximumFrameContentSize = 0xffffffffL;
        private const int FrameHeaderDescriptor = (FrameHeaderFcsFlag << 6) | (FrameHeaderSingleSegment << 5);
        private const int FrameContentSizeTwoByteOffset = 256;
        private const int BlockHeaderBytes = 3;
        private const int BlockLastFlagBits = 1;
        private const int BlockTypeBits = 2;
        private const int BlockTypeMask = (1 << BlockTypeBits) - 1;
        private const int BlockSizeShift = BlockLastFlagBits + BlockTypeBits;
        private const int BlockSizeBits = (BlockHeaderBytes * DcpConstants.BitsInAByte) - BlockSizeShift;
        private const int BlockSizeMask = (1 << BlockSizeBits) - 1;
        private const int MaximumBlockSize = 128 * 1024;
        private const int EncodeBlockSize = MaximumBlockSize / 2;
        private const int BlockTypeRaw = 0;
        private const int BlockTypeRle = 1;

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "Zstandard");
            output.WriteByte(Magic0);
            output.WriteByte(Magic1);
            output.WriteByte(Magic2);
            output.WriteByte(Magic3);
            output.WriteByte(FrameHeaderDescriptor);
            BitUtil.WriteLittleEndian(output, (ulong)length, FrameHeaderFcsBytes);
            if (length == 0)
            {
                WriteBlockHeader(output, true, BlockTypeRaw, 0);
                return;
            }

            byte[] chunk = new byte[EncodeBlockSize];
            int remaining = length;
            while (remaining > 0)
            {
                int chunkSize = Math.Min(EncodeBlockSize, remaining);
                input.ReadBytes(chunk, 0, chunkSize);
                bool lastBlock = chunkSize >= remaining;
                byte firstByte = chunk[0];
                bool uniform = true;
                for (int index = 1; index < chunkSize; index++)
                {
                    if (chunk[index] != firstByte)
                    {
                        uniform = false;
                        break;
                    }
                }

                if (uniform)
                {
                    WriteBlockHeader(output, lastBlock, BlockTypeRle, chunkSize);
                    output.WriteByte(firstByte);
                }
                else
                {
                    WriteBlockHeader(output, lastBlock, BlockTypeRaw, chunkSize);
                    output.WriteBytes(chunk, 0, chunkSize);
                }

                remaining -= chunkSize;
            }
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input.ReadByte() != Magic0 || input.ReadByte() != Magic1 || input.ReadByte() != Magic2 || input.ReadByte() != Magic3)
            {
                throw new InvalidDataException("Invalid Zstandard magic number.");
            }

            byte descriptor = input.ReadByte();
            if ((descriptor & 0x08) != 0)
            {
                throw new InvalidDataException("Reserved Zstandard frame header bit is set.");
            }

            int fcsFlag = (descriptor >> 6) & 3;
            bool singleSegment = ((descriptor >> 5) & 1) != 0;
            if (((descriptor >> 2) & 1) != 0)
            {
                throw new InvalidDataException("Zstandard content checksum is not supported.");
            }

            int dictionaryFlag = descriptor & 3;
            if (!singleSegment)
            {
                input.ReadByte();
            }

            int dictionaryBytes = dictionaryFlag == 1 ? 1 : dictionaryFlag == 2 ? 2 : dictionaryFlag == 3 ? 4 : 0;
            for (int index = 0; index < dictionaryBytes; index++)
            {
                input.ReadByte();
            }

            int fcsBytes = fcsFlag == 0 ? (singleSegment ? 1 : 0) : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8;
            long expectedLength = -1;
            if (fcsBytes > 0)
            {
                ulong rawLength;
                if (fcsBytes == 8)
                {
                    ulong low = BitUtil.ReadLittleEndian(input, 7);
                    byte high = input.ReadByte();
                    if (high != 0)
                    {
                        throw new InvalidDataException("Zstandard content size out of range.");
                    }

                    rawLength = low;
                }
                else
                {
                    rawLength = BitUtil.ReadLittleEndian(input, fcsBytes);
                }

                if (rawLength > (ulong)long.MaxValue)
                {
                    throw new InvalidDataException("Zstandard content size out of range.");
                }

                expectedLength = (long)rawLength;
                if (fcsBytes == 2)
                {
                    expectedLength += FrameContentSizeTwoByteOffset;
                }

                if (expectedLength < 0 || expectedLength > MaximumFrameContentSize)
                {
                    throw new InvalidDataException("Zstandard content size out of range: " + expectedLength);
                }
            }

            byte[] copyBuffer = new byte[8192];
            byte[] rleBuffer = new byte[8192];
            long decodedBytes = 0;
            bool lastBlock = false;
            while (!lastBlock)
            {
                int blockHeader = input.ReadByte() | (input.ReadByte() << 8) | (input.ReadByte() << 16);
                lastBlock = (blockHeader & 1) != 0;
                int blockType = (blockHeader >> BlockLastFlagBits) & BlockTypeMask;
                int blockSize = (blockHeader >> BlockSizeShift) & BlockSizeMask;
                if (blockSize > MaximumBlockSize)
                {
                    throw new InvalidDataException("Zstandard block size exceeds maximum: " + blockSize);
                }

                if (blockType == BlockTypeRaw)
                {
                    int remaining = blockSize;
                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(copyBuffer.Length, remaining);
                        input.ReadBytes(copyBuffer, 0, chunkSize);
                        output.WriteBytes(copyBuffer, 0, chunkSize);
                        remaining -= chunkSize;
                        decodedBytes += chunkSize;
                    }
                }
                else if (blockType == BlockTypeRle)
                {
                    byte value = input.ReadByte();
                    int fillSize = Math.Min(rleBuffer.Length, blockSize);
                    for (int index = 0; index < fillSize; index++)
                    {
                        rleBuffer[index] = value;
                    }

                    int remaining = blockSize;
                    while (remaining > 0)
                    {
                        int chunkSize = Math.Min(fillSize, remaining);
                        output.WriteBytes(rleBuffer, 0, chunkSize);
                        remaining -= chunkSize;
                        decodedBytes += chunkSize;
                    }
                }
                else if (blockType == 2)
                {
                    throw new InvalidDataException("Compressed Zstandard blocks are not supported by this codec subset.");
                }
                else
                {
                    throw new InvalidDataException("Reserved Zstandard block type.");
                }

                if (decodedBytes > MaximumFrameContentSize)
                {
                    throw new InvalidDataException("Zstandard output too large.");
                }
            }

            if (expectedLength >= 0 && decodedBytes != expectedLength)
            {
                throw new InvalidDataException("Zstandard content size mismatch. Expected: " + expectedLength + " Actual: " + decodedBytes);
            }

            if (hint.HasValue && hint.Value != decodedBytes)
            {
                throw new InvalidDataException("Zstandard length hint mismatch. Expected: " + hint.Value + " Actual: " + decodedBytes);
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        private static void WriteBlockHeader(IBitOutputStream output, bool lastBlock, int blockType, int blockSize)
        {
            int header = (lastBlock ? 1 : 0) | (blockType << BlockLastFlagBits) | (blockSize << BlockSizeShift);
            output.WriteByte((byte)(header & 0xff));
            output.WriteByte((byte)((header >> 8) & 0xff));
            output.WriteByte((byte)((header >> 16) & 0xff));
        }
    }
}
