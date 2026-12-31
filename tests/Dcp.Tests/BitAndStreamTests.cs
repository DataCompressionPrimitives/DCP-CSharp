using System;
using System.IO;
using System.Linq;
using Dcp;
using Dcp.Bits;
using Dcp.IO;
using Xunit;

namespace Dcp.Tests
{
    public sealed class BitAndStreamTests
    {
        [Fact]
        public void BitSupportsParsingConversionsAndEquality()
        {
            Assert.Equal(Bit.False, Bit.Parse("0"));
            Assert.Equal(Bit.True, Bit.Parse("1"));
            Assert.True(Bit.FromInt32(1).Value);
            Assert.Equal(1, Bit.True.IntValue);
            Assert.Equal("0", Bit.False.ToString());
            Assert.True((bool)Bit.True);
            Assert.True(Bit.True == (Bit)true);
            Assert.True(Bit.False != Bit.True);
            Assert.Equal(Bit.True.GetHashCode(), Bit.True.GetHashCode());
            Assert.Throws<FormatException>(delegate { Bit.Parse("2"); });
            Assert.Throws<ArgumentNullException>(delegate { Bit.Parse(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { Bit.FromInt32(2); });
        }

        [Fact]
        public void BitBufferSupportsConstructionIndexingSlicingAndAppend()
        {
            BitBuffer buffer = new BitBuffer("10110");
            Assert.Equal(5, buffer.SizeInBits);
            Assert.Equal(1, buffer.SizeInSegments);
            Assert.True(buffer[0].Value);
            Assert.False(buffer[1].Value);
            Assert.Equal("10110", buffer.ToString());
            Assert.Equal(5, buffer.ToArray().Length);

            buffer.SetBit(1, Bit.True);
            Assert.Equal("11110", buffer.ToString());
            Assert.Equal("111", buffer.SubBuffer(0, 3).ToString());
            Assert.Equal("10", buffer.SubBuffer(3).ToString());
            Assert.Equal("1111001", buffer.Append(new BitBuffer("01")).ToString());
            Assert.Equal("101", new BitBuffer(new[] { Bit.True, Bit.False, Bit.True }, 3).ToString());
            Assert.Equal(5, buffer.Count());

            BitBuffer emptyBits = new BitBuffer(new[] { Bit.True }, 3);
            Assert.Equal("100", emptyBits.ToString());
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BitBuffer(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { buffer[5] = Bit.True; });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { buffer.SubBuffer(4, 2); });
            Assert.Throws<ArgumentNullException>(delegate { buffer.Append((BitBuffer)null); });
            Assert.Throws<ArgumentNullException>(delegate { new BitBuffer((string)null); });
            Assert.Throws<FormatException>(delegate { new BitBuffer("102"); });
        }

        [Fact]
        public void MetricsTrackTrafficAndReset()
        {
            BitStreamMetrics metrics = new BitStreamMetrics();
            metrics.RecordBitRead();
            metrics.RecordBitsRead(3);
            metrics.RecordByteRead();
            metrics.RecordBytesRead(2);
            metrics.RecordBitWrite();
            metrics.RecordBitsWritten(4);
            metrics.RecordByteWrite();
            metrics.RecordBytesWritten(2);
            metrics.RecordFlush();
            Assert.Equal(28, metrics.BitsRead);
            Assert.Equal(3, metrics.BytesRead);
            Assert.Equal(29, metrics.BitsWritten);
            Assert.Equal(3, metrics.BytesWritten);
            Assert.Equal(1, metrics.Flushes);
            Assert.Contains("BitsRead=28", metrics.ToString());
            metrics.Reset();
            Assert.Equal(0, metrics.BitsRead);
            Assert.Equal(0, metrics.Flushes);
            Assert.Equal(0, BitStreamMetrics.Empty.BitsRead);
        }

        [Fact]
        public void ProgressiveHintValidatesAndTracksLimits()
        {
            ProgressiveHint hint = new ProgressiveHint(10, 100, 2);
            Assert.Equal(10, hint.LogicalUnitCount);
            Assert.True(hint.HasMaxBitsToRead);
            Assert.True(hint.HasMaxQualityLayer);
            Assert.True(hint.AllowsQualityLayer(2));
            Assert.False(hint.AllowsQualityLayer(3));
            Assert.True(hint.BitLimitReached(100));
            Assert.False(hint.BitLimitReached(99));
            Assert.Equal(10, hint.RemainingBits(90));
            Assert.Equal(0, hint.RemainingBits(120));
            Assert.Equal(ProgressiveHint.WithLimits(10, 100, 2), hint);
            Assert.Equal(ProgressiveHint.WithLimits(10, 100, 2).GetHashCode(), hint.GetHashCode());
            Assert.Contains("LogicalUnitCount = 10", hint.ToString());

            ProgressiveHint unbounded = new ProgressiveHint(0);
            Assert.False(unbounded.HasMaxBitsToRead);
            Assert.Equal(ProgressiveHint.Unbounded, unbounded.RemainingBits(10));
            Assert.True(unbounded.AllowsQualityLayer(99));
            Assert.False(unbounded.Equals((ProgressiveHint)null));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new ProgressiveHint(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new ProgressiveHint(1, -2); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { hint.AllowsQualityLayer(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { hint.BitLimitReached(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { hint.RemainingBits(-1); });
        }

        [Fact]
        public void ByteArrayStreamsRoundTripBitsAndBytesWithFastPaths()
        {
            byte[] source = new byte[] { 0xA5, 0x5A, 0x00, 0xFF, 0x81 };
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream(2);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.False);
            output.WriteByte(0x3C);
            output.WriteBytes(source, 1, 3);
            output.WriteBits(new[] { Bit.True, Bit.False, Bit.True });
            byte[] encoded = output.ToByteArray();
            Assert.Equal(output.Size, encoded.Length);
            Assert.Equal(37, output.Metrics.BitsWritten);
            Assert.Equal(0, output.Metrics.BytesWritten);

            ByteArrayBitInputStream input = new ByteArrayBitInputStream(encoded);
            Assert.True(input.ReadBit().Value);
            Assert.False(input.ReadBit().Value);
            Assert.Equal(0x3C, input.ReadByte());
            byte[] read = new byte[3];
            input.ReadBytes(read, 0, 3);
            Assert.Equal(new byte[] { 0x5A, 0x00, 0xFF }, read);
            Assert.Equal(0, input.Available);
            Bit[] tail = input.ReadBits(3);
            Assert.Equal("101", string.Concat(tail.Select(delegate (Bit bit) { return bit.ToString(); })));
            Assert.Equal(0, input.Metrics.BytesRead);
            Assert.Equal(37, input.Metrics.BitsRead);

            ByteArrayBitInputStream range = new ByteArrayBitInputStream(source, 1, 2);
            Assert.Equal(2, range.Available);
            Assert.Equal(0x5A, range.ReadByte());
            Assert.Equal(1, range.Available);
            range.SkipBits(8);
            Assert.Equal(0, range.Available);
            Assert.Throws<EndOfStreamException>(delegate { range.ReadBit(); });
            Assert.Throws<ArgumentNullException>(delegate { new ByteArrayBitInputStream(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new ByteArrayBitInputStream(source, 4, 2); });
            Assert.Throws<ArgumentNullException>(delegate { output.WriteBytes(null, 0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { output.WriteBytes(source, 5, 1); });
        }

        [Fact]
        public void StreamStreamsRoundTripAndHonorLeaveOpen()
        {
            MemoryStream memory = new MemoryStream();
            using (StreamBitOutputStream output = new StreamBitOutputStream(memory, 4, true))
            {
                output.WriteBit(Bit.True);
                output.WriteBit(Bit.True);
                output.WriteByte(0xAB);
                output.WriteBytes(new byte[] { 1, 2, 3, 4, 5 }, 0, 5);
                output.FlushBits();
                output.FlushBits();
            }

            Assert.True(memory.CanRead);
            memory.Position = 0;
            using (StreamBitInputStream input = new StreamBitInputStream(memory, 3, true))
            {
                Assert.True(input.ReadBit().Value);
                Assert.True(input.ReadBit().Value);
                Assert.Equal(0xAB, input.ReadByte());
                byte[] bytes = new byte[5];
                input.ReadBytes(bytes, 0, 5);
                Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, bytes);
                Assert.Equal(50, input.Metrics.BitsRead);
            }

            MemoryStream simple = new MemoryStream();
            StreamBitOutputStream simpleOutput = new StreamBitOutputStream(simple, 1, true);
            simpleOutput.WriteBytes(new byte[] { 0xA5, 0x5A }, 0, 2);
            simpleOutput.Dispose();
            simple.Position = 0;
            StreamBitInputStream partial = new StreamBitInputStream(simple, 1, true);
            Assert.True(partial.ReadBit().Value);
            Assert.False(partial.ReadBit().Value);
            Assert.True(partial.ReadBit().Value);
            partial.SkipBits(5);
            Assert.Equal(0x5A, partial.ReadByte());
            partial.Dispose();

            MemoryStream closed = new MemoryStream();
            StreamBitOutputStream closing = new StreamBitOutputStream(closed, 2, false);
            closing.WriteBit(Bit.True);
            closing.Dispose();
            Assert.False(closed.CanRead || closed.CanWrite);
            Assert.Throws<ArgumentNullException>(delegate { new StreamBitInputStream(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new StreamBitOutputStream(new MemoryStream(), 0); });
            Assert.Throws<ArgumentException>(delegate { new StreamBitOutputStream(new MemoryStream(new byte[1], false)); });
        }

        [Fact]
        public void MockStreamsRecordAndReadBits()
        {
            MockBitOutputStream output = new MockBitOutputStream();
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.False);
            Assert.Equal(2, output.Length);
            Assert.Equal("10", output.ToBitString());
            Assert.Equal("10", output.ToString());
            output.FlushBits();
            Assert.Equal("10000000", output.ToBitString());
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.WriteBit(Bit.True);
            output.FlushBits();
            Assert.Equal(16, output.Length);

            MockBitInputStream input = new MockBitInputStream("101");
            Assert.True(input.ReadBit().Value);
            Assert.False(input.ReadBit().Value);
            Assert.True(input.ReadBit().Value);
            Assert.Equal("101", input.ToString());
            Assert.Throws<EndOfStreamException>(delegate { input.ReadBit(); });
            Assert.Throws<ArgumentNullException>(delegate { new MockBitInputStream(null); });
            Assert.Throws<FormatException>(delegate { new MockBitInputStream("2").ReadBit(); });
        }
    }
}
