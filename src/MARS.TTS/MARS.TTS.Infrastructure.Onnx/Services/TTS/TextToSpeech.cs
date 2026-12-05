using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace MARS.TTS.Infrastructure.Onnx.Services.TTS;

// ============================================================================
// TextToSpeech class
// ============================================================================

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TextToSpeech(
    Config cfgs,
    UnicodeProcessor textProcessor,
    InferenceSession dpOrt,
    InferenceSession textEncOrt,
    InferenceSession vectorEstOrt,
    InferenceSession vocoderOrt
)
{
    private readonly Config _cfgs = cfgs;
    public readonly int SampleRate = cfgs.Ae.SampleRate;
    private readonly int _baseChunkSize = cfgs.Ae.BaseChunkSize;
    private readonly int _chunkCompressFactor = cfgs.TTL.ChunkCompressFactor;
    private readonly int _ldim = cfgs.TTL.LatentDim;

    private (float[][][] noisyLatent, float[][][] latentMask) SampleNoisyLatent(float[] duration)
    {
        var bsz = duration.Length;
        var wavLenMax = duration.Max() * SampleRate;
        var wavLengths = duration.Select(d => (long)(d * SampleRate)).ToArray();
        var chunkSize = _baseChunkSize * _chunkCompressFactor;
        var latentLen = (int)((wavLenMax + chunkSize - 1) / chunkSize);
        var latentDim = _ldim * _chunkCompressFactor;

        // Generate random noise
        var random = new Random();
        var noisyLatent = new float[bsz][][];
        for (var b = 0; b < bsz; b++)
        {
            noisyLatent[b] = new float[latentDim][];
            for (var d = 0; d < latentDim; d++)
            {
                noisyLatent[b][d] = new float[latentLen];
                for (var t = 0; t < latentLen; t++)
                {
                    // Box-Muller transform for normal distribution
                    var u1 = 1.0 - random.NextDouble();
                    var u2 = 1.0 - random.NextDouble();
                    noisyLatent[b][d][t] = (float)(
                        Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2)
                    );
                }
            }
        }

        var latentMask = Helper.GetLatentMask(wavLengths, _baseChunkSize, _chunkCompressFactor);

        // Apply mask
        for (var b = 0; b < bsz; b++)
        {
            for (var d = 0; d < latentDim; d++)
            {
                for (var t = 0; t < latentLen; t++)
                {
                    noisyLatent[b][d][t] *= latentMask[b][0][t];
                }
            }
        }

        return (noisyLatent, latentMask);
    }

    private (float[] wav, float[] duration) _Infer(
        List<string> textList,
        List<string> langList,
        Style style,
        int totalStep,
        float speed = 1.05f
    )
    {
        var bsz = textList.Count;
        if (bsz != style.TtlShape[0])
        {
            throw new ArgumentException("Number of texts must match number of style vectors");
        }

        // Process text
        var (textIds, textMask) = textProcessor.Call(textList, langList);
        var textIdsShape = new long[] { bsz, textIds[0].Length };
        var textMaskShape = new long[] { bsz, 1, textMask[0][0].Length };

        var textIdsTensor = Helper.IntArrayToTensor(textIds, textIdsShape);
        var textMaskTensor = Helper.ArrayToTensor(textMask, textMaskShape);

        var styleTtlTensor = new DenseTensor<float>(
            style.Ttl,
            style.TtlShape.Select(x => (int)x).ToArray()
        );
        var styleDpTensor = new DenseTensor<float>(
            style.Dp,
            style.DpShape.Select(x => (int)x).ToArray()
        );

        // Run duration predictor
        var dpInputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("text_ids", textIdsTensor),
            NamedOnnxValue.CreateFromTensor("style_dp", styleDpTensor),
            NamedOnnxValue.CreateFromTensor("text_mask", textMaskTensor),
        };
        using var dpOutputs = dpOrt.Run(dpInputs);
        var durOnnx = dpOutputs.First(o => o.Name == "duration").AsTensor<float>().ToArray();

        // Apply speed factor to duration
        for (var i = 0; i < durOnnx.Length; i++)
        {
            durOnnx[i] /= speed;
        }

        // Run text encoder
        var textEncInputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("text_ids", textIdsTensor),
            NamedOnnxValue.CreateFromTensor("style_ttl", styleTtlTensor),
            NamedOnnxValue.CreateFromTensor("text_mask", textMaskTensor),
        };
        using var textEncOutputs = textEncOrt.Run(textEncInputs);
        var textEmbTensor = textEncOutputs.First(o => o.Name == "text_emb").AsTensor<float>();

        // Sample noisy latent
        var (xt, latentMask) = SampleNoisyLatent(durOnnx);
        var latentShape = new long[] { bsz, xt[0].Length, xt[0][0].Length };
        var latentMaskShape = new long[] { bsz, 1, latentMask[0][0].Length };

        var totalStepArray = Enumerable.Repeat((float)totalStep, bsz).ToArray();
        var currentStepArray = new float[bsz];

        // Iterative denoising
        for (var step = 0; step < totalStep; step++)
        {
            Array.Fill(currentStepArray, (float)step);

            var vectorEstInputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(
                    "noisy_latent",
                    Helper.ArrayToTensor(xt, latentShape)
                ),
                NamedOnnxValue.CreateFromTensor("text_emb", textEmbTensor),
                NamedOnnxValue.CreateFromTensor("style_ttl", styleTtlTensor),
                NamedOnnxValue.CreateFromTensor("text_mask", textMaskTensor),
                NamedOnnxValue.CreateFromTensor(
                    "latent_mask",
                    Helper.ArrayToTensor(latentMask, latentMaskShape)
                ),
                NamedOnnxValue.CreateFromTensor(
                    "total_step",
                    new DenseTensor<float>(totalStepArray, new int[] { bsz })
                ),
                NamedOnnxValue.CreateFromTensor(
                    "current_step",
                    new DenseTensor<float>(currentStepArray, new int[] { bsz })
                ),
            };

            using var vectorEstOutputs = vectorEstOrt.Run(vectorEstInputs);
            var denoisedLatent = vectorEstOutputs
                .First(o => o.Name == "denoised_latent")
                .AsTensor<float>();

            // Update xt
            var idx = 0;
            for (var b = 0; b < bsz; b++)
            {
                for (var d = 0; d < xt[b].Length; d++)
                {
                    for (var t = 0; t < xt[b][d].Length; t++)
                    {
                        xt[b][d][t] = denoisedLatent.GetValue(idx++);
                    }
                }
            }
        }

        // Run vocoder
        var vocoderInputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("latent", Helper.ArrayToTensor(xt, latentShape)),
        };
        using var vocoderOutputs = vocoderOrt.Run(vocoderInputs);
        var wavTensor = vocoderOutputs.First(o => o.Name == "wav_tts").AsTensor<float>();

        return (wavTensor.ToArray(), durOnnx);
    }

    public (float[] wav, float[] duration) Call(
        string text,
        string lang,
        Style style,
        int totalStep,
        float speed = 1.05f,
        float silenceDuration = 0.3f
    )
    {
        if (style.TtlShape[0] != 1)
        {
            throw new ArgumentException("Single speaker text to speech only supports single style");
        }

        text = Helper.NormalizeSpeechText(text);
        var maxLen = (lang == "ko" || lang == "ja") ? 120 : 300;
        var textList = Helper.ChunkText(text, maxLen);
        var wavCat = new List<float>();
        var durCat = 0.0f;

        foreach (var chunk in textList)
        {
            var (wav, duration) = _Infer([chunk], [lang], style, totalStep, speed);

            if (wavCat.Count == 0)
            {
                wavCat.AddRange(wav);
                durCat = duration[0];
            }
            else
            {
                var silenceLen = (int)(silenceDuration * SampleRate);
                var silence = new float[silenceLen];
                wavCat.AddRange(silence);
                wavCat.AddRange(wav);
                durCat += duration[0] + silenceDuration;
            }
        }

        return (wavCat.ToArray(), [durCat]);
    }

    public (float[] wav, float[] duration) Batch(
        List<string> textList,
        List<string> langList,
        Style style,
        int totalStep,
        float speed = 1.05f
    )
    {
        return _Infer(textList, langList, style, totalStep, speed);
    }
}
