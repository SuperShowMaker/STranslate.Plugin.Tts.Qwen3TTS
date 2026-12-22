using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace STranslate.Plugin.Tts.Qwen3TTS.ViewModel;

/// <summary>
/// Qwen3-TTS 设置界面的 ViewModel。
/// 音色列表支持「性别」和「模型」两级联动筛选。
/// </summary>
public partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly IPluginContext _context;
    private readonly Settings _settings;
    private readonly IReadOnlyList<VoiceItem> _allVoices;

    /// <summary>
    /// 当前（性别 + 模型）筛选后可选的音色集合。
    /// </summary>
    public ObservableCollection<VoiceItem> Voices { get; } = new();

    /// <summary>
    /// 可选模型列表。
    /// </summary>
    public IReadOnlyList<string> Models { get; } = new[]
    {
        TtsApi.Qwen3TtsFlash,
        TtsApi.Qwen3TtsInstructFlash,
        TtsApi.QwenAudio30TtsPlus
    };

    /// <summary>
    /// 性别筛选选项（全部 -> 男性 -> 女性）。
    /// </summary>
    public IReadOnlyList<string> GenderOptions { get; } = new[] { "全部", "男性", "女性" };

    /// <summary>
    /// 语言类型选项。
    /// </summary>
    public IReadOnlyList<string> LanguageTypes { get; } = new[] { "auto", "Chinese", "English" };

    /// <summary>
    /// 长文本分句长度选项（字数）。
    /// </summary>
    public IReadOnlyList<int> ChunkSizes { get; } = new[] { 80, 120, 180, 250 };

    /// <summary>
    /// 长文本并发数选项。
    /// </summary>
    public IReadOnlyList<int> ConcurrencyOptions { get; } = new[] { 1, 2, 3, 4, 5 };

    public SettingsViewModel(IPluginContext context, Settings settings)
    {
        _context = context;
        _settings = settings;

        // 全部音色（男性+女性，名称/描述与阿里云文档一致）
        _allVoices = BuildVoices();

        // 旧配置可能存了空地址，统一回落到官方公用地址
        BaseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl) ? Settings.DefaultBaseUrl : _settings.BaseUrl;
        ApiKey = _settings.ApiKey;
        // Token Plan 地址下自动切换到 qwen-audio-3.0-tts-plus，旧配置可直接使用
        Model = TtsApi.ResolveModel(BaseUrl, _settings.Model);
        Voice = _settings.Voice;
        GenderFilter = _settings.GenderFilter;
        LanguageType = _settings.LanguageType;
        Instructions = _settings.Instructions;
        Speed = _settings.Speed > 0 ? Math.Clamp(_settings.Speed, 0.5, 2.0) : 1.0;
        EnableChunking = _settings.EnableChunking;
        ChunkSize = ChunkSizes.Contains(_settings.ChunkSize) ? _settings.ChunkSize : 120;
        Concurrency = Math.Clamp(_settings.Concurrency <= 0 ? 3 : _settings.Concurrency, 1, 5);
        _settings.ChunkSize = ChunkSize;
        _settings.Concurrency = Concurrency;
        VoiceSearch = string.Empty;

        // 根据初始条件填充音色列表
        RefreshVoices();

        PropertyChanged += OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BaseUrl):
                _settings.BaseUrl = BaseUrl;
                // 切换到 Token Plan 地址时自动匹配对应模型
                if (TtsApi.IsTokenPlanBaseUrl(BaseUrl) && !TtsApi.IsTokenPlanModel(Model))
                {
                    Model = TtsApi.QwenAudio30TtsPlus;
                }
                OnPropertyChanged(nameof(IsConfigured));
                OnPropertyChanged(nameof(ShowSetup));
                OnPropertyChanged(nameof(BaseUrlError));
                OnPropertyChanged(nameof(SetupVisibility));
                OnPropertyChanged(nameof(SettingsVisibility));
                break;
            case nameof(ApiKey):
                _settings.ApiKey = ApiKey;
                OnPropertyChanged(nameof(IsConfigured));
                OnPropertyChanged(nameof(ShowSetup));
                OnPropertyChanged(nameof(ApiKeyError));
                OnPropertyChanged(nameof(SetupVisibility));
                OnPropertyChanged(nameof(SettingsVisibility));
                break;
            case nameof(Model):
                _settings.Model = Model;
                VoiceSearch = string.Empty;
                RefreshVoices();
                break;
            case nameof(VoiceSearch):
                RefreshVoices(resetSelection: false);
                break;
            case nameof(Voice): _settings.Voice = Voice; OnPropertyChanged(nameof(SelectedVoiceDescription)); break;
            case nameof(GenderFilter):
                _settings.GenderFilter = GenderFilter;
                RefreshVoices();
                break;
            case nameof(LanguageType): _settings.LanguageType = LanguageType; break;
            case nameof(Instructions): _settings.Instructions = Instructions; break;
            case nameof(Speed):
                _settings.Speed = Math.Clamp(Speed, 0.5, 2.0);
                OnPropertyChanged(nameof(SpeedText));
                break;
            case nameof(EnableChunking):
                _settings.EnableChunking = EnableChunking;
                break;
            case nameof(ChunkSize):
                _settings.ChunkSize = ChunkSize;
                break;
            case nameof(Concurrency):
                _settings.Concurrency = Concurrency;
                break;
            default: break;
        }

        _context.SaveSettingStorage<Settings>();
    }

    /// <summary>
    /// 根据「性别筛选」+「模型」联动刷新可选音色。
    /// </summary>
    private void RefreshVoices(bool resetSelection = true)
    {
        var isTokenPlan = TtsApi.IsTokenPlanModel(Model);
        var isInstruct = TtsApi.IsInstructModel(Model);
        var keyword = (VoiceSearch ?? string.Empty).Trim();

        bool MatchesModelAndGender(VoiceItem v)
        {
            if (isTokenPlan != v.TokenPlan) return false;                  // 模型与音色所属后端必须匹配
            if (isInstruct && !v.InstructSupported) return false;          // instruct 仅支持部分音色
            if (GenderFilter != "全部" && v.Gender != GenderFilter) return false; // 性别筛选
            return true;
        }

        bool MatchesKeyword(VoiceItem v)
        {
            if (keyword.Length == 0) return true;
            return v.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || v.Id.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || v.Description.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || v.Gender.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || v.Display.Contains(keyword, StringComparison.OrdinalIgnoreCase);
        }

        Voices.Clear();
        foreach (var v in _allVoices)
        {
            if (!MatchesModelAndGender(v)) continue;
            if (!MatchesKeyword(v)) continue;
            Voices.Add(v);
        }

        // 切换模型/性别时，若当前选中音色不在可用列表中，重置为第一个可用音色；
        // 搜索关键字变化时保留当前选择，避免打字过程中音色被改掉。
        if (resetSelection)
        {
            var available = _allVoices.Where(MatchesModelAndGender).ToList();
            if (string.IsNullOrEmpty(Voice) || !available.Any(x => x.Id == Voice))
            {
                if (available.Count > 0) Voice = available[0].Id;
            }
        }

        OnPropertyChanged(nameof(SelectedVoiceDescription));
        OnPropertyChanged(nameof(VoiceCountText));
    }

    public void Dispose() => PropertyChanged -= OnPropertyChanged;

    /// <summary>
    /// 供 SettingsView 代码后置使用的开关：控制是否把 PasswordBox 的值写入 ApiKey，避免加载时产生循环。
    /// </summary>
    public bool SetApiKeyFromView { get; set; } = true;

    [ObservableProperty] public partial string StatusMessage { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsStatusError { get; set; }

    /// <summary>
    /// 状态消息颜色：错误红色，成功绿色。
    /// </summary>
    public System.Windows.Media.Brush StatusColor => IsStatusError ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.Green;
    partial void OnIsStatusErrorChanged(bool value) => OnPropertyChanged(nameof(StatusColor));

    /// <summary>
    /// 是否已配置（地址和 Key 都填了）。
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// 是否显示首次配置引导卡片（未配置时）。
    /// </summary>
    public bool ShowSetup => !IsConfigured;

    /// <summary>
    /// 引导卡片/设置区 的可见性。
    /// </summary>
    public System.Windows.Visibility SetupVisibility => IsConfigured ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public System.Windows.Visibility SettingsVisibility => IsConfigured ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    // 输入校验错误提示
    public string BaseUrlError => string.IsNullOrWhiteSpace(BaseUrl) ? "请填写接口地址" :
        (!BaseUrl.StartsWith("https://") ? "地址应以 https:// 开头" : string.Empty);
    public string ApiKeyError => string.IsNullOrWhiteSpace(ApiKey) ? "请填写 API Key" : string.Empty;

    /// <summary>
    /// 打开阿里云百炼控制台（API Key 页面）。
    /// </summary>
    [RelayCommand]
    private void OpenBailian()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key",
                UseShellExecute = true
            });
        }
        catch { }
    }

    /// <summary>
    /// 复制接口地址到剪贴板。
    /// </summary>
    [RelayCommand]
    private void CopyAddress()
    {
        if (!string.IsNullOrWhiteSpace(BaseUrl))
        {
            try { System.Windows.Clipboard.SetText(BaseUrl); StatusMessage = "地址已复制"; IsStatusError = false; AutoClearStatus(); }
            catch { }
        }
    }

    /// <summary>
    /// 「开始使用」：保存配置并收起引导卡片。
    /// </summary>
    [RelayCommand]
    private void StartUse()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl) || string.IsNullOrWhiteSpace(ApiKey))
        {
            StatusMessage = "请先填写接口地址和 API Key";
            IsStatusError = true;
            AutoClearStatus();
            return;
        }

        _context.SaveSettingStorage<Settings>();
        OnPropertyChanged(nameof(IsConfigured));
        OnPropertyChanged(nameof(ShowSetup));
        OnPropertyChanged(nameof(SetupVisibility));
        OnPropertyChanged(nameof(SettingsVisibility));
        StatusMessage = "配置完成，已开始使用";
        IsStatusError = false;
        AutoClearStatus();
    }

    /// <summary>
    /// 保存配置（填写/修改后手动保存）。
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        _context.SaveSettingStorage<Settings>();
        OnPropertyChanged(nameof(IsConfigured));
        OnPropertyChanged(nameof(ShowSetup));
        OnPropertyChanged(nameof(SetupVisibility));
        OnPropertyChanged(nameof(SettingsVisibility));
        StatusMessage = "配置已保存";
        IsStatusError = false;
        AutoClearStatus();
    }

    /// <summary>
    /// 测试连接：用当前配置合成一句话并播放，验证接口地址与 Key 是否有效。
    /// </summary>
    [RelayCommand]
    private async Task TestAsync()
    {
        StatusMessage = string.Empty;
        IsStatusError = false;

        if (string.IsNullOrWhiteSpace(BaseUrl) || string.IsNullOrWhiteSpace(ApiKey))
        {
            StatusMessage = "请先填写接口地址和 API Key";
            IsStatusError = true;
            return;
        }

        try
        {
            var body = TtsApi.BuildRequestBody(
                Model,
                Voice,
                "你好，这是一段语音合成测试。",
                "Chinese",
                Instructions,
                Speed);

            var url = TtsApi.BuildEndpointUrl(BaseUrl, Model);
            var option = new Options
            {
                Headers = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {ApiKey}",
                    ["Content-Type"] = "application/json"
                }
            };

            var response = await _context.HttpService.PostAsync(url, body, option, CancellationToken.None);
            using var doc = System.Text.Json.JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("code", out _) || root.TryGetProperty("error", out var err))
            {
                var msg = root.TryGetProperty("message", out var m) ? m.GetString() : "接口返回错误";
                StatusMessage = msg ?? "接口返回错误";
                IsStatusError = true;
                return;
            }

            var audioUrl = root.GetProperty("output").GetProperty("audio").GetProperty("url").GetString();
            if (string.IsNullOrEmpty(audioUrl))
            {
                StatusMessage = "未获取到音频，请检查配置";
                IsStatusError = true;
                return;
            }

            // 下载并播放
            var audioBytes = await _context.HttpService.GetAsBytesAsync(audioUrl, CancellationToken.None);
            if (audioBytes is null || audioBytes.Length == 0)
            {
                StatusMessage = "音频数据为空，请检查配置";
                IsStatusError = true;
                return;
            }

            // 播放音频（SDK 1.x 兼容写法，宿主自动识别音频格式）
            await _context.AudioPlayer.PlayAsync(audioBytes, CancellationToken.None);

            StatusMessage = "测试成功，正在播放合成语音 ✅";
            IsStatusError = false;
        }
        catch (System.Text.Json.JsonException)
        {
            StatusMessage = "解析接口响应失败";
            IsStatusError = true;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            IsStatusError = true;
        }

        AutoClearStatus();
    }

    /// <summary>
    /// 状态消息在几秒后自动清空。
    /// </summary>
    private void AutoClearStatus()
    {
        _ = ClearStatusAfterDelayAsync();
    }

    private async Task ClearStatusAfterDelayAsync()
    {
        await Task.Delay(4000);
        if (StatusMessage.Length > 0)
        {
            StatusMessage = string.Empty;
        }
    }

    [ObservableProperty] public partial string BaseUrl { get; set; }
    [ObservableProperty] public partial string ApiKey { get; set; }
    [ObservableProperty] public partial string Model { get; set; }
    [ObservableProperty] public partial string Voice { get; set; }
    [ObservableProperty] public partial string GenderFilter { get; set; }
    [ObservableProperty] public partial string LanguageType { get; set; }
    [ObservableProperty] public partial string Instructions { get; set; }
    [ObservableProperty] public partial string VoiceSearch { get; set; }
    [ObservableProperty] public partial double Speed { get; set; }
    [ObservableProperty] public partial bool EnableChunking { get; set; }
    [ObservableProperty] public partial int ChunkSize { get; set; }
    [ObservableProperty] public partial int Concurrency { get; set; }

    /// <summary>
    /// 语速显示文本，如 "1.20x"。
    /// </summary>
    public string SpeedText => $"{Speed:0.00}x";

    /// <summary>
    /// 音色数量提示（搜索时显示匹配数量）。
    /// </summary>
    public string VoiceCountText => string.IsNullOrWhiteSpace(VoiceSearch)
        ? $"共 {Voices.Count} 个音色"
        : $"匹配 {Voices.Count} 个音色";

    // 界面文案（实例属性，供 XAML 绑定）
    public string Label_BaseUrl => Labels.BaseUrl;
    public string Label_BaseUrlHint => Labels.BaseUrlHint;
    public string Label_ApiKey => Labels.ApiKey;
    public string Label_ApiKeyDescription => Labels.ApiKeyDescription;
    public string Label_ApiKeyHelp => Labels.ApiKeyHelp;
    public string Label_Model => Labels.Model;
    public string Label_ModelHint => Labels.ModelHint;
    public string Label_Gender => Labels.Gender;
    public string Label_VoiceSearch => Labels.VoiceSearch;
    public string Label_VoiceSearchHint => Labels.VoiceSearchHint;
    public string Label_Speed => Labels.Speed;
    public string Label_SpeedDescription => Labels.SpeedDescription;
    public string Label_Chunking => Labels.Chunking;
    public string Label_ChunkingDescription => Labels.ChunkingDescription;
    public string Label_ChunkSize => Labels.ChunkSize;
    public string Label_ChunkSizeDescription => Labels.ChunkSizeDescription;
    public string Label_Concurrency => Labels.Concurrency;
    public string Label_ConcurrencyDescription => Labels.ConcurrencyDescription;
    public string Label_Voice => Labels.Voice;
    public string Label_LanguageType => Labels.LanguageType;
    public string Label_Instructions => Labels.Instructions;
    public string Label_InstructionsDescription => Labels.InstructionsDescription;
    public string Label_OpenBailian => Labels.OpenBailian;
    public string Label_SetupTitle => Labels.SetupTitle;
    public string Label_SetupStep1 => Labels.SetupStep1;
    public string Label_SetupStep2 => Labels.SetupStep2;
    public string Label_StartUse => Labels.StartUse;
    public string Label_CopyAddress => Labels.CopyAddress;
    public string Label_AdvancedTitle => Labels.AdvancedTitle;
    public string Label_Save => Labels.Save;
    public string Label_Test => Labels.Test;

    /// <summary>
    /// 当前选中音色的描述（含 ID，便于识别）。
    /// </summary>
    public string SelectedVoiceDescription =>
        _allVoices.FirstOrDefault(v => v.Id == Voice) is { } item
            ? $"{item.Id}（{item.Name}）：{item.Description}（{item.Gender}）"
            : string.Empty;

    /// <summary>
    /// 全部音色（男性 + 女性；名称/描述与阿里云文档一致）。
    /// InstructSupported 标记是否被 qwen3-tts-instruct-flash 支持。
    /// </summary>
    private static IReadOnlyList<VoiceItem> BuildVoices()
    {
        var voices = new List<VoiceItem>
        {
            // 女性
            new("Cherry", "芊悦", "阳光积极、亲切自然小姐姐", "女性", true),
            new("Serena", "苏瑶", "温柔小姐姐", "女性", true),
            new("Chelsie", "千雪", "二次元虚拟女友", "女性", true),
            new("Momo", "茉兔", "撒娇搞怪，逗你开心", "女性", true),
            new("Vivian", "十三", "拽拽的、可爱的小暴躁", "女性", true),
            new("Maia", "四月", "知性与温柔的碰撞", "女性", true),
            new("Bella", "萌宝", "喝酒不打醉拳的小萝莉", "女性", true),
            new("Mia", "乖小妹", "温顺如春水，乖巧如初雪", "女性", true),
            new("Bellona", "燕铮莺", "声音洪亮，吐字清晰，人物鲜活，听得人热血沸腾；金戈铁马入梦来，字正腔圆间尽显千面人声的江湖", "女性", true),
            new("Bunny", "萌小姬", "“萌属性”爆棚的小萝莉", "女性", true),
            new("Elias", "墨讲师", "既保持学科严谨性，又通过叙事技巧将复杂知识转化为可消化的认知模块", "女性", true),
            new("Nini", "邻家妹妹", "糯米糍一样又软又黏的嗓音，那一声声拉长了的“哥哥”，甜得能把人的骨头都叫酥了", "女性", true),
            new("Seren", "小婉", "温和舒缓的声线，助你更快地进入睡眠，晚安，好梦", "女性", true),
            new("Stella", "少女阿月", "平时是甜到发腻的迷糊少女音，但在喊出“代表月亮消灭你”时，瞬间充满不容置疑的爱与正义", "女性", true),
            new("Jennifer", "詹妮弗", "品牌级、电影质感般美语女声", "女性", false),
            new("Katerina", "卡捷琳娜", "御姐音色，韵律回味十足", "女性", false),
            new("Sonrisa", "索尼莎", "热情开朗的拉美大姐", "女性", false),
            new("Sohee", "素熙", "温柔开朗，情绪丰富的韩国欧尼", "女性", false),
            new("Jada", "上海-阿珍", "风风火火的沪上阿姐", "女性", false),
            new("Sunny", "四川-晴儿", "甜到你心里的川妹子", "女性", false),
            new("Kiki", "粤语-阿清", "甜美的港妹闺蜜", "女性", false),

            // 男性
            new("Ethan", "晨煦", "标准普通话，带部分北方口音。阳光、温暖、活力、朝气", "男性", true),
            new("Moon", "月白", "率性帅气的月白", "男性", true),
            new("Kai", "凯", "耳朵的一场 SPA", "男性", true),
            new("Nofish", "不吃鱼", "不会翘舌音的设计师", "男性", true),
            new("Mochi", "沙小弥", "聪明伶俐的小大人，童真未泯却早慧如禅", "男性", true),
            new("Vincent", "田叔", "一口独特的沙哑烟嗓，一开口便道尽了千军万马与江湖豪情", "男性", true),
            new("Neil", "阿闻", "平直的基线语调，字正腔圆的咬字发音，这就是最专业的新闻主持人", "男性", true),
            new("Arthur", "徐大爷", "被岁月和旱烟浸泡过的质朴嗓音，不疾不徐地摇开了满村的奇闻异事", "男性", true),
            new("Pip", "顽屁小孩", "调皮捣蛋却充满童真的他来了，这是你记忆中的小新吗", "男性", true),
            new("Ryan", "甜茶", "节奏拉满，戏感炸裂，真实与张力共舞", "男性", false),
            new("Aiden", "艾登", "精通厨艺的美语大男孩", "男性", false),
            new("Bodega", "博德加", "热情的西班牙大叔", "男性", false),
            new("Alek", "阿列克", "一开口，是战斗民族的冷，也是毛呢大衣下的暖", "男性", false),
            new("Dolce", "多尔切", "慵懒的意大利大叔", "男性", false),
            new("Lenn", "莱恩", "理性是底色，叛逆藏在细节里——穿西装也听后朋克的德国青年", "男性", false),
            new("Emilien", "埃米尔安", "浪漫的法国大哥哥", "男性", false),
            new("Andre", "安德雷", "声音磁性，自然舒服、沉稳男生", "男性", false),
            new("Dylan", "北京-晓东", "北京胡同里长大的少年", "男性", false),
            new("Li", "南京-老李", "耐心的瑜伽老师", "男性", false),
            new("Marcus", "陕西-秦川", "面宽话短，心实声沉——老陕的味道", "男性", false),
            new("Roy", "闽南-阿杰", "诙谐直爽、市井活泼的台湾哥仔形象", "男性", false),
            new("Peter", "天津-李彼得", "天津相声，专业捧哏", "男性", false),
            new("Eric", "四川-程川", "一个跳脱市井的四川成都男子", "男性", false),
            new("Rocky", "粤语-阿强", "幽默风趣的阿强，在线陪聊", "男性", false),

            // Token Plan 网关（qwen-audio-3.0-tts-plus）官方系统音色
            new("longanlingxin", "龙安灵心", "知心温暖音", "女性", true, TokenPlan: true),
            new("longanlufeng", "龙安鲁风", "明亮开朗音", "男性", true, TokenPlan: true)
        };

        // qwen-audio-3.0-tts-plus 的 597 个官方基础音色（来自官方音色列表 Excel）
        voices.AddRange(LoadTokenPlanBaseVoices());
        return voices;
    }

    /// <summary>
    /// 从内嵌资源 Data/token-plan-voices.json 加载 qwen-audio-3.0-tts-plus 基础音色。
    /// </summary>
    private static IEnumerable<VoiceItem> LoadTokenPlanBaseVoices()
    {
        var result = new List<VoiceItem>();
        try
        {
            using var stream = typeof(SettingsViewModel).Assembly
                .GetManifestResourceStream("STranslate.Plugin.Tts.Qwen3TTS.Data.token-plan-voices.json");
            if (stream is null) return result;

            using var doc = System.Text.Json.JsonDocument.Parse(stream);
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var id = GetStr(e, "voice");
                if (string.IsNullOrWhiteSpace(id)) continue;

                var name = GetStr(e, "name");
                var trait = GetStr(e, "trait");
                var scene = GetStr(e, "scene");
                var gender = GetStr(e, "gender") switch
                {
                    "女" => "女性",
                    "男" => "男性",
                    _ => "其他"
                };

                result.Add(new VoiceItem(id, name, $"{trait}｜{scene}", gender, true, TokenPlan: true));
            }
        }
        catch
        {
            // 资源缺失或损坏时退回仅系统音色，不影响插件其它功能
        }

        static string GetStr(System.Text.Json.JsonElement e, string key) =>
            e.TryGetProperty(key, out var v) ? v.GetString() ?? string.Empty : string.Empty;

        return result;
    }
}

