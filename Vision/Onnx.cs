using System;
using System.IO;
using System.Reflection;
using Microsoft.ML.OnnxRuntime;

namespace FeistyDuck.Vision;

static class Onnx
{
    public static SessionOptions Options()
    {
        var o = new SessionOptions
        {
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            // One thread: the duck only needs a few detections per second, and a single thread means
            // no worker pool sitting in the background.
            IntraOpNumThreads = 1,
            InterOpNumThreads = 1,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            EnableCpuMemArena = false,   // don't hoard peak memory between runs
            EnableMemoryPattern = false,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
        };
        // ONNX Runtime threads busy-wait ("spin") between runs by default, burning CPU while idle.
        o.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        o.AddSessionConfigEntry("session.inter_op.allow_spinning", "0");
        return o;
    }

    /// <summary>Loads an ONNX model embedded in the exe (Models\*.onnx).</summary>
    public static byte[] LoadEmbeddedModel(string fileName)
    {
        var asm = Assembly.GetExecutingAssembly();
        string? name = Array.Find(asm.GetManifestResourceNames(), n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException("Embedded model not found: " + fileName);
        using var s = asm.GetManifestResourceStream(name)!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}
