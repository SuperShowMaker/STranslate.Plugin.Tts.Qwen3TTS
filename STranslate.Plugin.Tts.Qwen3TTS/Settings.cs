namespace STranslate.Plugin.Tts.Qwen3TTS;

/// <summary>
/// Qwen3-TTS 插件配置模型。
/// 配置通过 <see cref="IPluginContext.LoadSettingStorage{T}"/> 持久化存储。
/// </summary>
public class Settings
{
    /// <summary>
    /// 官方公用接口地址。
    /// </summary>
    public const string DefaultBaseUrl = "https://dashscope.aliyuncs.com";

    /// <summary>
    /// 百炼接口基础地址。默认使用官方公用地址；国际站（新加坡）需改为
    /// https://dashscope-intl.aliyuncs.com。
    /// </summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>
    /// 阿里云百炼 API Key。
    /// </summary>
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// 语音合成模型：
    /// qwen3-tts-flash（基础） / qwen3-tts-instruct-flash（支持自然语言指令）
    /// </summary>
    public string Model { get; set; } = "qwen3-tts-flash";

    /// <summary>
    /// 音色 ID。默认为 Cherry（芊悦），可选 44 个官方音色。
    /// </summary>
    public string Voice { get; set; } = "Cherry";

    /// <summary>
    /// 性别筛选：全部 / 女性 / 男性。用于分组展示音色。
    /// </summary>
    public string GenderFilter { get; set; } = "全部";

    /// <summary>
    /// 语言类型：auto（自动） / Chinese / English
    /// </summary>
    public string LanguageType { get; set; } = "auto";

    /// <summary>
    /// 自然语言指令，仅 qwen3-tts-instruct-flash 生效。
    /// 示例："语速稍快，语气欢快"
    /// </summary>
    public string Instructions { get; set; } = "";

}
