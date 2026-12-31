using System;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;
using Xunit;

namespace Dcp.Tests
{
    public sealed class PrimitiveTests
    {
        private static readonly ulong[] Values =
        {
            0UL, 1UL, 2UL, 3UL, 4UL, 5UL, 7UL, 8UL, 9UL, 15UL, 16UL, 17UL, 31UL, 32UL,
            63UL, 64UL, 127UL, 128UL, 255UL, 256UL, 1000UL, 65535UL, 65536UL, 1000000UL,
            (1UL << 40) + 12345UL, (1UL << 62) + 7UL, GolombUtil.MaximumValue
        };

        private static void AssertRoundTrip<T>(T value, Func<T> empty, Func<T, ulong> getValue, int sizeInBits)
            where T : IBitStreamSerializable<T>
        {
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            value.WriteTo(output);
            byte[] bytes = output.ToByteArray();
            Assert.Equal(sizeInBits, output.Metrics.BitsWritten);

            ByteArrayBitInputStream input = new ByteArrayBitInputStream(bytes);
            T decoded = empty().ReadFrom(input);
            Assert.Equal(getValue(value), getValue(decoded));
        }

        private static string BitString(Action<IBitOutputStream> write)
        {
            MockBitOutputStream output = new MockBitOutputStream();
            write(output);
            return output.ToBitString();
        }

        [Fact]
        public void FixedWidthIntegersAndBitUtilitiesRoundTrip()
        {
            AssertRoundTrip(new UnsignedInteger(0UL, 1), delegate { return new UnsignedInteger(1); }, delegate (UnsignedInteger value) { return value.Value; }, 1);
            AssertRoundTrip(new UnsignedInteger(0xABCDEF0123456789UL, 64), delegate { return new UnsignedInteger(64); }, delegate (UnsignedInteger value) { return value.Value; }, 64);
            Assert.Equal("10110", string.Concat(new UnsignedInteger(22UL, 5).ToBits()));
            Assert.Equal(5UL, new UnsignedInteger(new[] { Bit.True, Bit.False, Bit.True, Bit.True }, 3).Value);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new UnsignedInteger(8UL, 3); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new UnsignedInteger(1UL, 0); });
            Assert.Throws<ArgumentNullException>(delegate { new UnsignedInteger(null, 8); });

