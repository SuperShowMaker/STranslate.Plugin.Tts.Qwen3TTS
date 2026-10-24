using Microsoft.Extensions.Logging;
using STranslate.Plugin.Tts.Qwen3TTS.View;
using STranslate.Plugin.Tts.Qwen3TTS.ViewModel;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Controls;

namespace STranslate.Plugin.Tts.Qwen3TTS;

/// <summary>
/// 阿里通义 Qwen3-TTS 语音合成插件主入口。
/// 基于百炼(DashScope) OpenAI 兼容的多模态生成接口，输出 WAV/MP3 音频并播放。
/// </summary>
/// <remarks>
/// 接口：POST {BaseUrl}/api/v1/services/aigc/multimodal-generation/generation
/// BaseUrl 默认 https://dashscope.aliyuncs.com，国际站为 https://dashscope-intl.aliyuncs.com
/// 请求体：{ model, input: { text, voice, language_type, instructions, format, sample_rate } }
/// 返回：output.audio.url（音频文件 URL，24 小时有效）
/// </remarks>
public class Main : ITtsPlugin
{
    private Control? _settingUi;
    private SettingsViewModel? _viewModel;
    private Settings Settings { get; set; } = null!;
    private IPluginContext Context { get; set; } = null!;

    /// <summary>
    /// 获取插件的设置界面
    /// </summary>
    public Control GetSettingUI()
    {
        _viewModel ??= new SettingsViewModel(Context, Settings);
        _settingUi ??= new SettingsView { DataContext = _viewModel };
        return _settingUi;
    }

    /// <summary>
    /// 初始化插件，加载持久化配置
    /// </summary>
    public void Init(IPluginContext context)
    {
        Context = context;
        Settings = context.LoadSettingStorage<Settings>();
    }

    /// <summary>
    /// 释放插件占用的资源
    /// </summary>
    public void Dispose() => _viewModel?.Dispose();

    /// <summary>
    /// 播放文本的语音合成
    /// </summary>
    public async Task PlayAudioAsync(string text, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(Settings.BaseUrl))
        {
            Context.Snackbar.ShowError(Context.GetTranslation("Plugin_Tts_Qwen3TTS_BaseUrl_Empty"));
            return;
        }

        if (string.IsNullOrWhiteSpace(Settings.ApiKey))
        {
            Context.Snackbar.ShowError(Context.GetTranslation("Plugin_Tts_Qwen3TTS_ApiKey_Empty"));
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            Context.Snackbar.ShowWarning(Context.GetTranslation("Plugin_Tts_Qwen3TTS_Text_Empty"));
            return;
        }

        try
        {
            // 构造请求体
            var input = new JsonObject
            {
                ["text"] = text,
                ["voice"] = string.IsNullOrWhiteSpace(Settings.Voice) ? "Cherry" : Settings.Voice,
                ["language_type"] = GetLanguageType(text)
            };

            // 仅 qwen3-tts-instruct-flash 支持自然语言指令
            var isInstruct = Settings.Model.StartsWith("qwen3-tts-instruct", StringComparison.OrdinalIgnoreCase);
            if (isInstruct && !string.IsNullOrWhiteSpace(Settings.Instructions))
            {
                input["instructions"] = Settings.Instructions;
                input["optimize_instructions"] = true;
            }

            input["format"] = "wav";   // 固定 WAV 输出
            input["sample_rate"] = 24000; // 采样率写死为 24000Hz（Qwen 默认，音质均衡）

            var requestBody = new JsonObject
            {
                ["model"] = Settings.Model,
                ["input"] = input
            };

            var url = $"{Settings.BaseUrl.TrimEnd('/')}/api/v1/services/aigc/multimodal-generation/generation";

            var option = new Options
            {
                Headers = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {Settings.ApiKey}",
                    ["Content-Type"] = "application/json"
                }
            };

            var response = await Context.HttpService.PostAsync(url, requestBody, option, cancellationToken);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            // 处理 API 错误
            if (root.TryGetProperty("error", out var errorElement) || root.TryGetProperty("code", out _))
            {
                var msg = root.TryGetProperty("message", out var m) ? m.GetString() : "API 返回错误";
                Context.Snackbar.ShowError(msg ?? "API 返回错误");
                return;
            }

            // 提取音频 URL
            var audioUrl = root
                .GetProperty("output")
                .GetProperty("audio")
                .GetProperty("url")
                .GetString();

            if (string.IsNullOrEmpty(audioUrl))
            {
                Context.Snackbar.ShowWarning(Context.GetTranslation("Plugin_Tts_Qwen3TTS_Audio_Empty"));
                return;
            }

            // 下载音频字节
            var audioBytes = await Context.HttpService.GetAsBytesAsync(audioUrl, cancellationToken);
            if (audioBytes is null || audioBytes.Length == 0)
            {
                Context.Snackbar.ShowWarning(Context.GetTranslation("Plugin_Tts_Qwen3TTS_Audio_Empty"));
                return;
            }

            // 播放音频（SDK 1.x 兼容写法，宿主自动识别音频格式）
            await Context.AudioPlayer.PlayAsync(audioBytes, cancellationToken);
        }
        catch (JsonException)
        {
            Context.Snackbar.ShowError(Context.GetTranslation("Plugin_Tts_Qwen3TTS_Parse_Error"));
        }
        catch (HttpRequestException ex) when (
            Settings.BaseUrl.Contains("maas.aliyuncs.com", StringComparison.OrdinalIgnoreCase) &&
            (ex.StatusCode == System.Net.HttpStatusCode.BadRequest || ex.Message.Contains("Bad Request")))
        {
            // 旧版专属地址已不再提供 TTS 路由，网关返回空 400
            Context.Snackbar.ShowError(Context.GetTranslation("Plugin_Tts_Qwen3TTS_BaseUrl_Legacy"));
        }
        catch (Exception ex)
        {
            Context.Snackbar.ShowError(ex.Message);
        }
    }

    /// <summary>
    /// 根据文本内容自动判断语言类型（中文占比）。也可由 Settings.LanguageType 强制指定。
    /// </summary>
    private string GetLanguageType(string text)
    {
        if (!string.IsNullOrWhiteSpace(Settings.LanguageType) && Settings.LanguageType != "auto")
        {
            return Settings.LanguageType;
        }

        // 中文字符占比判断
        var chineseCount = text.Count(c => c >= 0x4E00 && c <= 0x9FFF);
        return chineseCount > 0 ? "Chinese" : "English";
    }
}