/// <summary>
/// 设置界面文案（实例属性兜底）。
/// </summary>
public static class Labels
{
    public static string OpenBailian => "获取 API Key";
    public static string ApiKeyHelp => "如何获取 API Key？";
    public static string SetupTitle => "首次使用，两步完成配置";
    public static string SetupStep1 => "① 开通阿里云百炼账号并创建 API Key";
    public static string SetupStep2 => "② 接口地址已填好官方公用地址，一般无需修改";
    public static string StartUse => "开始使用";
    public static string CopyAddress => "复制";
    public static string AdvancedTitle => "高级设置";
    public static string Save => "保存";
    public static string Test => "测试连接";
    public static string BaseUrl => "接口地址";
    public static string BaseUrlHint => "官方百炼用 https://dashscope.aliyuncs.com（国际站 https://dashscope-intl.aliyuncs.com）；Token Plan 用 https://token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1";
    public static string ApiKey => "API Key";
    public static string ApiKeyDescription => "百炼 Key 或 Token Plan Key，格式 sk-xxx";
    public static string Model => "模型";
    public static string ModelHint => "qwen3-tts-instruct-flash 支持语气指令；Token Plan 请选 qwen-audio-3.0-tts-plus";
    public static string Gender => "性别";
    public static string VoiceSearch => "搜索音色";
    public static string VoiceSearchHint => "支持按名称、ID、特质、场景搜索，如：御姐、磁性、深夜电台、龙沫";
    public static string Speed => "语速";
    public static string SpeedDescription => "0.5（慢）～ 2.0（快），默认 1.0；仅 Token Plan qwen-audio 模型生效";
    public static string Chunking => "长文本优化";
    public static string ChunkingDescription => "文本超过分句长度时，按标点拆句并发合成再拼接，显著缩短等待时间";
    public static string ChunkSize => "分句长度（字）";
    public static string ChunkSizeDescription => "每段最大字数，超过即拆分；句子仍会按语义标点切分";
    public static string Concurrency => "并发数";
    public static string ConcurrencyDescription => "同时请求的句数，越大越快但更容易触发限流，建议 3";
    public static string Voice => "音色";
    public static string LanguageType => "语言类型";
    public static string Instructions => "语气指令（instruct 与 qwen-audio 模型生效）";
    public static string InstructionsDescription => "用自然语言描述语气/情感/风格，如：低沉慵懒、像深夜电台主播、语气欢快";
}

/// <summary>
/// 音色条目：ID + 中文名 + 描述 + 性别 + 是否支持 instruct 模型 + 是否属于 Token Plan 网关。
/// </summary>
public record VoiceItem(string Id, string Name, string Description, string Gender, bool InstructSupported, bool TokenPlan = false)
{
    /// <summary>
    /// 使用英文 ID 显示的外语音色集合（其余显示中文名）。
    /// </summary>
    private static readonly HashSet<string> EnglishVoices = new(StringComparer.OrdinalIgnoreCase)
    {
        "Jennifer", "Ryan", "Aiden", "Katerina", "Sonrisa", "Dolce",
        "Sohee", "Lenn", "Emilien", "Andre", "Bodega", "Alek"
    };

    /// <summary>
    /// 下拉显示名称：外语音色显示英文 ID，其余显示中文名。
    /// </summary>
    public string Display => EnglishVoices.Contains(Id) ? Id : Name;

    public override string ToString() => Display;
}
