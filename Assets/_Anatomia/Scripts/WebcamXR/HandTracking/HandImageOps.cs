using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// CPU image preprocessing for the hand models (pure, unit tested, no GPU needed):
    /// letterboxing to a square input and rotated affine crops, written as NHWC floats in [0,1].
    /// </summary>
    public static class HandImageOps
    {
        public struct Letterbox
        {
            public float Scale;     // input pixels per image pixel
            public float PadX, PadY; // padding in input pixels
            public int Size;
        }

        static Color32 Sample(HandImage img, float x, float y)
        {
            // bilinear, clamped; (x, y) in image pixels, y top-down
            x = Mathf.Clamp(x - 0.5f, 0f, img.Width - 1.001f);
            y = Mathf.Clamp(y - 0.5f, 0f, img.Height - 1.001f);
            int x0 = (int)x, y0 = (int)y;
            int x1 = Mathf.Min(x0 + 1, img.Width - 1), y1 = Mathf.Min(y0 + 1, img.Height - 1);
            float fx = x - x0, fy = y - y0;
            var p = img.Pixels;
            var a = p[y0 * img.Width + x0]; var b = p[y0 * img.Width + x1];
            var c = p[y1 * img.Width + x0]; var d = p[y1 * img.Width + x1];
            return new Color32(
                (byte)Mathf.Lerp(Mathf.Lerp(a.r, b.r, fx), Mathf.Lerp(c.r, d.r, fx), fy),
                (byte)Mathf.Lerp(Mathf.Lerp(a.g, b.g, fx), Mathf.Lerp(c.g, d.g, fx), fy),
                (byte)Mathf.Lerp(Mathf.Lerp(a.b, b.b, fx), Mathf.Lerp(c.b, d.b, fx), fy), 255);
        }

        public static Letterbox ComputeLetterbox(int width, int height, int size)
        {
            float s = size / (float)Mathf.Max(width, height);
            return new Letterbox { Scale = s, PadX = (size - width * s) * 0.5f, PadY = (size - height * s) * 0.5f, Size = size };
        }

        /// <summary>Fits the whole image in a size×size square (black borders). Output NHWC [0,1].</summary>
        public static Letterbox LetterboxToTensor(HandImage img, int size, float[] dst)
        {
            var lb = ComputeLetterbox(img.Width, img.Height, size);
            int i = 0;
            for (int y = 0; y < size; y++)
            {
                float sy = (y + 0.5f - lb.PadY) / lb.Scale;
                for (int x = 0; x < size; x++)
                {
                    float sx = (x + 0.5f - lb.PadX) / lb.Scale;
                    if (sx < 0 || sy < 0 || sx >= img.Width || sy >= img.Height) { dst[i++] = 0; dst[i++] = 0; dst[i++] = 0; continue; }
                    var c = Sample(img, sx, sy);
                    dst[i++] = c.r / 255f; dst[i++] = c.g / 255f; dst[i++] = c.b / 255f;
                }
            }
            return lb;
        }

        /// <summary>Letterbox input coordinates (normalized 0..1) → image pixels.</summary>
        public static Vector2 LetterboxToImage(Letterbox lb, Vector2 norm)
            => new Vector2((norm.x * lb.Size - lb.PadX) / lb.Scale, (norm.y * lb.Size - lb.PadY) / lb.Scale);

        /// <summary>
        /// Crops a rotated square ROI (centre and side in image pixels, rotation in radians, image
        /// coordinates with y down) into a size×size NHWC tensor.
        /// </summary>
        public static void CropToTensor(HandImage img, HandRoi roi, int size, float[] dst)
        {
            float cos = Mathf.Cos(roi.Rotation), sin = Mathf.Sin(roi.Rotation);
            int i = 0;
            for (int y = 0; y < size; y++)
            {
                float ly = ((y + 0.5f) / size - 0.5f) * roi.Size;
                for (int x = 0; x < size; x++)
                {
                    float lx = ((x + 0.5f) / size - 0.5f) * roi.Size;
                    float sx = roi.Center.x + cos * lx - sin * ly;
                    float sy = roi.Center.y + sin * lx + cos * ly;
                    if (sx < 0 || sy < 0 || sx >= img.Width || sy >= img.Height) { dst[i++] = 0; dst[i++] = 0; dst[i++] = 0; continue; }
                    var c = Sample(img, sx, sy);
                    dst[i++] = c.r / 255f; dst[i++] = c.g / 255f; dst[i++] = c.b / 255f;
                }
            }
        }
    }

    /// <summary>Rotated square region of interest in image pixels (y down).</summary>
    public struct HandRoi
    {
        public Vector2 Center;
        public float Size;
        public float Rotation;

        /// <summary>Crop-normalized point (0..1) → image pixels.</summary>
        public Vector2 CropToImage(Vector2 crop01)
        {
            float lx = (crop01.x - 0.5f) * Size, ly = (crop01.y - 0.5f) * Size;
            float cos = Mathf.Cos(Rotation), sin = Mathf.Sin(Rotation);
            return new Vector2(Center.x + cos * lx - sin * ly, Center.y + sin * lx + cos * ly);
        }
    }
}
