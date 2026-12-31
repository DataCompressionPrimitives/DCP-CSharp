using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Arrays;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Objects;
using Dcp.Primitives;
using Dcp.Symbols;
using Xunit;

namespace Dcp.Tests
{
    public sealed class CollectionTests
    {
        [Fact]
        public void ArrayContainerSerializesValues()
        {
            UnsignedInteger prototype = new UnsignedInteger(8);
            Array<UnsignedInteger> array = new Array<UnsignedInteger>(prototype, new UnsignedInteger(1, 8), new UnsignedInteger(2, 8), new UnsignedInteger(255, 8));
            Assert.Equal(3, array.Size);
            Assert.Equal(2UL, array.Get(1).Value);
            array.Add(new UnsignedInteger(7, 8));
            Assert.Equal(4, array.Values().Count);

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            array.WriteTo(output);
            Array<UnsignedInteger> decoded = new Array<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(4, decoded.Size);
            Assert.Equal(255UL, decoded.Get(2).Value);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { array.Get(10); });
            Assert.Throws<ArgumentNullException>(delegate { new Array<UnsignedInteger>(null); });
            Assert.Throws<ArgumentNullException>(delegate { new Array<UnsignedInteger>(prototype, (IEnumerable<UnsignedInteger>)null); });
            Assert.Throws<ArgumentNullException>(delegate { array.Add(null); });
        }

        [Fact]
        public void IndexedAndSparseArraysManageEntries()
        {
            UnsignedInteger prototype = new UnsignedInteger(8);
            IndexedArray<UnsignedInteger> indexed = new IndexedArray<UnsignedInteger>(prototype);
            indexed.Put(5, new UnsignedInteger(5, 8));
            indexed.Put(1, new UnsignedInteger(1, 8));
            Assert.Equal(2, indexed.Size);
            Assert.True(indexed.ContainsIndex(5));
            Assert.Equal(1UL, indexed.Get(1).Value);
            Assert.Null(indexed.Get(99));
            Assert.Equal(1, indexed.Entries()[0].Key);
            UnsignedInteger removed;
            Assert.True(indexed.Remove(5, out removed));
            Assert.Equal(5UL, removed.Value);

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            indexed.WriteTo(output);
            IndexedArray<UnsignedInteger> decoded = new IndexedArray<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(1, decoded.Size);
            Assert.Equal(1UL, decoded.Get(1).Value);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { indexed.Put(-1, new UnsignedInteger(1, 8)); });
            Assert.Throws<ArgumentNullException>(delegate { indexed.Put(1, null); });
            Assert.Throws<ArgumentNullException>(delegate { new IndexedArray<UnsignedInteger>(null); });

            SparseArray<UnsignedInteger> sparse = new SparseArray<UnsignedInteger>(prototype, 10, new UnsignedInteger(0, 8));
            sparse.Set(3, new UnsignedInteger(9, 8));
            Assert.Equal(1, sparse.SparseSize);
            Assert.Equal(9UL, sparse.Get(3).Value);
            Assert.Equal(0UL, sparse.Get(2).Value);
            sparse.Set(3, new UnsignedInteger(0, 8));
            Assert.Equal(0, sparse.SparseSize);

