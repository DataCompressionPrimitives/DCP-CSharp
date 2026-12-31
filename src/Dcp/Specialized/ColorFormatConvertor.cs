using System;

namespace Dcp.Specialized
{
    /// <summary>RGB/YUV colour format conversions for packed 8-bit RGB byte arrays.</summary>
    public static class ColorFormatConvertor
    {
        /// <summary>Converts packed RGB bytes to YCbCr bytes using BT.601 full-range coefficients.</summary>
        public static byte[] RgbToYcbcr(byte[] rgb)
        {
            ValidateRgb(rgb, nameof(rgb), "RGB");
            byte[] result = new byte[rgb.Length];
            for (int index = 0; index < rgb.Length; index += 3)
            {
                int red = rgb[index];
                int green = rgb[index + 1];
                int blue = rgb[index + 2];
                double y = (0.299 * red) + (0.587 * green) + (0.114 * blue);
                double cb = 128.0 - (0.168736 * red) - (0.331264 * green) + (0.5 * blue);
                double cr = 128.0 + (0.5 * red) - (0.418688 * green) - (0.081312 * blue);
                result[index] = ClampToByte(JavaRound(y));
                result[index + 1] = ClampToByte(JavaRound(cb));
                result[index + 2] = ClampToByte(JavaRound(cr));
            }

            return result;
        }

        /// <summary>Converts packed YCbCr bytes back to RGB bytes.</summary>
        public static byte[] YcbcrToRgb(byte[] ycbcr)
        {
            ValidateRgb(ycbcr, nameof(ycbcr), "YCbCr");
            byte[] result = new byte[ycbcr.Length];
            for (int index = 0; index < ycbcr.Length; index += 3)
            {
                int y = ycbcr[index];
                double cb = ycbcr[index + 1] - 128.0;
                double cr = ycbcr[index + 2] - 128.0;
                double red = y + (1.402 * cr);
                double green = y - (0.344136 * cb) - (0.714136 * cr);
                double blue = y + (1.772 * cb);
                result[index] = ClampToByte(JavaRound(red));
                result[index + 1] = ClampToByte(JavaRound(green));
                result[index + 2] = ClampToByte(JavaRound(blue));
            }

            return result;
        }

        /// <summary>Converts packed RGB bytes to one luminance byte per pixel.</summary>
        public static byte[] RgbToGrayscale(byte[] rgb)
        {
            ValidateRgb(rgb, nameof(rgb), "RGB");
            byte[] gray = new byte[rgb.Length / 3];
            for (int pixel = 0; pixel < gray.Length; pixel++)
            {
                int red = rgb[pixel * 3];
                int green = rgb[(pixel * 3) + 1];
                int blue = rgb[(pixel * 3) + 2];
                gray[pixel] = ClampToByte(JavaRound((0.299 * red) + (0.587 * green) + (0.114 * blue)));
            }

            return gray;
        }

        private static void ValidateRgb(byte[] data, string parameterName, string label)
        {
            if (data == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            if (data.Length % 3 != 0)
            {
                throw new ArgumentException(label + " data length must be a multiple of 3.", parameterName);
            }
        }

        private static double JavaRound(double value)
        {
            if (double.IsNaN(value))
            {
                return 0;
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

        private static byte ClampToByte(double value)
        {
            if (value < 0)
            {
                return 0;
            }

            if (value > 255)
            {
                return 255;
            }

            return (byte)value;
        }
    }
}
