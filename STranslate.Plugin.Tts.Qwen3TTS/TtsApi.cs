using System.IO;
using System.Text.Json.Nodes;

namespace STranslate.Plugin.Tts.Qwen3TTS;

/// <summary>
/// 通义 TTS 接口的公共约定：模型名、接口路径与请求体构造。
/// 兼容两种后端：
/// 1. 官方百炼 DashScope（qwen3-tts-flash / qwen3-tts-instruct-flash）
///    POST {BaseUrl}/api/v1/services/aigc/multimodal-generation/generation
/// 2. Token Plan 网关（qwen-audio-3.0-tts-plus）
///    POST {BaseUrl}/api/v1/services/audio/tts/SpeechSynthesizer
///    BaseUrl 可填写 .../compatible-mode/v1，请求时会自动去掉该后缀。
/// </summary>
public static class TtsApi
{
    public const string Qwen3TtsFlash = "qwen3-tts-flash";
    public const string Qwen3TtsInstructFlash = "qwen3-tts-instruct-flash";
    public const string QwenAudio30TtsPlus = "qwen-audio-3.0-tts-plus";

    public const string MultimodalPath = "/api/v1/services/aigc/multimodal-generation/generation";
    public const string SpeechSynthesizerPath = "/api/v1/services/audio/tts/SpeechSynthesizer";

    public const string DefaultTokenPlanVoice = "longanlingxin";

