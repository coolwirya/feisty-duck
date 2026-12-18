using System;
using System.Collections.Generic;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FeistyDuck.Vision;

/// <summary>
/// YuNet face detector (OpenCV Zoo, MIT licence). Finds faces + 5 landmarks.
/// The bundled model was re-saved with a dynamic input size, so a 1280x720 frame runs at 640x384
/// instead of being padded to 640x640. Input: BGR float (0..255), NCHW, sides multiple of 32.
/// </summary>
public sealed class YuNetDetector : IDisposable
{
    static readonly int[] Strides = { 8, 16, 32 };

    readonly InferenceSession _session;
    DenseTensor<float>? _input;
    int _inW, _inH;

    public float ScoreThreshold { get; set; } = 0.75f;
    public float NmsThreshold { get; set; } = 0.3f;

    public YuNetDetector(byte[] model)
    {
        _session = new InferenceSession(model, Onnx.Options());
    }

    /// <summary>Detect on the whole frame (longest side scaled to <paramref name="maxSide"/>).</summary>
    public List<DetectedFace> Detect(Frame frame, int maxSide = 640) => Detect(frame, 0, 0, frame.Width, frame.Height, maxSide);

    /// <summary>
    /// Detect inside a region of the frame. A small region is magnified (up to 4x), which is how faces far
    /// from the camera still get accurate landmarks. Results are in full-frame pixels.
    /// </summary>
    public List<DetectedFace> Detect(Frame frame, int roiX, int roiY, int roiW, int roiH, int maxSide = 640)
    {
        roiX = Math.Clamp(roiX, 0, frame.Width - 1);
        roiY = Math.Clamp(roiY, 0, frame.Height - 1);
        roiW = Math.Clamp(roiW, 1, frame.Width - roiX);
        roiH = Math.Clamp(roiH, 1, frame.Height - roiY);

        float scale = Math.Min(4f, (float)maxSide / Math.Max(roiW, roiH));
        int nw = Math.Max(1, (int)MathF.Round(roiW * scale));
        int nh = Math.Max(1, (int)MathF.Round(roiH * scale));
        int inW = (nw + 31) / 32 * 32, inH = (nh + 31) / 32 * 32;

        if (_input == null || _inW != inW || _inH != inH)
        {
            _input = new DenseTensor<float>(new[] { 1, 3, inH, inW });
            _inW = inW;
            _inH = inH;
        }

        FillInput(frame, roiX, roiY, roiW, roiH, nw, nh, scale);

        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor("input", _input) });
        var outputs = new Dictionary<string, float[]>();
        foreach (var r in results) outputs[r.Name] = ToArray(r.AsTensor<float>());

        var faces = new List<DetectedFace>();
        foreach (int stride in Strides)
        {
            var cls = outputs[$"cls_{stride}"];
            var obj = outputs[$"obj_{stride}"];
            var box = outputs[$"bbox_{stride}"];
            var kps = outputs[$"kps_{stride}"];
            int cols = inW / stride, rows = inH / stride;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i = r * cols + c;
                    float score = MathF.Sqrt(Math.Clamp(cls[i], 0, 1) * Math.Clamp(obj[i], 0, 1));
                    if (score < ScoreThreshold) continue;

                    float cx = (c + box[i * 4 + 0]) * stride;
                    float cy = (r + box[i * 4 + 1]) * stride;
                    float w = MathF.Exp(box[i * 4 + 2]) * stride;
                    float h = MathF.Exp(box[i * 4 + 3]) * stride;

                    var lm = new PointF2[5];
                    for (int n = 0; n < 5; n++)
                    {
                        lm[n] = new PointF2(
                            roiX + (kps[i * 10 + 2 * n] + c) * stride / scale,
                            roiY + (kps[i * 10 + 2 * n + 1] + r) * stride / scale);
                    }

                    faces.Add(new DetectedFace(roiX + (cx - w / 2) / scale, roiY + (cy - h / 2) / scale, w / scale, h / scale, score, lm));
                }
            }
        }

        return Nms(faces);
    }

    void FillInput(Frame f, int roiX, int roiY, int roiW, int roiH, int nw, int nh, float scale)
    {
        var buf = _input!.Buffer.Span;
        buf.Clear();
        int plane = _inW * _inH;
        byte[] src = f.Data;
        float inv = 1f / scale;
        int maxX = roiX + roiW - 1, maxY = roiY + roiH - 1;

        for (int y = 0; y < nh; y++)
        {
            float sy = Math.Clamp(roiY + (y + 0.5f) * inv - 0.5f, roiY, maxY);
            int y0 = (int)sy, y1 = Math.Min(y0 + 1, maxY);
            float fy = sy - y0;
            int row0 = y0 * f.Stride, row1 = y1 * f.Stride;

            for (int x = 0; x < nw; x++)
            {
                float sx = Math.Clamp(roiX + (x + 0.5f) * inv - 0.5f, roiX, maxX);
                int x0 = (int)sx, x1 = Math.Min(x0 + 1, maxX);
                float fx = sx - x0;
                int a = row0 + x0 * 4, b = row0 + x1 * 4, c = row1 + x0 * 4, d = row1 + x1 * 4;
                int o = y * _inW + x;
                for (int ch = 0; ch < 3; ch++) // B, G, R  (YuNet wants BGR)
                {
                    float top = src[a + ch] + (src[b + ch] - src[a + ch]) * fx;
                    float bot = src[c + ch] + (src[d + ch] - src[c + ch]) * fx;
                    buf[ch * plane + o] = top + (bot - top) * fy;
                }
            }
        }
    }

    /// <summary>Merge overlapping detections (e.g. from several passes), keeping the most confident.</summary>
    public List<DetectedFace> Nms(List<DetectedFace> faces)
    {
        faces.Sort((p, q) => q.Score.CompareTo(p.Score));
        var keep = new List<DetectedFace>();
        foreach (var f in faces)
        {
            bool suppressed = false;
            foreach (var k in keep)
            {
                if (IoU(f, k) > NmsThreshold) { suppressed = true; break; }
            }
            if (!suppressed) keep.Add(f);
        }
        return keep;
    }

    static float IoU(DetectedFace a, DetectedFace b)
    {
        float x1 = Math.Max(a.X, b.X), y1 = Math.Max(a.Y, b.Y);
        float x2 = Math.Min(a.X + a.W, b.X + b.W), y2 = Math.Min(a.Y + a.H, b.Y + b.H);
        float inter = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1);
        float union = a.W * a.H + b.W * b.H - inter;
        return union <= 0 ? 0 : inter / union;
    }

    static float[] ToArray(Tensor<float> t)
    {
        if (t is DenseTensor<float> dense) return dense.Buffer.ToArray();
        var arr = new float[t.Length];
        int i = 0;
        foreach (var v in t) arr[i++] = v;
        return arr;
    }

    public void Dispose() => _session.Dispose();
}
