using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Transform;
using Xunit;

namespace Dcp.Tests
{
    public sealed class TransformTests
    {
        [Fact]
        public void ChainedCodecAppliesTransformsAndRestoresInput()
        {
            ChainedBitStreamCodec<long?> chain = new ChainedBitStreamCodec<long?>(new HuffmanCodec(), new XorTransform(0x5A), new XorTransform(0x33));
            Assert.Equal(2, chain.StageCount);
            byte[] data = Encoding.UTF8.GetBytes("chained transforms chained transforms chained transforms");
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            chain.EncodeTo(output, new ByteArrayBitInputStream(data), data.Length);
            ByteArrayBitOutputStream decoded = new ByteArrayBitOutputStream();
            chain.DecodeFrom(new ByteArrayBitInputStream(output.ToByteArray()), decoded, data.Length);
            Assert.Equal(data, decoded.ToByteArray());

            ChainedBitStreamCodec<long?> passthrough = new ChainedBitStreamCodec<long?>(new RunLengthCodec());
            Assert.Equal(0, passthrough.StageCount);
            ByteArrayBitOutputStream passOutput = new ByteArrayBitOutputStream();
            passthrough.EncodeTo(passOutput, new ByteArrayBitInputStream(data), data.Length);
            ByteArrayBitOutputStream passDecoded = new ByteArrayBitOutputStream();
            passthrough.DecodeFrom(new ByteArrayBitInputStream(passOutput.ToByteArray()), passDecoded, data.Length);
            Assert.Equal(data, passDecoded.ToByteArray());

            Assert.Throws<ArgumentNullException>(delegate { new ChainedBitStreamCodec<long?>(null); });
            Assert.Throws<ArgumentNullException>(delegate { new ChainedBitStreamCodec<long?>(new HuffmanCodec(), new IBitStreamTransform<long?>[] { null }); });
            Assert.Throws<ArgumentNullException>(delegate { chain.EncodeTo(null, new ByteArrayBitInputStream(data), data.Length); });
        }

        [Fact]
        public void TransformGraphRoundTripsNamedPipelineAndRejectsMalformedHeaders()
        {
            TransformGraphCodec<long?> graph = new TransformGraphCodec<long?>(
                new HuffmanCodec(),
                new TransformGraphCodec<long?>.Node[]
                {
                    new TransformGraphCodec<long?>.Node("xor-5a", new XorTransform(0x5A)),
                    new TransformGraphCodec<long?>.Node("xor-33", new XorTransform(0x33))
                });
            Assert.Equal(2, graph.NodeCount);
            byte[] data = Encoding.UTF8.GetBytes("transform graph transform graph transform graph");
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            graph.EncodeTo(output, new ByteArrayBitInputStream(data), data.Length);
            ByteArrayBitOutputStream decoded = new ByteArrayBitOutputStream();
            graph.DecodeFrom(new ByteArrayBitInputStream(output.ToByteArray()), decoded, data.Length);
            Assert.Equal(data, decoded.ToByteArray());

            TransformGraphCodec<long?> empty = new TransformGraphCodec<long?>(new RunLengthCodec(), new TransformGraphCodec<long?>.Node[0]);
            ByteArrayBitOutputStream emptyOutput = new ByteArrayBitOutputStream();
            empty.EncodeTo(emptyOutput, new ByteArrayBitInputStream(data), data.Length);
            ByteArrayBitOutputStream emptyDecoded = new ByteArrayBitOutputStream();
            empty.DecodeFrom(new ByteArrayBitInputStream(emptyOutput.ToByteArray()), emptyDecoded, data.Length);
            Assert.Equal(data, emptyDecoded.ToByteArray());

            Assert.Throws<ArgumentNullException>(delegate { new TransformGraphCodec<long?>(null, new TransformGraphCodec<long?>.Node[0]); });
            Assert.Throws<ArgumentNullException>(delegate { new TransformGraphCodec<long?>(new RunLengthCodec(), null); });
            Assert.Throws<ArgumentNullException>(delegate { new TransformGraphCodec<long?>.Node(null, new XorTransform(1)); });
            Assert.Throws<ArgumentNullException>(delegate { new TransformGraphCodec<long?>.Node("x", null); });
            Assert.Throws<ArgumentException>(delegate
            {
                new TransformGraphCodec<long?>(new RunLengthCodec(), new TransformGraphCodec<long?>.Node[]
                {
                    new TransformGraphCodec<long?>.Node("same", new XorTransform(1)),
                    new TransformGraphCodec<long?>.Node("same", new XorTransform(2))
                });
            });
            Assert.Throws<InvalidDataException>(delegate
            {
                graph.DecodeFrom(new ByteArrayBitInputStream(new byte[] { 0, 0, 0, 0 }), new ByteArrayBitOutputStream(), data.Length);
            });
        }

        private sealed class XorTransform : IBitStreamTransform<long?>
        {
            private readonly byte mask;

            public XorTransform(byte mask)
            {
                this.mask = mask;
            }

            public void Forward(IBitOutputStream output, IBitInputStream input, long? hint)
            {
                if (hint == null || hint.Value < 0)
                {
                    throw new ArgumentException("Length hint required.");
                }

                byte[] data = new byte[(int)hint.Value];
                input.ReadBytes(data, 0, data.Length);
                for (int index = 0; index < data.Length; index++)
                {
                    data[index] = (byte)(data[index] ^ mask);
                }

                output.WriteBytes(data, 0, data.Length);
            }

            public void Inverse(IBitOutputStream output, IBitInputStream input, long? hint)
            {
                Forward(output, input, hint);
            }
        }
    }
}