            AssertRoundTrip(new Integer(-123456789L, 40), delegate { return new Integer(40); }, delegate (Integer value) { return (ulong)value.Value; }, 40);
            AssertRoundTrip(new Integer(0L, 1), delegate { return new Integer(1); }, delegate (Integer value) { return (ulong)value.Value; }, 1);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new Integer(long.MinValue, 64); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new Integer(8L, 4); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new Integer(0L, 65); });

            AssertRoundTrip(new DcpBoolean(true), delegate { return new DcpBoolean(); }, delegate (DcpBoolean value) { return value.Value ? 1UL : 0UL; }, 1);
            Assert.Equal("true", new DcpBoolean(true).ToString());

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(output, 0x123456789ABCDEF0UL, 64);
            BitUtil.WriteUnsigned(output, 0x8000000000000000UL, 64);
            BitUtil.WriteUnsigned(output, 5UL, 75);
            BitUtil.WriteUnsigned(output, 0UL, 0);
            BitUtil.WriteSigned(output, -1234567890123L, 50);
            BitUtil.WriteLittleEndian(output, 0x01020304050607UL, 7);
            ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Equal(0x123456789ABCDEF0UL, BitUtil.ReadUnsigned(input, 64));
            Assert.Equal(0x8000000000000000UL, BitUtil.ReadUnsigned(input, 64));
            Assert.Equal(5UL, BitUtil.ReadUnsigned(input, 75));
            Assert.Equal(0UL, BitUtil.ReadUnsigned(input, 0));
            Assert.Equal(-1234567890123L, BitUtil.ReadSigned(input, 50));
            Assert.Equal(0x01020304050607UL, BitUtil.ReadLittleEndian(input, 7));

            output = new ByteArrayBitOutputStream();
            output.WriteBit(Bit.True);
            BitUtil.WriteUnsigned(output, 0UL, 64);
            input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Throws<System.IO.InvalidDataException>(delegate { BitUtil.ReadUnsigned(input, 65); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BitUtil.WriteUnsigned(output, 8UL, 3); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BitUtil.ReadUnsigned(input, 129); });
            Assert.Throws<ArgumentNullException>(delegate { BitUtil.ReadUnsigned(null, 8); });
            Assert.Throws<ArgumentNullException>(delegate { BitUtil.WriteUnsigned(null, 1UL, 8); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BitUtil.ReadSigned(input, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { BitUtil.ReadLittleEndian(input, 8); });
        }

        [Fact]
        public void VariableLengthIntegersRoundTripAndMatchSize()
        {
            foreach (ulong value in Values)
            {
                AssertRoundTrip(new EliasGammaInteger(value), delegate { return new EliasGammaInteger(); }, delegate (EliasGammaInteger x) { return x.Value; }, EliasGammaInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new EliasDeltaInteger(value), delegate { return new EliasDeltaInteger(); }, delegate (EliasDeltaInteger x) { return x.Value; }, EliasDeltaInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new EliasOmegaInteger(value), delegate { return new EliasOmegaInteger(); }, delegate (EliasOmegaInteger x) { return x.Value; }, EliasOmegaInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new FibonacciInteger(value), delegate { return new FibonacciInteger(); }, delegate (FibonacciInteger x) { return x.Value; }, FibonacciInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new EvenRodehInteger(value), delegate { return new EvenRodehInteger(); }, delegate (EvenRodehInteger x) { return x.Value; }, EvenRodehInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new LevensteinInteger(value), delegate { return new LevensteinInteger(); }, delegate (LevensteinInteger x) { return x.Value; }, LevensteinInteger.SizeInBitsForValue(value));
                AssertRoundTrip(new ExponentialGolombInteger(value, 3), delegate { return new ExponentialGolombInteger(0, 3); }, delegate (ExponentialGolombInteger x) { return x.Value; }, ExponentialGolombInteger.SizeInBitsForValue(value, 3));
                AssertRoundTrip(new AdaptiveRiceInteger(value, 4), delegate { return new AdaptiveRiceInteger(0, 4); }, delegate (AdaptiveRiceInteger x) { return x.Value; }, new AdaptiveRiceInteger(value, 4).SizeInBits);
                AssertRoundTrip(new BoldiVignaInteger(value, 2), delegate { return new BoldiVignaInteger(0, 2); }, delegate (BoldiVignaInteger x) { return x.Value; }, BoldiVignaInteger.SizeInBitsForValue(value, 2));
                AssertRoundTrip(new BoldiVignaInteger(value, 15), delegate { return new BoldiVignaInteger(0, 15); }, delegate (BoldiVignaInteger x) { return x.Value; }, BoldiVignaInteger.SizeInBitsForValue(value, 15));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 2UL, 7UL, 8UL, 1000UL, 1000000UL })
            {
                AssertRoundTrip(new UnaryInteger(value), delegate { return new UnaryInteger(); }, delegate (UnaryInteger x) { return x.Value; }, (int)value + 1);
                AssertRoundTrip(new RiceInteger(value, 0), delegate { return new RiceInteger(0, 0); }, delegate (RiceInteger x) { return x.Value; }, RiceInteger.SizeInBitsForValue(value, 0));
                AssertRoundTrip(new GolombInteger(value, 1), delegate { return new GolombInteger(0, 1); }, delegate (GolombInteger x) { return x.Value; }, GolombInteger.SizeInBitsForValue(value, 1));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 2UL, 3UL, 7UL, 8UL, 1000UL, 1000000UL })
            {
                AssertRoundTrip(new RiceInteger(value, 5), delegate { return new RiceInteger(0, 5); }, delegate (RiceInteger x) { return x.Value; }, RiceInteger.SizeInBitsForValue(value, 5));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 2UL, 3UL, 7UL, 8UL, 1000UL, 1000000UL, GolombUtil.MaximumValue })
            {
                AssertRoundTrip(new ExponentialGolombInteger(value, 0), delegate { return new ExponentialGolombInteger(0, 0); }, delegate (ExponentialGolombInteger x) { return x.Value; }, ExponentialGolombInteger.SizeInBitsForValue(value, 0));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 3UL, 10UL, 123456789UL, GolombUtil.MaximumValue })
            {
                AssertRoundTrip(new GammaGolombInteger(value, 13), delegate { return new GammaGolombInteger(0, 13); }, delegate (GammaGolombInteger x) { return x.Value; }, GammaGolombInteger.SizeInBitsForValue(value, 13));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 3UL, 10UL, 1000000UL })
            {
                AssertRoundTrip(new GolombInteger(value, 13), delegate { return new GolombInteger(0, 13); }, delegate (GolombInteger x) { return x.Value; }, GolombInteger.SizeInBitsForValue(value, 13));
                AssertRoundTrip(new GolombInteger(value, 1), delegate { return new GolombInteger(0, 1); }, delegate (GolombInteger x) { return x.Value; }, GolombInteger.SizeInBitsForValue(value, 1));
            }
        }

        [Fact]
        public void KnownBitVectorsMatchUniversalCodeDefinitions()
        {
            Assert.Equal("1", BitString(delegate (IBitOutputStream o) { new EliasGammaInteger(0).WriteTo(o); }));
            Assert.Equal("010", BitString(delegate (IBitOutputStream o) { new EliasGammaInteger(1).WriteTo(o); }));
            Assert.Equal("011", BitString(delegate (IBitOutputStream o) { new EliasGammaInteger(2).WriteTo(o); }));
            Assert.Equal("00100", BitString(delegate (IBitOutputStream o) { new EliasGammaInteger(3).WriteTo(o); }));
            Assert.Equal("1", BitString(delegate (IBitOutputStream o) { new EliasDeltaInteger(0).WriteTo(o); }));
            Assert.Equal("0100", BitString(delegate (IBitOutputStream o) { new EliasDeltaInteger(1).WriteTo(o); }));
            Assert.Equal("0101", BitString(delegate (IBitOutputStream o) { new EliasDeltaInteger(2).WriteTo(o); }));
            Assert.Equal("01100", BitString(delegate (IBitOutputStream o) { new EliasDeltaInteger(3).WriteTo(o); }));
            Assert.Equal("11", BitString(delegate (IBitOutputStream o) { new FibonacciInteger(0).WriteTo(o); }));
            Assert.Equal("011", BitString(delegate (IBitOutputStream o) { new FibonacciInteger(1).WriteTo(o); }));
            Assert.Equal("0011", BitString(delegate (IBitOutputStream o) { new FibonacciInteger(2).WriteTo(o); }));
            Assert.Equal("0", BitString(delegate (IBitOutputStream o) { new UnaryInteger(0).WriteTo(o); }));
            Assert.Equal("10", BitString(delegate (IBitOutputStream o) { new UnaryInteger(1).WriteTo(o); }));
            Assert.Equal("110", BitString(delegate (IBitOutputStream o) { new UnaryInteger(2).WriteTo(o); }));
        }

        [Fact]
        public void Base128VarintMatchesKnownEncodingAndRoundTrips()
        {
            Assert.Equal("00", Hex(new Base128Varint[] { Base128Varint.FromUnsigned(0) }));
            Assert.Equal("01", Hex(new Base128Varint[] { Base128Varint.FromUnsigned(1) }));
            Assert.Equal("7F", Hex(new Base128Varint[] { Base128Varint.FromUnsigned(127) }));
            Assert.Equal("8001", Hex(new Base128Varint[] { Base128Varint.FromUnsigned(128) }));
            Assert.Equal("AC02", Hex(new Base128Varint[] { Base128Varint.FromUnsigned(300) }));
            Assert.Equal("01", Hex(new Base128Varint[] { Base128Varint.FromSigned(-1) }));
            Assert.Equal("02", Hex(new Base128Varint[] { Base128Varint.FromSigned(1) }));
            Assert.Equal("03", Hex(new Base128Varint[] { Base128Varint.FromSigned(-2) }));

            ulong[] unsignedValues = new ulong[] { 0UL, 1UL, 127UL, 128UL, 16383UL, 16384UL, (1UL << 32) + 9UL, (1UL << 63) + 7UL, ulong.MaxValue };
            foreach (ulong value in unsignedValues)
            {
                Base128Varint original = Base128Varint.FromUnsigned(value);
                ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
                original.WriteTo(output);
                ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
                Base128Varint decoded = new Base128Varint().ReadFrom(input);
                Assert.Equal(value, decoded.UnsignedValue);
                Assert.False(decoded.IsSigned);
                Assert.Equal(original, decoded);
            }

            long[] signedValues = new long[] { 0L, 1L, -1L, long.MaxValue, long.MinValue, 1234567890123L, -1234567890123L };
            foreach (long value in signedValues)
            {
                Base128Varint original = Base128Varint.FromSigned(value);
                ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
                original.WriteTo(output);
                ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
                Base128Varint decoded = Base128Varint.FromSigned(0).ReadFrom(input);
                Assert.Equal(value, decoded.SignedValue);
                Assert.True(decoded.IsSigned);
                Assert.Equal(original, decoded);
            }

            ByteArrayBitInputStream tooLong = new ByteArrayBitInputStream(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00 });
            Assert.Throws<System.IO.InvalidDataException>(delegate { Base128Varint.ReadUnsigned(tooLong); });
            ByteArrayBitInputStream overflow = new ByteArrayBitInputStream(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02 });
            Assert.Throws<System.IO.InvalidDataException>(delegate { Base128Varint.ReadUnsigned(overflow); });
            Assert.Throws<ArgumentNullException>(delegate { Base128Varint.ReadUnsigned(null); });
        }

        [Fact]
        public void ParameterizedIntegersHandleChunksPatternsAndStages()
        {
            foreach (ulong value in new ulong[] { 0UL, 1UL, 2UL, 3UL, 10UL, 100UL, 100000UL })
            {
                foreach (int chunk in new int[] { 1, 2, 3, 5, 8 })
                {
                    AssertRoundTrip(new CommaInteger(value, chunk), delegate { return new CommaInteger(0, chunk); }, delegate (CommaInteger x) { return x.Value; }, CommaInteger.SizeInBitsForValue(value, chunk));
                }
            }

            foreach (ulong value in Values)
            {
                AssertRoundTrip(new TabooInteger(value), delegate { return new TabooInteger(0); }, delegate (TabooInteger x) { return x.Value; }, new TabooInteger(value).SizeInBits);
                AssertRoundTrip(new TabooInteger(value, new UnsignedInteger(2UL, 3)), delegate { return new TabooInteger(0, new UnsignedInteger(2UL, 3)); }, delegate (TabooInteger x) { return x.Value; }, new TabooInteger(value, new UnsignedInteger(2UL, 3)).SizeInBits);
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 2UL, 10UL, 100000UL })
            {
                AssertRoundTrip(new TabooInteger(value, new UnsignedInteger(1UL, 1)), delegate { return new TabooInteger(0, new UnsignedInteger(1UL, 1)); }, delegate (TabooInteger x) { return x.Value; }, new TabooInteger(value, new UnsignedInteger(1UL, 1)).SizeInBits);
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 5UL, 7UL, 8UL, 53UL })
            {
                EscapeInteger original = new EscapeInteger(value, 3, 4, 5);
                AssertRoundTrip(original, delegate { return new EscapeInteger(0, 3, 4, 5); }, delegate (EscapeInteger x) { return x.Value; }, EscapeInteger.SizeInBitsForValue(value, 3, 4, 5));
                Assert.Equal(3, original.GetBlockBits().Length);
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 3UL, 7UL, 8UL, 15UL, 31UL, 63UL })
            {
                AssertRoundTrip(new StartStopInteger(value, 1, 2, 3), delegate { return new StartStopInteger(0, 1, 2, 3); }, delegate (StartStopInteger x) { return x.Value; }, StartStopInteger.SizeInBitsForValue(value, 1, 2, 3));
            }

            foreach (ulong value in new ulong[] { 0UL, 1UL, 7UL, 8UL, 100000UL, GolombUtil.MaximumValue })
            {
                AssertRoundTrip(new StartStopInteger(value, 1, 2, 60), delegate { return new StartStopInteger(0, 1, 2, 60); }, delegate (StartStopInteger x) { return x.Value; }, StartStopInteger.SizeInBitsForValue(value, 1, 2, 60));
            }

            Assert.Equal(3, new AdaptiveRiceInteger(3).Parameter);
            Assert.Equal(2, new AdaptiveRiceInteger(0, 3).NextParameter);
            Assert.Equal(4, new AdaptiveRiceInteger(100, 3).NextParameter);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new AdaptiveRiceInteger(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new RiceInteger(0, 64); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new GolombInteger(0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BoldiVignaInteger(0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new TabooInteger(0, 0UL); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new CommaInteger(0, 0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { int unused = new EscapeInteger(100, 1).SizeInBits; });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new StartStopInteger(0, 64); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new UnaryInteger(UnaryInteger.MaximumReasonableValue + 1UL); });
        }

        [Fact]
        public void ZigZagEntropyAndGolombHelpersMatchExpectedValues()
        {
            Assert.Equal(0UL, ZigZagUtil.ZigZagEncode(0L));
            Assert.Equal(1UL, ZigZagUtil.ZigZagEncode(-1L));
            Assert.Equal(2UL, ZigZagUtil.ZigZagEncode(1L));
            Assert.Equal(3UL, ZigZagUtil.ZigZagEncode(-2L));
            Assert.Equal(long.MinValue, ZigZagUtil.ZigZagDecode(ZigZagUtil.ZigZagEncode(long.MinValue)));
            Assert.Equal(long.MaxValue, ZigZagUtil.ZigZagDecode(ZigZagUtil.ZigZagEncode(long.MaxValue)));
            Assert.Equal(0U, ZigZagUtil.ZigZagEncode32(0));
            Assert.Equal(1U, ZigZagUtil.ZigZagEncode32(-1));
            Assert.Equal(-1, ZigZagUtil.ZigZagDecode32(1U));
            Assert.Equal(new int[] { 0, 1, 3, 6, 4, 2, 5, 7, 8 }, ZigZagUtil.ZigZagOrder(3));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { ZigZagUtil.ZigZagOrder(0); });

            Assert.Equal(1, EntropyUtil.FindSizeOfDigitsToHold(0UL, 10));
            Assert.Equal(4, EntropyUtil.FindSizeOfDigitsToHold(1234UL, 10));
            Assert.Equal(0, EntropyUtil.FindSizeOfBitsToHold(0UL));
            Assert.Equal(64, EntropyUtil.FindSizeOfBitsToHold(ulong.MaxValue));
            Assert.Equal(10, EntropyUtil.FindSizeOfBitsToHold(-256L));
            Assert.Equal(255UL, EntropyUtil.FindMaximumValueRepresentable(8));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { EntropyUtil.FindSizeOfDigitsToHold(1UL, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { EntropyUtil.FindMaximumValueRepresentable(64); });

            Assert.Equal(0, GolombUtil.CeilLog2(1UL));
            Assert.Equal(3, GolombUtil.CeilLog2(8UL));
            Assert.Equal(4, GolombUtil.CeilLog2(9UL));
            Assert.Equal(0UL, GolombUtil.Threshold(0, 5UL));
            Assert.Equal(3UL, GolombUtil.Threshold(3, 5UL));
            Assert.Equal(2, GolombUtil.TruncatedBinarySizeInBits(1UL, 5UL));
            Assert.Equal(3, GolombUtil.TruncatedBinarySizeInBits(3UL, 5UL));
            Assert.Equal(0, GolombUtil.TruncatedBinarySizeInBits(0UL, 1UL));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { GolombUtil.CeilLog2(0UL); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { GolombUtil.ValidateParameter(0); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { GolombUtil.ValidateValue(GolombUtil.MaximumValue + 1UL); });

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            GolombUtil.WriteTruncatedBinary(output, 3UL, 5UL);
            GolombUtil.WriteGammaCode(output, 10UL);
            GolombUtil.WriteGammaWithRawRemainder(output, 123UL, 4);
            ByteArrayBitInputStream input = new ByteArrayBitInputStream(output.ToByteArray());
            Assert.Equal(3UL, GolombUtil.ReadTruncatedBinary(input, 5UL));
            Assert.Equal(10UL, new EliasGammaInteger().ReadFrom(input).Value);
            Assert.Equal(123UL, ((new ExponentialGolombInteger(0, 4).ReadFrom(input)).Value));
            Assert.Equal(2UL, GolombUtil.CheckedCombine(1UL, 2UL, 0UL));
            Assert.Throws<OverflowException>(delegate { GolombUtil.CheckedCombine(GolombUtil.MaximumValue, 2UL, 0UL); });
        }

        private static string Hex(Base128Varint[] values)
        {
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            for (int index = 0; index < values.Length; index++)
            {
                values[index].WriteTo(output);
            }

            byte[] bytes = output.ToByteArray();
            string result = string.Empty;
            for (int index = 0; index < bytes.Length; index++)
            {
                result += bytes[index].ToString("X2");
            }

            return result;
        }
    }
}
