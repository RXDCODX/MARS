using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace MARS.TTS.Infrastructure.Onnx.Services.TTS;

// ============================================================================
// Configuration classes
// ============================================================================

public class Config
{
    public AeConfig Ae { get; set; } = null!;
    public TTLConfig TTL { get; set; } = null!;

    public class AeConfig
    {
        public int SampleRate { get; set; }
        public int BaseChunkSize { get; set; }
    }

    public class TTLConfig
    {
        public int ChunkCompressFactor { get; set; }
        public int LatentDim { get; set; }
    }
}