            sparse.Set(8, new UnsignedInteger(8, 8));
            ByteArrayBitOutputStream sparseOutput = new ByteArrayBitOutputStream();
            sparse.WriteTo(sparseOutput);
            SparseArray<UnsignedInteger> sparseDecoded = new SparseArray<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(sparseOutput.ToByteArray()));
            Assert.Equal(10, sparseDecoded.Length);
            Assert.Equal(8UL, sparseDecoded.Get(8).Value);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { sparse.Get(10); });
            Assert.Throws<ArgumentNullException>(delegate { new SparseArray<UnsignedInteger>(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new SparseArray<UnsignedInteger>(prototype, -1); });
        }

        [Fact]
        public void TriesAndStringTrieSupportPrefixLookupAndSerialization()
        {
            Trie<string> trie = new Trie<string>();
            trie.Insert(new string[] { "a", "b" }, null, 7);
            trie.Insert(new string[] { "a" }, null, 3);
            Assert.True(trie.Contains(new string[] { "a", "b" }));
            Assert.True(trie.StartsWith(new string[] { "a" }));
            Assert.Equal(7, trie.CodeFor(new string[] { "a", "b" }));
            Assert.Equal(2, trie.LongestPrefixLength(new string[] { "a", "b", "c" }, 0));
            Assert.Equal(2, trie.Size);
            trie.Clear();
            Assert.Equal(0, trie.Size);
            Assert.Throws<ArgumentNullException>(delegate { trie.Insert(null); });

            StringTrie strings = new StringTrie();
            strings.Insert("apple", 5);
            strings.Insert("application", 6);
            strings.Insert("banana", 7);
            Assert.True(strings.Contains("apple"));
            Assert.True(strings.StartsWith("app"));
            Assert.False(strings.Contains("app"));
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            strings.WriteTo(output);
            StringTrie decoded = new StringTrie().ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.True(decoded.Contains("banana"));
            Assert.Equal(3, decoded.Size);
            strings.Clear();
            Assert.Equal(0, strings.Size);
        }

        [Fact]
        public void SymbolTableAndMultitonManageSymbols()
        {
            SymbolTable table = new SymbolTable();
            int a = table.Add("alpha");
            int b = table.Add("beta");
            Assert.Equal(a, table.Add("alpha"));
            Assert.Equal(2, table.Size);
            Assert.Equal("beta", table.GetSymbol(b));
            Assert.Equal(2, table.GetOccurrences(a));
            Assert.Equal(1, table.GetOccurrences(b));
            Assert.Equal(b, table.GetCode("beta").Value);
            Assert.Null(table.GetCode("missing"));

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            table.WriteTo(output);
            SymbolTable decoded = new SymbolTable().ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(2, decoded.Size);
            Assert.Equal(2, decoded.GetOccurrences(decoded.GetCode("alpha").Value));
            Assert.Throws<ArgumentNullException>(delegate { table.Add(null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { table.GetSymbol(99); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { table.GetOccurrences(99); });

            SymbolMultiton<int, TestSymbol> multiton = new SymbolMultiton<int, TestSymbol>(delegate (int key) { return new TestSymbol(key); });
            TestSymbol first = multiton.Intern(4);
            TestSymbol same = multiton.Intern(4);
            Assert.Same(first, same);
            Assert.Equal(1, multiton.Size);
            Assert.Same(first, multiton.Get(4));
            Assert.Equal(4, multiton.KeyOf(first));
            Assert.True(multiton.Contains(first));
            Assert.True(multiton.ContainsKey(4));
            Assert.Single(multiton.Symbols());
            Assert.Throws<ArgumentNullException>(delegate { new SymbolMultiton<int, TestSymbol>(null); });
        }

        [Fact]
        public void MapSerDeRoundTripsSerializableKeysAndValues()
        {
            MapSerDe<Base128Varint, Base128Varint> map = new MapSerDe<Base128Varint, Base128Varint>(Base128Varint.FromUnsigned(0), Base128Varint.FromUnsigned(0));
            map.Put(Base128Varint.FromUnsigned(1), Base128Varint.FromUnsigned(10));
            map.Put(Base128Varint.FromUnsigned(2), Base128Varint.FromUnsigned(20));
            Assert.Equal(2, map.Size);
            Assert.Equal(10UL, map.Get(Base128Varint.FromUnsigned(1)).UnsignedValue);
            Assert.Equal(2, map.EntrySet().Count);
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            map.WriteTo(output);
            MapSerDe<Base128Varint, Base128Varint> decoded = new MapSerDe<Base128Varint, Base128Varint>(Base128Varint.FromUnsigned(0), Base128Varint.FromUnsigned(0)).ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(2, decoded.Size);
            Assert.Equal(20UL, decoded.Get(Base128Varint.FromUnsigned(2)).UnsignedValue);
            Assert.Throws<ArgumentNullException>(delegate { new MapSerDe<Base128Varint, Base128Varint>(null, Base128Varint.FromUnsigned(0)); });
            Assert.Throws<ArgumentNullException>(delegate { map.Put(null, Base128Varint.FromUnsigned(1)); });
            Assert.Throws<ArgumentNullException>(delegate { map.Put(Base128Varint.FromUnsigned(1), null); });
        }

        [Fact]
        public void ContainerContainersRejectMalformedCountsAndIndices()
        {
            UnsignedInteger prototype = new UnsignedInteger(8);
            ByteArrayBitOutputStream badCount = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badCount, uint.MaxValue, 32);
            Assert.Throws<InvalidDataException>(delegate { new Array<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });
            Assert.Throws<InvalidDataException>(delegate { new IndexedArray<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });
            Assert.Throws<InvalidDataException>(delegate { new SparseArray<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });
            Assert.Throws<InvalidDataException>(delegate { new StringTrie().ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });
            Assert.Throws<InvalidDataException>(delegate { new SymbolTable().ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });
            Assert.Throws<InvalidDataException>(delegate { new MapSerDe<Base128Varint, Base128Varint>(Base128Varint.FromUnsigned(0), Base128Varint.FromUnsigned(0)).ReadFrom(new ByteArrayBitInputStream(badCount.ToByteArray())); });

            ByteArrayBitOutputStream badIndex = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badIndex, 1, 32);
            BitUtil.WriteUnsigned(badIndex, uint.MaxValue, 32);
            Assert.Throws<InvalidDataException>(delegate { new IndexedArray<UnsignedInteger>(prototype).ReadFrom(new ByteArrayBitInputStream(badIndex.ToByteArray())); });

            Assert.Null(new SymbolTable().GetCode(null));
            Assert.Null(new MapSerDe<Base128Varint, Base128Varint>(Base128Varint.FromUnsigned(0), Base128Varint.FromUnsigned(0)).Get(null));
            Assert.Null(new SymbolMultiton<int, TestSymbol>(delegate (int key) { return new TestSymbol(key); }).Get(99));
            Assert.False(new Trie<string>().Contains(null));
            Assert.False(new Trie<string>().StartsWith(null));
            Assert.Equal(-1, new Trie<string>().CodeFor(null));
        }

        private sealed class TestSymbol : Symbol
        {
            public TestSymbol(int index)
                : base(index)
            {
            }

            public override Symbol ReadFrom(IBitInputStream input)
            {
                return new TestSymbol((int)BitUtil.ReadUnsigned(input, 8));
            }

            public override void WriteTo(IBitOutputStream output)
            {
                BitUtil.WriteUnsigned(output, (ulong)IndexValue, 8);
            }
        }
    }
}
