using Microsoft.Extensions.Logging;
using STranslate.Plugin.Tts.Qwen3TTS.View;
using STranslate.Plugin.Tts.Qwen3TTS.ViewModel;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Controls;

namespace STranslate.Plugin.Tts.Qwen3TTS;

/// <summary>
/// 阿里通义 TTS 语音合成插件主入口。
/// 支持官方百炼 DashScope（Qwen3-TTS）与 Token Plan 网关（qwen-audio-3.0-tts-plus），
/// 输出 WAV 音频并播放。
/// </summary>
/// <remarks>
/// 官方百炼：POST {BaseUrl}/api/v1/services/aigc/multimodal-generation/generation
/// Token Plan：POST {BaseUrl}/api/v1/services/audio/tts/SpeechSynthesizer
/// BaseUrl 默认 https://dashscope.aliyuncs.com，国际站为 https://dashscope-intl.aliyuncs.com；
/// Token Plan 可填 https://token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1（自动归一化）。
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
            // Token Plan 地址下自动使用 qwen-audio-3.0-tts-plus，兼容旧配置
            var model = TtsApi.ResolveModel(Settings.BaseUrl, Settings.Model);

            // 构造请求体（根据模型自动选择官方百炼或 Token Plan 网关格式）
            var requestBody = TtsApi.BuildRequestBody(
                model,
                Settings.Voice,
                text,
                Settings.LanguageType,
                Settings.Instructions,
                Settings.Speed);

            var url = TtsApi.BuildEndpointUrl(Settings.BaseUrl, model);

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
            !TtsApi.IsTokenPlanModel(TtsApi.ResolveModel(Settings.BaseUrl, Settings.Model)) &&
            Settings.BaseUrl.Contains("maas.aliyuncs.com", StringComparison.OrdinalIgnoreCase) &&
            (ex.StatusCode == System.Net.HttpStatusCode.BadRequest || ex.Message.Contains("Bad Request")))
        {
            // 旧版专属地址不提供 qwen3-tts 的 TTS 路由，网关返回空 400；
            // Token Plan 的 qwen-audio 模型走 /api/v1/services/audio/tts/SpeechSynthesizer，不受此限制。
            Context.Snackbar.ShowError(Context.GetTranslation("Plugin_Tts_Qwen3TTS_BaseUrl_Legacy"));
        }
        catch (Exception ex)
        {
            Context.Snackbar.ShowError(ex.Message);
        }
    }
}
