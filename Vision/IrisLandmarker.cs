using System;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FeistyDuck.Vision;

/// <summary>Where one eye is looking, measured from its iris and eyelids (eye-aligned, image directions).</summary>
/// <param name="IrisH">Iris left/right of the eye centre ÷ eye width. + = towards image-right. ~±0.2 at full eye turn.</param>
/// <param name="IrisV">Iris above/below the eye centre ÷ eye width. + = down.</param>
/// <param name="Openness">Eyelid gap ÷ eye width. Drops when looking down or blinking.</param>
/// <param name="EyeWidthPx">Corner-to-corner eye width in the frame (pixels): small = less reliable.</param>
/// <param name="Iris">Iris centre in frame pixels.</param>
/// <param name="CornerA">One eye corner in frame pixels.</param>
/// <param name="CornerB">The other eye corner in frame pixels.</param>
public readonly record struct EyeReading(float IrisH, float IrisV, float Openness, float EyeWidthPx,
                                         PointF2 Iris, PointF2 CornerA, PointF2 CornerB);

/// <summary>Both eyes of one face (average of the two, plus each eye for drawing).</summary>
public sealed record EyeGaze(EyeReading Left, EyeReading Right)
{
    public float IrisH => (Left.IrisH + Right.IrisH) / 2;
    public float IrisV => (Left.IrisV + Right.IrisV) / 2;
    public float Openness => (Left.Openness + Right.Openness) / 2;
    public float EyeWidthPx => (Left.EyeWidthPx + Right.EyeWidthPx) / 2;
}

/// <summary>
/// MediaPipe Iris landmark model (Google, Apache-2.0), converted to ONNX. Input: a 64x64 RGB crop around one eye,
/// output: 71 eye-contour/brow points + 5 iris points. The image-right eye is mirrored first, as MediaPipe does.
/// Runs only on faces close enough for the eyes to be visible (the caller decides), ~8 ms per eye on one CPU thread.
/// </summary>
public sealed class IrisLandmarker : IDisposable
{
    const int Size = 64;
    /// <summary>Crop side ÷ distance between the two eyes (≈ MediaPipe's 2.3 × eye width).</summary>
    const float CropScale = 1.1f;

    readonly InferenceSession _session;
    readonly string _inputName;
    readonly DenseTensor<float> _input = new(new[] { 1, 3, Size, Size });

    public IrisLandmarker(byte[] model)
    {
        _session = new InferenceSession(model, Onnx.Options());
        _inputName = _session.InputMetadata.Keys.GetEnumerator() is var e && e.MoveNext() ? e.Current : "input_1";
    }

    /// <summary>Reads both eyes of a face (landmarks from YuNet). Null if the face has no landmarks.</summary>
    public EyeGaze? Read(Frame frame, DetectedFace face)
    {
        var l = face.Landmarks;
        if (l.Length < 2) return null;
        float dx = l[1].X - l[0].X, dy = l[1].Y - l[0].Y;
        float eyeDist = MathF.Sqrt(dx * dx + dy * dy);
        if (eyeDist < 4) return null;
        float c = dx / eyeDist, s = dy / eyeDist;
        var left = ReadEye(frame, l[0], c, s, eyeDist * CropScale, flip: false);
        var right = ReadEye(frame, l[1], c, s, eyeDist * CropScale, flip: true);
        return new EyeGaze(left, right);
    }

