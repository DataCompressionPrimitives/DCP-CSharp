using System;
using System.IO;
using System.Text;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Objects;
using Dcp.Primitives;
using Xunit;

namespace Dcp.Tests
{
    public sealed class BigAndSymbolCodecTests
    {
        [Fact]
        public void BigUnsignedIntegerRoundTripsAndValidates()
        {
            string large = "170141183460469231731687303715884105728";
            BigUnsignedInteger value = new BigUnsignedInteger(large, 128);
            Assert.Equal(large, value.Value.ToString());
            Assert.Equal(128, value.BitLength);
            Assert.True(value.TestBit(127));
            Assert.False(value.TestBit(126));
            Assert.Equal(128, value.SizeInBits);

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            value.WriteTo(output);
            BigUnsignedInteger decoded = new BigUnsignedInteger(128).ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(value, decoded);
            Assert.Equal("255", new BigUnsignedInteger(255UL, 8).ToString());
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigUnsignedInteger("-1", 8); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigUnsignedInteger(256UL, 8); });
            Assert.Throws<FormatException>(delegate { new BigUnsignedInteger("abc", 8); });
            Assert.Throws<ArgumentNullException>(delegate { new BigUnsignedInteger((string)null, 8); });
        }

        [Fact]
        public void BigIntegerAndBigDecimalRoundTrip()
        {
            BigInteger signed = new BigInteger("-123456789012345678901234567890", 128);
            Assert.Equal("-123456789012345678901234567890", signed.Value.ToString());
            Assert.Equal(-1, signed.Signum);
            Assert.True(signed.IsNegativeValue);
            Assert.Equal(890, (int)(signed.Abs.Value % 1000));
            ByteArrayBitOutputStream signedOutput = new ByteArrayBitOutputStream();
            signed.WriteTo(signedOutput);
            BigInteger signedDecoded = new BigInteger(128).ReadFrom(new ByteArrayBitInputStream(signedOutput.ToByteArray()));
            Assert.Equal(signed, signedDecoded);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigInteger(0); });
            Assert.Throws<FormatException>(delegate { new BigInteger("x", 8); });

            BigDecimal decimalValue = new BigDecimal("123.4500", 64, 16);
            Assert.Equal("1234500", decimalValue.UnscaledValue);
            Assert.Equal(4, decimalValue.Scale);
            Assert.Equal("123.4500", decimalValue.ToPlainString());
            Assert.Equal(80, decimalValue.SizeInBits);
            ByteArrayBitOutputStream decimalOutput = new ByteArrayBitOutputStream();
            decimalValue.WriteTo(decimalOutput);
            BigDecimal decimalDecoded = new BigDecimal(64, 16).ReadFrom(new ByteArrayBitInputStream(decimalOutput.ToByteArray()));
            Assert.Equal(decimalValue, decimalDecoded);
            Assert.Equal("0.0012", new BigDecimal("1.2e-3", 64, 16).ToPlainString());
            Assert.Throws<FormatException>(delegate { new BigDecimal("abc", 64, 16); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigDecimal(0, 16); });
        }

        [Fact]
        public void DecimalPrimitiveRoundTripsDoubleAndFloat()
        {
            double value = -123.5;
            Dcp.Primitives.Decimal primitive = new Dcp.Primitives.Decimal(value);
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            primitive.WriteTo(output);
            Dcp.Primitives.Decimal decoded = new Dcp.Primitives.Decimal().ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
            Assert.Equal(value, decoded.DoubleValue());
            Assert.Equal(64, primitive.Format.SignBits + primitive.Format.ExponentBits + primitive.Format.MantissaBits);

            Dcp.Primitives.Decimal fromFloat = new Dcp.Primitives.Decimal(DecimalIntegral.FromFloat(1.5f));
            ByteArrayBitOutputStream floatOutput = new ByteArrayBitOutputStream();
            fromFloat.WriteTo(floatOutput);
            Dcp.Primitives.Decimal floatDecoded = new Dcp.Primitives.Decimal(new DecimalIntegral(false, 0, new BigUnsignedInteger(23), DecimalFormat.Ieee754Float32)).ReadFrom(new ByteArrayBitInputStream(floatOutput.ToByteArray()));
            Assert.Equal(1.5, floatDecoded.DoubleValue(), 5);
            Assert.Throws<ArgumentNullException>(delegate { new Dcp.Primitives.Decimal((DecimalIntegral)null); });
            Assert.Throws<InvalidOperationException>(delegate { new Dcp.Primitives.Decimal(new DecimalIntegral(false, 0, new BigUnsignedInteger(112), DecimalFormat.Ieee754Quadruple128)).DoubleValue(); });
        }

        [Fact]
        public void ObjectSerDeRoundTripsSimpleValues()
        {
            object[] values = new object[] { null, true, -42, 1234567890123L, -2.5, "hello", new byte[] { 1, 2, 3 } };
            for (int index = 0; index < values.Length; index++)
            {
                ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
                ObjectSerDe.WriteTo(output, values[index]);
                object decoded = ObjectSerDe.ReadFrom(new ByteArrayBitInputStream(output.ToByteArray()));
                if (values[index] == null)
                {
                    Assert.Null(decoded);
                }
                else if (values[index] is byte[])
                {
                    Assert.Equal((byte[])values[index], (byte[])decoded);
                }
                else if (values[index] is long)
                {
                    Assert.Equal(values[index].ToString(), decoded.ToString());
                }
                else
                {
                    Assert.Equal(values[index], decoded);
                }
            }

            Assert.Throws<ArgumentNullException>(delegate { ObjectSerDe.WriteTo(null, 1); });
            Assert.Throws<ArgumentNullException>(delegate { ObjectSerDe.ReadFrom(null); });
            Assert.Throws<ArgumentException>(delegate { ObjectSerDe.WriteTo(new ByteArrayBitOutputStream(), new object()); });
            ByteArrayBitOutputStream unknown = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(unknown, 99, 8);
            Assert.Throws<InvalidDataException>(delegate { ObjectSerDe.ReadFrom(new ByteArrayBitInputStream(unknown.ToByteArray())); });
        }

        [Fact]
        public void BigAndDecimalPrimitivesHandleEdgeCases()
        {
            BigUnsignedInteger zero = new BigUnsignedInteger(8);
            Assert.Equal(0, zero.BitLength);
            Assert.False(zero.TestBit(-1));
            Assert.Equal(0UL, zero.ToUInt64());
            Assert.Equal(0, zero.GetHashCode());
            Assert.True(zero.Equals(new BigUnsignedInteger(8)));
            Assert.False(zero.Equals((BigUnsignedInteger)null));
            Assert.Throws<OverflowException>(delegate { new BigUnsignedInteger("340282366920938463463374607431768211455", 128).ToUInt64(); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigUnsignedInteger(-1); });

            BigInteger negativeZero = new BigInteger(0L, 8);
            Assert.Equal(0, negativeZero.Signum);
            Assert.False(negativeZero.IsNegativeValue);
            Assert.Equal("0", negativeZero.ToString());
            Assert.Equal(0, negativeZero.GetHashCode());
            Assert.Throws<OverflowException>(delegate { new BigInteger("999999999999999999999999999", 100).ToInt64(); });
            Assert.Throws<ArgumentNullException>(delegate { new BigInteger((string)null, 8); });
            Assert.Throws<FormatException>(delegate { new BigInteger("x", 8); });

            Assert.Equal("0", new BigDecimal(64, 16).ToPlainString());
            Assert.Equal("120", new BigDecimal("1.2e2", 64, 16).ToPlainString());
            Assert.Equal("0.12", new BigDecimal(".12", 64, 16).ToPlainString());
            Assert.Equal("-0.5", new BigDecimal("-5e-1", 64, 16).ToPlainString());
            Assert.Equal("123", new BigDecimal("123", 64, 16).ToString());
            Assert.Throws<ArgumentNullException>(delegate { new BigDecimal((string)null, 64, 16); });
            Assert.Throws<ArgumentNullException>(delegate { new BigDecimal((string)null, 0, 64, 16); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new BigDecimal(64, 0); });

            Dcp.Primitives.Decimal half = new Dcp.Primitives.Decimal(new DecimalIntegral(false, 15, new BigUnsignedInteger(0, 10), DecimalFormat.Ieee754Half16));
            Assert.Equal(1.0, half.DoubleValue());
            Dcp.Primitives.Decimal halfZero = new Dcp.Primitives.Decimal(new DecimalIntegral(false, 0, new BigUnsignedInteger(0, 10), DecimalFormat.Ieee754Half16));
            Assert.Equal(0.0, halfZero.DoubleValue());
            Dcp.Primitives.Decimal halfInfinity = new Dcp.Primitives.Decimal(new DecimalIntegral(false, 31, new BigUnsignedInteger(0, 10), DecimalFormat.Ieee754Half16));
            Assert.True(double.IsPositiveInfinity(halfInfinity.DoubleValue()));
            Dcp.Primitives.Decimal bfloat = new Dcp.Primitives.Decimal(new DecimalIntegral(false, 127, new BigUnsignedInteger(0, 7), DecimalFormat.Bfloat16));
            Assert.Equal(1.0, bfloat.DoubleValue());
            Assert.Contains("IEEE_754_HALF_16", DecimalFormat.Ieee754Half16.ToString());
            Assert.Contains("Sign:", new DecimalIntegral().ToString());
            Assert.Throws<ArgumentNullException>(delegate { new Dcp.Primitives.Decimal((DecimalIntegral)null); });
        }

        [Fact]
        public void SymbolAndObjectCodecsHandleMalformedInputs()
        {
            MorseCodec morse = new MorseCodec();
            ByteArrayBitOutputStream emptyMorse = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(emptyMorse, 0, 2);
            Assert.Throws<InvalidDataException>(delegate { morse.Decode(emptyMorse.ToByteArray(), 1L); });
            ByteArrayBitOutputStream unknownMorse = new ByteArrayBitOutputStream();
            for (int dot = 0; dot < 8; dot++)
            {
                BitUtil.WriteUnsigned(unknownMorse, 1, 2);
            }

            BitUtil.WriteUnsigned(unknownMorse, 0, 2);
            Assert.Throws<InvalidDataException>(delegate { morse.Decode(unknownMorse.ToByteArray(), 1L); });
            ByteArrayBitOutputStream spaceInside = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(spaceInside, 1, 2);
            BitUtil.WriteUnsigned(spaceInside, 3, 2);
            Assert.Throws<InvalidDataException>(delegate { morse.Decode(spaceInside.ToByteArray(), 1L); });

            SmazCodec smaz = new SmazCodec();
            ByteArrayBitOutputStream longEntry = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(longEntry, 0, 8);
            Assert.Throws<InvalidDataException>(delegate { smaz.Decode(longEntry.ToByteArray(), 1L); });

            VariableNameCodec variable = new VariableNameCodec();
            ByteArrayBitOutputStream badDefinition = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badDefinition, 1, 8);
            BitUtil.WriteUnsigned(badDefinition, 5, 16);
            Assert.Throws<InvalidDataException>(delegate { variable.Decode(badDefinition.ToByteArray(), 1L); });
            ByteArrayBitOutputStream badReference = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(badReference, 2, 8);
            BitUtil.WriteUnsigned(badReference, 0, 16);
            Assert.Throws<InvalidDataException>(delegate { variable.Decode(badReference.ToByteArray(), 1L); });

            ObjectSerDe.WriteTo(new ByteArrayBitOutputStream(), 1.25f);
            ByteArrayBitOutputStream longOut = new ByteArrayBitOutputStream();
            Assert.Throws<ArgumentOutOfRangeException>(delegate { ObjectSerDe.WriteTo(longOut, new BigInteger("999999999999999999999999999999", 128)); });
            ByteArrayBitOutputStream lengthOut = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(lengthOut, 5, 8);
            BitUtil.WriteUnsigned(lengthOut, uint.MaxValue, 32);
            Assert.Throws<InvalidDataException>(delegate { ObjectSerDe.ReadFrom(new ByteArrayBitInputStream(lengthOut.ToByteArray())); });
            ByteArrayBitOutputStream longRead = new ByteArrayBitOutputStream();
            BitUtil.WriteUnsigned(longRead, 3, 8);
            new BigInteger("999999999999999999999999999999", 100).WriteTo(longRead);
            Assert.Throws<InvalidDataException>(delegate { ObjectSerDe.ReadFrom(new ByteArrayBitInputStream(longRead.ToByteArray())); });
        }

        [Fact]
        public void MorseVaricodeSmazAndVariableNameCodecsRoundTrip()
        {
            MorseCodec morse = new MorseCodec();
            byte[] morseData = Encoding.ASCII.GetBytes("SOS 123!");
            byte[] morseEncoded = morse.Encode(morseData);
            Assert.Equal(morseData, morse.Decode(morseEncoded, morseData.Length));
            Assert.Throws<ArgumentException>(delegate { morse.Encode(Encoding.ASCII.GetBytes("sos")); });
            Assert.Throws<ArgumentException>(delegate { morse.EncodeTo(new ByteArrayBitOutputStream(), new ByteArrayBitInputStream(morseData), null); });

            VaricodeCodec varicode = new VaricodeCodec();
            byte[] bytes = new byte[] { 0, 1, 2, 65, 127, 128, 255 };
            Assert.Equal(bytes, varicode.Decode(varicode.Encode(bytes), bytes.Length));
            ByteArrayBitOutputStream outOfRange = new ByteArrayBitOutputStream();
            new EliasGammaInteger(300).WriteTo(outOfRange);
            Assert.Throws<InvalidDataException>(delegate { varicode.Decode(outOfRange.ToByteArray(), 1L); });

            SmazCodec smaz = new SmazCodec();
            byte[] text = Encoding.UTF8.GetBytes("the data compression primitive string code is common");
            byte[] smazEncoded = smaz.Encode(text);
            Assert.Equal(text, smaz.Decode(smazEncoded, text.Length));
            Assert.Empty(smaz.Encode(new byte[0]));
            Assert.Empty(smaz.Decode(new byte[0], 0L));
            Assert.Throws<InvalidDataException>(delegate { smaz.Decode(new byte[] { 255 }, 1L); });
            Assert.Throws<InvalidDataException>(delegate { smaz.Decode(new byte[] { 254, 5, 1 }, 1L); });

            VariableNameCodec variable = new VariableNameCodec();
            byte[] source = Encoding.ASCII.GetBytes("int foo = foo + bar; foo");
            byte[] variableEncoded = variable.Encode(source);
            Assert.Equal(source, variable.Decode(variableEncoded, source.Length));
            Assert.Empty(variable.Encode(new byte[0]));
            Assert.Empty(variable.Decode(new byte[0], 0L));
            Assert.Throws<InvalidDataException>(delegate { variable.Decode(new byte[] { 9 }, 1L); });
            Assert.Throws<InvalidDataException>(delegate { variable.Decode(new byte[] { 2, 0, 1 }, 1L); });
        }
    }
}
