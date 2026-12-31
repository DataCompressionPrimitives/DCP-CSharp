using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Dynamic Markov Compression (DMC) codec for byte arrays.</summary>
    public sealed class DmcCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int CloneThreshold = 512;
        private const int MaximumStates = 65536;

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

            int length = CodecSupport.CheckedLength(hint, "DMC");
            if (length == 0)
            {
                return;
            }

            DmcModel model = new DmcModel();
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            for (int index = 0; index < length; index++)
            {
                int inputByte = input.ReadByte();
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    int bit = (inputByte >> bitIndex) & 1;
                    DmcState state = model.Current();
                    int zeroCount = state.ZeroCount;
                    int total = state.ZeroCount + state.OneCount;
                    if (bit == 0)
                    {
                        encoder.Encode(0, zeroCount, total);
                    }
                    else
                    {
                        encoder.Encode(zeroCount, total, total);
                    }

                    model.AfterBit(bit);
                }
            }

            encoder.Finish();
            BitUtil.WriteUnsigned(output, 0, 32);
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

            int length = CodecSupport.CheckedLength(hint, "DMC");
            if (length == 0)
            {
                return;
            }

            DmcModel model = new DmcModel();
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            for (int byteIndex = 0; byteIndex < length; byteIndex++)
            {
                int value = 0;
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    DmcState state = model.Current();
                    int zeroCount = state.ZeroCount;
                    int total = state.ZeroCount + state.OneCount;
                    int symbolValue = decoder.Value(total);
                    int bit;
                    if (symbolValue < zeroCount)
                    {
                        bit = 0;
                        decoder.Update(0, zeroCount, total);
                    }
                    else
                    {
                        bit = 1;
                        decoder.Update(zeroCount, total, total);
                    }

                    model.AfterBit(bit);
                    value = (value << 1) | bit;
                }

                output.WriteByte((byte)value);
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

        private sealed class DmcState
        {
            public int ZeroCount = 1;
            public int OneCount = 1;
            public int NextZero;
            public int NextOne;
        }

        private sealed class DmcModel
        {
            private readonly List<DmcState> states = new List<DmcState>();
            private int currentState;
            private int totalStates = 1;

            public DmcModel()
            {
                states.Add(new DmcState());
            }

            public DmcState Current()
            {
                return states[currentState];
            }

            public void AfterBit(int bit)
            {
                DmcState state = states[currentState];
                if (bit == 0)
                {
                    state.ZeroCount++;
                }
                else
                {
                    state.OneCount++;
                }

                int previousState = currentState;
                currentState = bit == 0 ? state.NextZero : state.NextOne;
                DmcState nextState = states[currentState];
                if (nextState.ZeroCount + nextState.OneCount >= CloneThreshold)
                {
                    if (totalStates < MaximumStates)
                    {
                        DmcState clone = new DmcState();
                        clone.ZeroCount = Math.Max(1, nextState.ZeroCount / 2);
                        clone.OneCount = Math.Max(1, nextState.OneCount / 2);
                        clone.NextZero = nextState.NextZero;
                        clone.NextOne = nextState.NextOne;
                        nextState.ZeroCount = Math.Max(1, nextState.ZeroCount - clone.ZeroCount);
                        nextState.OneCount = Math.Max(1, nextState.OneCount - clone.OneCount);
                        states.Add(clone);
                        int cloneIndex = states.Count - 1;
                        totalStates++;
                        if (bit == 0)
                        {
                            states[previousState].NextZero = cloneIndex;
                        }
                        else
                        {
                            states[previousState].NextOne = cloneIndex;
                        }

                        currentState = cloneIndex;
                    }
                    else
                    {
                        nextState.ZeroCount = (nextState.ZeroCount + 1) / 2;
                        nextState.OneCount = (nextState.OneCount + 1) / 2;
                    }
                }
            }
        }
    }
}
