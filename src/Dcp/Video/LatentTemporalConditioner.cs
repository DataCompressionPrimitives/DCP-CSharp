using System;

namespace Dcp.Video
{
    /// <summary>
    /// Deterministic integer temporal latent conditioning at 1/8 frame rate and blended intra/inter
    /// refresh block selection.
    /// </summary>
    public static class LatentTemporalConditioner
    {
        private const int TemporalScale = 8;
        private const int ShortMinValue = -32768;
        private const int ShortMaxValue = 32767;

        /// <summary>Downsamples 8-frame groups to 1/8-rate latents using integer arithmetic.</summary>
        public static int[] Downsample8(short[] frames, int frameLength)
        {
            if (frames == null)
            {
                throw new ArgumentNullException(nameof(frames));
            }

            if (frameLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameLength), "Frames and frame length must be valid.");
            }

            if (frames.Length % (frameLength * TemporalScale) != 0)
            {
                throw new ArgumentException("Frame count must be a multiple of eight.", nameof(frames));
            }

            int outputFrames = frames.Length / (frameLength * TemporalScale);
            int[] latent = new int[outputFrames * frameLength];
            for (int frame = 0; frame < outputFrames; frame++)
            {
                for (int pixel = 0; pixel < frameLength; pixel++)
                {
                    long sum = 0;
                    for (int sample = 0; sample < TemporalScale; sample++)
                    {
                        sum += frames[((frame * TemporalScale) + sample) * frameLength + pixel];
                    }

                    latent[(frame * frameLength) + pixel] = (int)JavaRound((double)sum / TemporalScale);
                }
            }

            return latent;
        }

        /// <summary>Repeats each latent frame eight times for deterministic 1/8-scale expansion.</summary>
        public static short[] Upsample8(int[] latent, int outputFrameCount, int frameLength)
        {
            if (latent == null)
            {
                throw new ArgumentNullException(nameof(latent));
            }

            if (outputFrameCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(outputFrameCount));
            }

            if (frameLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameLength), "Invalid latent expansion arguments.");
            }

            if (latent.Length % frameLength != 0)
            {
                throw new ArgumentException("Invalid latent expansion arguments.", nameof(latent));
            }

            int latentFrames = latent.Length / frameLength;
            if (latentFrames == 0 && outputFrameCount > 0)
            {
                throw new ArgumentException("Empty latent cannot expand to frames.", nameof(latent));
            }

            short[] frames = new short[outputFrameCount * frameLength];
            for (int frame = 0; frame < outputFrameCount; frame++)
            {
                int latentFrame = Math.Min(latentFrames - 1, frame / TemporalScale);
                for (int pixel = 0; pixel < frameLength; pixel++)
                {
                    int value = latent[(latentFrame * frameLength) + pixel];
                    if (value < ShortMinValue)
                    {
                        value = ShortMinValue;
                    }
                    else if (value > ShortMaxValue)
                    {
                        value = ShortMaxValue;
                    }

                    frames[(frame * frameLength) + pixel] = (short)value;
                }
            }

            return frames;
        }

        /// <summary>Selects intra samples for refreshed blocks and inter samples otherwise.</summary>
        public static short[] BlendRefresh(
            short[] inter,
            short[] intra,
            int blockSize,
            bool[] refreshedBlocks)
        {
            if (inter == null)
            {
                throw new ArgumentNullException(nameof(inter));
            }

            if (intra == null)
            {
                throw new ArgumentNullException(nameof(intra));
            }

            if (refreshedBlocks == null)
            {
                throw new ArgumentNullException(nameof(refreshedBlocks));
            }

            if (inter.Length != intra.Length
                || blockSize <= 0
                || inter.Length % blockSize != 0
                || refreshedBlocks.Length != inter.Length / blockSize)
            {
                throw new ArgumentException("Invalid refresh block dimensions.");
            }

            short[] result = new short[inter.Length];
            for (int block = 0; block < refreshedBlocks.Length; block++)
            {
                int start = block * blockSize;
                short[] source = refreshedBlocks[block] ? intra : inter;
                Array.Copy(source, start, result, start, blockSize);
            }

            return result;
        }

        private static double JavaRound(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            if (value >= 4503599627370496.0)
            {
                return value;
            }

            if (value <= -4503599627370496.0)
            {
                return value;
            }

            return Math.Floor(value + 0.5);
        }
    }
}
