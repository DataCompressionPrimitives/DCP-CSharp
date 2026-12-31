using System;
using System.Collections.Generic;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.Integrity;
using Dcp.IO;
using Dcp.Primitives;
using Dcp.Symbols;
using Xunit;

namespace Dcp.Tests
{
    public sealed class RemainingSurfaceTests
    {
        [Fact]
        public void VarUnsignedIntegerRoundTripsChunkedValues()
        {
            VarUnsignedInteger value = new VarUnsignedInteger(new UnsignedInteger(0x123456UL, 24), 9);
            Assert.Equal(0x123456UL, value.Value);
            Assert.Equal(24, value.SizeInBits);
            Assert.Equal(9, value.ChunkSizeInBits);
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            value.WriteTo(output);
            VarUnsignedInteger decoded = new VarUnsignedInteger(new UnsignedInteger(24), 9).ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(value.Value, decoded.Value);
            Assert.Throws<ArgumentNullException>(delegate { new VarUnsignedInteger(null, 9); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new VarUnsignedInteger(new UnsignedInteger(8), 7); });
            Assert.Throws<ArgumentException>(delegate { new VarUnsignedInteger(new UnsignedInteger(8), 8); });
            Assert.Throws<ArgumentException>(delegate { new VarUnsignedInteger(new UnsignedInteger(8), 9); });
        }

        [Fact]
        public void CodecTrieShaAndSymbolIteratorWork()
        {
            Dcp.Codecs.Trie<string> trie = new Dcp.Codecs.Trie<string>();
            trie.Insert(new string[] { "x", "y" }, 2, 4);
            Assert.True(trie.Contains(new string[] { "x", "y" }));
            Assert.Equal(4, trie.CodeFor(new string[] { "x", "y" }));

            byte[] digest = Sha256.Digest(Encoding.ASCII.GetBytes("abc"));
            Assert.Equal(32, digest.Length);
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Sha256.Hex(Encoding.ASCII.GetBytes("abc")));
            Assert.True(Sha256.Matches(digest, Sha256.Digest(Encoding.ASCII.GetBytes("abc"))));
            Assert.False(Sha256.Matches(digest, new byte[32]));
            Assert.Throws<ArgumentNullException>(delegate { Sha256.Digest(null); });
            Assert.Throws<ArgumentNullException>(delegate { Sha256.Hex(null); });

            SymbolMultiton<int, SimpleSymbol> multiton = new SymbolMultiton<int, SimpleSymbol>(delegate (int key) { return new SimpleSymbol(key); });
            SymbolIterator<int, SimpleSymbol> iterator = new SymbolIterator<int, SimpleSymbol>(multiton, new List<int> { 1, 2, 1 });
            Assert.True(iterator.HasNext());
            SimpleSymbol first = iterator.Next();
            Assert.True(iterator.HasNext());
            SimpleSymbol second = iterator.Next();
            Assert.True(iterator.HasNext());
            Assert.Same(first, iterator.Next());
            Assert.NotSame(first, second);
            Assert.Throws<ArgumentNullException>(delegate { new SymbolIterator<int, SimpleSymbol>(null, new List<int>()); });
            Assert.Throws<ArgumentNullException>(delegate { new SymbolIterator<int, SimpleSymbol>(multiton, null); });
        }

        private sealed class SimpleSymbol : Symbol
        {
            public SimpleSymbol(int index)
                : base(index)
            {
            }

            public override Symbol ReadFrom(IBitInputStream input)
            {
                return new SimpleSymbol((int)BitUtil.ReadUnsigned(input, 8));
            }

            public override void WriteTo(IBitOutputStream output)
            {
                BitUtil.WriteUnsigned(output, (ulong)IndexValue, 8);
            }
        }
    }
}
