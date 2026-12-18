using System;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FeistyDuck.Vision;

/// <summary>
/// SFace face recognizer (OpenCV Zoo, Apache-2.0). Aligns a face to 112x112 using its 5 landmarks
/// and returns a 128-number "face template". Two templates of the same person have high cosine similarity.
/// </summary>
public sealed class SFaceRecognizer : IDisposable
{
    const int Size = 112;

    // Standard 112x112 reference landmark positions (same as OpenCV FaceRecognizerSF::alignCrop).
    static readonly PointF2[] Reference =
    {
        new(38.2946f, 51.6963f),
        new(73.5318f, 51.5014f),
        new(56.0252f, 71.7366f),
        new(41.5493f, 92.3655f),
        new(70.7299f, 92.2041f),
    };

    readonly InferenceSession _session;
    readonly DenseTensor<float> _input = new(new[] { 1, 3, Size, Size });

    public SFaceRecognizer(byte[] model)
    {
        _session = new InferenceSession(model, Onnx.Options());
    }

    public float[] Embed(Frame frame, DetectedFace face)
    {
        Align(frame, face.Landmarks);
        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor("data", _input) });
        var output = results[0].AsTensor<float>();
        var v = new float[output.Length];
        int i = 0;
        foreach (var x in output) v[i++] = x;
        Normalize(v);
        return v;
    }

    /// <summary>Cosine similarity of two normalized templates (1 = identical, ~0 = unrelated).</summary>
    public static float Similarity(float[] a, float[] b)
    {
        float dot = 0;
        for (int i = 0; i < a.Length; i++) dot += a[i] * b[i];
        return dot;
    }

    static void Normalize(float[] v)
    {
        double sum = 0;
        foreach (var x in v) sum += x * x;
        float inv = (float)(1.0 / Math.Sqrt(Math.Max(sum, 1e-12)));
        for (int i = 0; i < v.Length; i++) v[i] *= inv;
    }

    /// <summary>Similarity-transform warp from the frame into the 112x112 RGB input tensor.</summary>
    void Align(Frame f, PointF2[] lm)
    {
        // Least-squares similarity mapping reference -> source:  src = [a -b; b a] (ref - mr) + ms
        float mrx = 0, mry = 0, msx = 0, msy = 0;
        for (int i = 0; i < 5; i++)
        {
            mrx += Reference[i].X; mry += Reference[i].Y;
            msx += lm[i].X; msy += lm[i].Y;
        }
        mrx /= 5; mry /= 5; msx /= 5; msy /= 5;

        float num1 = 0, num2 = 0, den = 0;
        for (int i = 0; i < 5; i++)
        {
            float xx = Reference[i].X - mrx, xy = Reference[i].Y - mry;
            float yx = lm[i].X - msx, yy = lm[i].Y - msy;
            num1 += xx * yx + xy * yy;
            num2 += xx * yy - xy * yx;
            den += xx * xx + xy * xy;
        }
        float a = num1 / den, b = num2 / den;

        var buf = _input.Buffer.Span;
        const int plane = Size * Size;
        byte[] src = f.Data;

        for (int v = 0; v < Size; v++)
        {
            for (int u = 0; u < Size; u++)
            {
                float rx = u - mrx, ry = v - mry;
                float sx = a * rx - b * ry + msx;
                float sy = b * rx + a * ry + msy;

                float r = 0, g = 0, bl = 0;
                if (sx >= 0 && sy >= 0 && sx < f.Width - 1 && sy < f.Height - 1)
                {
                    int x0 = (int)sx, y0 = (int)sy;
                    float fx = sx - x0, fy = sy - y0;
                    int p00 = y0 * f.Stride + x0 * 4, p01 = p00 + 4, p10 = p00 + f.Stride, p11 = p10 + 4;
                    float w00 = (1 - fx) * (1 - fy), w01 = fx * (1 - fy), w10 = (1 - fx) * fy, w11 = fx * fy;
                    bl = src[p00] * w00 + src[p01] * w01 + src[p10] * w10 + src[p11] * w11;
                    g = src[p00 + 1] * w00 + src[p01 + 1] * w01 + src[p10 + 1] * w10 + src[p11 + 1] * w11;
                    r = src[p00 + 2] * w00 + src[p01 + 2] * w01 + src[p10 + 2] * w10 + src[p11 + 2] * w11;
                }
                int o = v * Size + u;
                buf[o] = r;              // SFace wants RGB
                buf[plane + o] = g;
                buf[2 * plane + o] = bl;
            }
        }
    }

    public void Dispose() => _session.Dispose();
}
