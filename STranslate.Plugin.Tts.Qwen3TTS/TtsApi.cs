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
}