    /// <summary>
    /// 是否为 Token Plan 网关上的 qwen-audio 系列 TTS 模型。
    /// </summary>
    public static bool IsTokenPlanModel(string model) =>
        !string.IsNullOrWhiteSpace(model) &&
        model.StartsWith("qwen-audio-", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// BaseUrl 是否指向 Token Plan 网关。
    /// </summary>
    public static bool IsTokenPlanBaseUrl(string baseUrl) =>
        !string.IsNullOrWhiteSpace(baseUrl) &&
        baseUrl.Contains("token-plan", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 根据 BaseUrl 自动纠正模型：
    /// Token Plan 网关不提供 qwen3-tts 模型，若用户仍保留旧模型（qwen3-tts-flash 等），
    /// 自动切换为网关上的 qwen-audio-3.0-tts-plus。
    /// </summary>
    public static string ResolveModel(string baseUrl, string model)
    {
        if (IsTokenPlanBaseUrl(baseUrl) && !IsTokenPlanModel(model))
        {
            return QwenAudio30TtsPlus;
        }
        return string.IsNullOrWhiteSpace(model) ? Qwen3TtsFlash : model;
    }

    /// <summary>
    /// 是否为 qwen3-tts-instruct 模型（支持自然语言语气指令）。
    /// </summary>
    public static bool IsInstructModel(string model) =>
        !string.IsNullOrWhiteSpace(model) &&
        model.StartsWith("qwen3-tts-instruct", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 归一化 BaseUrl：去掉首尾空白、末尾斜杠，以及 Token Plan 兼容模式的
    /// /compatible-mode/v1 后缀（该网关的原生 TTS 路由挂在根路径下）。
    /// </summary>
    public static string NormalizeBaseUrl(string baseUrl)
    {
        var url = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
        foreach (var suffix in new[] { "/compatible-mode/v1", "/compatible-mode", "/v1" })
        {
            if (url.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                url = url[..^suffix.Length].TrimEnd('/');
                break;
            }
        }
        return url;
    }

    /// <summary>
    /// 根据 BaseUrl 与模型拼出实际请求地址。
    /// </summary>
    public static string BuildEndpointUrl(string baseUrl, string model)
    {
        var normalized = NormalizeBaseUrl(baseUrl);
        return IsTokenPlanModel(model)
            ? normalized + SpeechSynthesizerPath
            : normalized + MultimodalPath;
    }

    /// <summary>
    /// 当前模型下生效的音色：Token Plan 模型只会用它的内置音色，
    /// 避免旧配置里残留的 Cherry 等音色导致 400。
    /// </summary>
    public static string GetEffectiveVoice(string model, string voice)
    {
        if (IsTokenPlanModel(model))
        {
            return string.IsNullOrWhiteSpace(voice) || !IsTokenPlanVoice(voice)
                ? DefaultTokenPlanVoice
                : voice;
        }
        return string.IsNullOrWhiteSpace(voice) ? "Cherry" : voice;
    }

    public static bool IsTokenPlanVoice(string voice) =>
        string.Equals(voice, "longanlingxin", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(voice, "longanlufeng", StringComparison.OrdinalIgnoreCase) ||
        (!string.IsNullOrWhiteSpace(voice) && voice.StartsWith("qwen-audio-", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 构造两种后端通用的合成请求体。
    /// </summary>
    /// <param name="model">模型名</param>
    /// <param name="voice">音色</param>
    /// <param name="text">待合成文本</param>
    /// <param name="languageType">界面上的语言设置：auto / Chinese / English</param>
    /// <param name="instructions">语气指令（instruct 模型或 qwen-audio 模型生效）</param>
    /// <param name="speed">语速 0.5 ~ 2.0（仅 Token Plan qwen-audio 模型支持）</param>
    public static JsonObject BuildRequestBody(
        string model,
        string voice,
        string text,
        string languageType = "auto",
        string instructions = "",
        double speed = 1.0)
    {
        var effectiveVoice = GetEffectiveVoice(model, voice);

        if (IsTokenPlanModel(model))
        {
            var input = new JsonObject
            {
                ["text"] = text,
                ["voice"] = effectiveVoice,
                ["format"] = "wav",
                ["sample_rate"] = 24000
            };

            var clampedSpeed = Math.Clamp(speed, 0.5, 2.0);
            if (Math.Abs(clampedSpeed - 1.0) > 0.001)
            {
                input["rate"] = Math.Round(clampedSpeed, 2);
            }

            var lang = MapLanguageHint(languageType, text);
            if (!string.IsNullOrEmpty(lang))
            {
                input["language_hints"] = new JsonArray(lang);
            }

            if (!string.IsNullOrWhiteSpace(instructions))
            {
                input["instruction"] = instructions;
            }

            return new JsonObject
            {
                ["model"] = model,
                ["input"] = input
            };
        }

        var nativeInput = new JsonObject
        {
            ["text"] = text,
            ["voice"] = effectiveVoice,
            ["language_type"] = GetLanguageType(languageType, text),
            ["format"] = "wav",
            ["sample_rate"] = 24000
        };

        if (IsInstructModel(model) && !string.IsNullOrWhiteSpace(instructions))
        {
            nativeInput["instructions"] = instructions;
            nativeInput["optimize_instructions"] = true;
        }

        return new JsonObject
        {
            ["model"] = model,
            ["input"] = nativeInput
        };
    }

    private static string GetLanguageType(string languageType, string text)
    {
        if (!string.IsNullOrWhiteSpace(languageType) && languageType != "auto")
        {
            return languageType;
        }

        var chineseCount = text.Count(c => c >= 0x4E00 && c <= 0x9FFF);
        return chineseCount > 0 ? "Chinese" : "English";
    }

    private static string MapLanguageHint(string languageType, string text)
    {
        if (!string.IsNullOrWhiteSpace(languageType) && languageType != "auto")
        {
            return languageType.Equals("Chinese", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
        }

        var chineseCount = text.Count(c => c >= 0x4E00 && c <= 0x9FFF);
        return chineseCount > 0 ? "zh" : "en";
    }

    // ───────────────────────── 长文本分句 & WAV 拼接 ─────────────────────────

    private static readonly char[] SentenceEndChars = { '。', '！', '？', '!', '?', '；', ';', '\n' };
    private static readonly char[] ClauseSplitChars = { '，', ',', '、', '：', ':' };

    /// <summary>
    /// 将长文本按标点切分为不超过 maxChars 的句子块，尽量保持语义完整。
    /// </summary>
    public static IReadOnlyList<string> SplitText(string text, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        maxChars = Math.Clamp(maxChars, 30, 1000);

        var trimmed = text.Trim();
        if (trimmed.Length <= maxChars) return new[] { trimmed };

        // 1. 按句末标点切句
        var sentences = new List<string>();
        var sb = new System.Text.StringBuilder();
        foreach (var c in trimmed)
        {
            sb.Append(c);
            if (Array.IndexOf(SentenceEndChars, c) >= 0)
            {
                var s = sb.ToString().Trim();
                if (s.Length > 0) sentences.Add(s);
                sb.Clear();
            }
        }
        if (sb.Length > 0)
        {
            var s = sb.ToString().Trim();
            if (s.Length > 0) sentences.Add(s);
        }

        // 2. 超长句再按逗号等次级标点切分
        var pieces = new List<string>();
        foreach (var sentence in sentences)
        {
            if (sentence.Length <= maxChars)
            {
                pieces.Add(sentence);
                continue;
            }

            var sb2 = new System.Text.StringBuilder();
            foreach (var c in sentence)
            {
                sb2.Append(c);
                if (Array.IndexOf(ClauseSplitChars, c) >= 0)
                {
                    var s = sb2.ToString();
                    if (s.Length > 0) pieces.Add(s);
                    sb2.Clear();
                }
            }
            if (sb2.Length > 0) pieces.Add(sb2.ToString());
        }

        // 3. 仍超长的片段按固定长度硬切
        var finalPieces = new List<string>();
        foreach (var p in pieces)
        {
            if (p.Length <= maxChars)
            {
                finalPieces.Add(p);
                continue;
            }
            for (var i = 0; i < p.Length; i += maxChars)
            {
                finalPieces.Add(p.Substring(i, Math.Min(maxChars, p.Length - i)));
            }
        }

        // 4. 贪心合并成不超过 maxChars 的块
        var chunks = new List<string>();
        var cur = new System.Text.StringBuilder();
        foreach (var p in finalPieces)
        {
            if (cur.Length > 0 && cur.Length + p.Length > maxChars)
            {
                chunks.Add(cur.ToString().Trim());
                cur.Clear();
            }
            cur.Append(p);
        }
        if (cur.Length > 0) chunks.Add(cur.ToString().Trim());

        return chunks.Where(c => c.Length > 0).ToList();
    }

    /// <summary>
    /// 从 WAV 字节中提取 PCM 数据（跳过 RIFF/fmt 等块）。
    /// </summary>
    public static byte[] ExtractWavPcm(byte[] wav)
    {
        if (wav is null || wav.Length < 44) return Array.Empty<byte>();
        if (wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F' ||
            wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E')
        {
            return Array.Empty<byte>();
        }

        var pos = 12;
        while (pos + 8 <= wav.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(wav, pos, 4);
            var size = BitConverter.ToInt32(wav, pos + 4);

            if (id == "data")
            {
                var start = pos + 8;
                var avail = wav.Length - start;
                var take = size > 0 && size <= avail ? size : avail;
                var pcm = new byte[take];
                Buffer.BlockCopy(wav, start, pcm, 0, take);
                return pcm;
            }

            if (size < 0 || pos + 8L + size > wav.Length) break;
            pos += 8 + size + (size & 1);
        }

        return Array.Empty<byte>();
    }

    /// <summary>
    /// 用 PCM 数据重新封装一个 WAV 文件（默认 24kHz / 单声道 / 16bit）。
    /// </summary>
    public static byte[] BuildWav(byte[] pcm, int sampleRate = 24000, short channels = 1, short bitsPerSample = 16)
    {
        using var ms = new MemoryStream(44 + pcm.Length);
        using var bw = new BinaryWriter(ms);

        var blockAlign = channels * bitsPerSample / 8;
        var byteRate = sampleRate * blockAlign;

        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + pcm.Length);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write((short)blockAlign);
        bw.Write(bitsPerSample);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(pcm.Length);
        bw.Write(pcm);
        bw.Flush();

        return ms.ToArray();
    }
}