    EyeReading ReadEye(Frame f, PointF2 centre, float c, float s, float side, bool flip)
    {
        // dst (crop pixel) -> src (frame):  src = centre + R * (dst - 32) * side/64, with R = rotation by the eye-line angle.
        float k = side / Size;
        Fill(f, centre, c * k, s * k, flip);

        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, _input) });
        float[] contour = Flatten(results[0].AsTensor<float>()); // 71 x (x,y,z)
        float[] iris = Flatten(results[1].AsTensor<float>());    // 5 x (x,y,z), [0] = centre

        // Work in crop coordinates, unmirrored, so + x = image-right along the eye line.
        PointF2 P(float[] a, int i) => new(flip ? Size - a[i * 3] : a[i * 3], a[i * 3 + 1]);
        PointF2 ToFrame(PointF2 p)
        {
            float ux = (p.X - Size / 2f) * k, uy = (p.Y - Size / 2f) * k;
            return new(centre.X + ux * c - uy * s, centre.Y + ux * s + uy * c);
        }

        var a0 = P(contour, 0);
        var a8 = P(contour, 8);
        if (a8.X < a0.X) (a0, a8) = (a8, a0);
        float ex = a8.X - a0.X, ey = a8.Y - a0.Y;
        float width = MathF.Max(1e-3f, MathF.Sqrt(ex * ex + ey * ey));
        float ux0 = ex / width, uy0 = ey / width;
        var mid = new PointF2((a0.X + a8.X) / 2, (a0.Y + a8.Y) / 2);
        var ic = P(iris, 0);
        float rx = ic.X - mid.X, ry = ic.Y - mid.Y;
        float irisH = (rx * ux0 + ry * uy0) / width;
        float irisV = (-rx * uy0 + ry * ux0) / width;

        // Eyelids: contour 1..7 = lower lid, 9..15 = upper lid. Use the middle part of each.
        float lower = 0, upper = 0;
        for (int i = 2; i <= 6; i++) lower += P(contour, i).Y;
        for (int i = 10; i <= 14; i++) upper += P(contour, i).Y;
        float openness = (lower - upper) / 5 / width;

        return new EyeReading(irisH, irisV, openness, width * k, ToFrame(ic), ToFrame(a0), ToFrame(a8));
    }

    static float[] Flatten(Tensor<float> t)
    {
        var v = new float[t.Length];
        int i = 0;
        foreach (var x in t) v[i++] = x;
        return v;
    }

    /// <summary>Bilinear rotated crop from the BGRA frame into the RGB [0,1] NCHW input tensor.</summary>
    void Fill(Frame f, PointF2 centre, float ac, float as_, bool flip)
    {
        var buf = _input.Buffer.Span;
        byte[] d = f.Data;
        int w = f.Width, h = f.Height, stride = f.Stride;
        const float inv = 1f / 255f;
        for (int y = 0; y < Size; y++)
        {
            float vy = y - Size / 2f + 0.5f;
            for (int x = 0; x < Size; x++)
            {
                float vx = (flip ? Size - 1 - x : x) - Size / 2f + 0.5f;
                float sx = centre.X + vx * ac - vy * as_ - 0.5f;
                float sy = centre.Y + vx * as_ + vy * ac - 0.5f;
                int x0 = (int)MathF.Floor(sx), y0 = (int)MathF.Floor(sy);
                float fx = sx - x0, fy = sy - y0;
                float r = 0, g = 0, b = 0;
                Accumulate(d, stride, w, h, x0, y0, (1 - fx) * (1 - fy), ref r, ref g, ref b);
                Accumulate(d, stride, w, h, x0 + 1, y0, fx * (1 - fy), ref r, ref g, ref b);
                Accumulate(d, stride, w, h, x0, y0 + 1, (1 - fx) * fy, ref r, ref g, ref b);
                Accumulate(d, stride, w, h, x0 + 1, y0 + 1, fx * fy, ref r, ref g, ref b);
                int o = y * Size + x;
                buf[o] = r * inv;
                buf[Size * Size + o] = g * inv;
                buf[2 * Size * Size + o] = b * inv;
            }
        }
    }

    static void Accumulate(byte[] d, int stride, int w, int h, int x, int y, float wt, ref float r, ref float g, ref float b)
    {
        x = Math.Clamp(x, 0, w - 1);
        y = Math.Clamp(y, 0, h - 1);
        int i = y * stride + x * 4;
        b += d[i] * wt;
        g += d[i + 1] * wt;
        r += d[i + 2] * wt;
    }

    public void Dispose() => _session.Dispose();
}
