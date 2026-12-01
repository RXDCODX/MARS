using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace MARS.TTS.Infrastructure.Onnx.Services.TTS;

// ============================================================================
// Style class
// ============================================================================
public class Style(float[] ttl, long[] ttlShape, float[] dp, long[] dpShape)
{
    public float[] Ttl { get; set; } = ttl;
    public long[] TtlShape { get; set; } = ttlShape;
    public float[] Dp { get; set; } = dp;
    public long[] DpShape { get; set; } = dpShape;
}
