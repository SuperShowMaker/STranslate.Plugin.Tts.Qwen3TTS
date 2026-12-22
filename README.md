# STranslate 通义 Qwen-TTS 语音合成插件

基于阿里通义 TTS API 的 STranslate TTS 插件，同时支持 **官方百炼 Qwen3-TTS** 和 **Token Plan 网关（qwen-audio-3.0-tts-plus）**。支持丰富音色、中英双语、自然语言语气指令。

## ✨ 特性

- **双后端支持**：
  - 官方百炼：`qwen3-tts-flash` / `qwen3-tts-instruct-flash`，44 个官方音色
  - Token Plan 网关：`qwen-audio-3.0-tts-plus`，2 个系统音色 + 597 个官方基础音色（共 599 个）
- **自动识别**：接口地址填 `token-plan.../compatible-mode/v1` 时会自动使用 `qwen-audio-3.0-tts-plus`，并自动去掉 `/compatible-mode/v1` 后缀
- **丰富音色**：按模型、性别联动筛选，支持关键字搜索（名称 / ID / 特质 / 场景）
- **语速调节**：0.5 ~ 2.0 倍速（Token Plan qwen-audio 模型）
- **长文本优化**：超过设定字数自动按标点分句，并发合成后拼接为完整 WAV，可配置分句长度与并发数
- **中文名显示**：下拉框直接显示音色中文名（外语音色显示英文名）
- **中英双语**：支持中文、英文及中英混合朗读，自动识别语言
- **语气指令**：instruct 模型与 qwen-audio 模型支持自然语言语气控制
- **首次引导**：未配置时显示配置向导，一键跳转百炼控制台

## 📦 安装

1. 下载最新的 `.spkg` 文件（在 [Releases](https://github.com/sberry007/STranslate.Plugin.Tts.Qwen3TTS/releases) 页面）
2. 在 STranslate 中进入 **设置 → 插件 → 安装插件**
3. 选择下载的 `.spkg` 文件并重启 STranslate

## 前置条件

**方式一：官方百炼**

1. 注册 [阿里云百炼](https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key) 并开通「通义千问语音合成」模型
2. 创建 API Key（`sk-xxx`）

**方式二：Token Plan**

1. 获取 Token Plan API Key（`sk-sp-...`）
2. 使用 `qwen-audio-3.0-tts-plus` 模型，音色 `longanlingxin` / `longanlufeng`

## ⚙️ 配置

| 参数 | 说明 |
|------|------|
| 接口地址 | 官方百炼：`https://dashscope.aliyuncs.com`（国际站 `https://dashscope-intl.aliyuncs.com`）；Token Plan：`https://token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1` |
| API Key | 对应后端的密钥（官方 `sk-xxx`，Token Plan `sk-sp-...`）|
| 模型 | `qwen3-tts-flash`（基础）/ `qwen3-tts-instruct-flash`（支持语气指令）/ `qwen-audio-3.0-tts-plus`（Token Plan）|
| 性别 | 全部 / 男性 / 女性（音色分类筛选）|
| 音色 | 随模型联动：官方 44 个音色；Token Plan 为 2 个系统音色 + 597 个基础音色（按性别筛选） |
| 语言 | auto / Chinese / English |
| 语速 | 0.5 ~ 2.0 倍速，默认 1.0（仅 Token Plan qwen-audio 模型生效）|
| 长文本优化 | 开启/关闭分句并发合成，默认开启 |
| 分句长度 | 80 / 120 / 180 / 250 字，默认 120 |
| 并发数 | 1 ~ 5，默认 3 |
| 语气指令 | 自然语言描述，instruct 模型与 qwen-audio 模型生效 |

## 📖 获取 API Key

在设置界面点击「获取 API Key」链接，或直接打开百炼控制台的 API Key 页面：
`https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key`

页面右上角可切换地域。**每个地域的 API Key 和接入地址相互独立，不能混用**：

| 地域 | API Key 页面 | 接口地址 |
|------|--------------|----------|
| 华北 2（北京） | `https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key` | `https://dashscope.aliyuncs.com` |
| 新加坡 | `https://bailian.console.aliyun.com/ap-southeast-1/model/settings/api-key` | `https://dashscope-intl.aliyuncs.com` |

各地域完整接入信息：[阿里云百炼地域列表](https://help.aliyun.com/zh/model-studio/regions)

### 报错 `Bad Request: BadRequest, Details: {}`

说明请求被接口网关拒绝。先检查「接口地址」：旧版专属地址（`https://llm-xxxx.cn-beijing.maas.aliyuncs.com`）当前返回空 400，改成 `https://dashscope.aliyuncs.com` 即可。

Qwen3-TTS 官方模型文档：[qwen3-tts-flash 模型信息](https://help.aliyun.com/zh/model-studio/qwen3-tts-flash) ｜ [Qwen-TTS API 接口文档](https://help.aliyun.com/zh/model-studio/qwen-tts-api)

## 📄 许可

[MIT](LICENSE)
