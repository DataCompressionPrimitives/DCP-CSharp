using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Transform
{
    /// <summary>Composes zero or more transform stages ahead of a terminal codec.</summary>
    /// <typeparam name="THint">The framing hint type.</typeparam>
    public sealed class ChainedBitStreamCodec<THint> : IBitStreamCodec<THint>
    {
        private readonly IBitStreamTransform<THint>[] transforms;
        private readonly IBitStreamCodec<THint> terminal;

        /// <summary>Creates a chained codec from a terminal codec and stages.</summary>
        public ChainedBitStreamCodec(IBitStreamCodec<THint> terminal, params IBitStreamTransform<THint>[] stages)
        {
            if (terminal == null)
            {
                throw new ArgumentNullException(nameof(terminal));
            }

            if (stages == null)
            {
                throw new ArgumentNullException(nameof(stages));
            }

            transforms = new IBitStreamTransform<THint>[stages.Length];
            for (int index = 0; index < stages.Length; index++)
            {
                if (stages[index] == null)
                {
                    throw new ArgumentNullException(nameof(stages), "Transform stage must not be null.");
                }

                transforms[index] = stages[index];
            }

            this.terminal = terminal;
        }

        /// <summary>The number of transform stages.</summary>
        public int StageCount
        {
            get { return transforms.Length; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, THint hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (transforms.Length == 0)
            {
                terminal.EncodeTo(output, input, hint);
                return;
            }

            IBitInputStream current = input;
            for (int index = 0; index < transforms.Length; index++)
            {
                IBitStreamTransform<THint> stage = transforms[index];
                ByteArrayBitOutputStream stageOutput = new ByteArrayBitOutputStream();
                stage.Forward(stageOutput, current, hint);
                current = new ByteArrayBitInputStream(stageOutput.ToByteArray());
            }

            terminal.EncodeTo(output, current, hint);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, THint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (transforms.Length == 0)
            {
                terminal.DecodeFrom(input, output, hint);
                return;
            }

            ByteArrayBitOutputStream decodedOutput = new ByteArrayBitOutputStream();
            terminal.DecodeFrom(input, decodedOutput, hint);
            IBitInputStream current = new ByteArrayBitInputStream(decodedOutput.ToByteArray());
            for (int index = transforms.Length - 1; index > 0; index--)
            {
                IBitStreamTransform<THint> stage = transforms[index];
                ByteArrayBitOutputStream stageOutput = new ByteArrayBitOutputStream();
                stage.Inverse(stageOutput, current, hint);
                current = new ByteArrayBitInputStream(stageOutput.ToByteArray());
            }

            transforms[0].Inverse(output, current, hint);
        }
    }
}
