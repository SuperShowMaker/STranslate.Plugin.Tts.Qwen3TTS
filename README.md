# STranslate 通义千问 Qwen3-TTS 语音合成插件

基于 [阿里云百炼 Qwen3-TTS](https://help.aliyun.com/zh/model-studio/qwen3-tts-flash) 语音合成 API 的 STranslate TTS 插件。支持丰富音色（44 个官方音色）、中英双语、自然语言语气指令。

## ✨ 特性

- **丰富音色**：内置 44 个官方音色（中文/英文/方言），按性别分类筛选
- **中文名显示**：下拉框直接显示音色中文名（外语音色显示英文名）
- **中英双语**：支持中文、英文及中英混合朗读，自动识别语言
- **语气指令**：选用 `qwen3-tts-instruct-flash` 模型后，可用自然语言控制语速/情感/音色特点（如"魅惑软媚、慵懒撒娇"）
- **首次引导**：未配置时显示配置向导，一键跳转百炼控制台

## 📦 安装

1. 下载最新的 `.spkg` 文件（在 [Releases](https://github.com/SuperShowMaker/STranslate.Plugin.Tts.Qwen3TTS/releases) 页面）
2. 在 STranslate 中进入 **设置 → 插件 → 安装插件**
3. 选择下载的 `.spkg` 文件并重启 STranslate

## 前置条件

需要注册 [阿里云百炼](https://bailian.console.aliyun.com/cn-beijing?tab=api#/api) 账号并：
1. 开通「通义千问语音合成」模型
2. 创建 API Key（`sk-xxx`）
3. 获取你的**专属接口地址**（每个账号不同，形如 `https://llm-xxxx.cn-beijing.maas.aliyuncs.com`，**不要带 `/api` 或 `/apps` 后缀**）

## ⚙️ 配置

| 参数 | 说明 |
|------|------|
| 接口地址 | 你的百炼专属地址（`https://llm-xxxx.cn-beijing.maas.aliyuncs.com`）|
| API Key | 百炼控制台创建的密钥（`sk-xxx`）|
| 模型 | `qwen3-tts-flash`（基础）/ `qwen3-tts-instruct-flash`（支持语气指令）|
| 性别 | 全部 / 男性 / 女性（音色分类筛选）|
| 音色 | 44 个官方音色，按性别+模型联动筛选 |
| 语言 | auto / Chinese / English |
| 语气指令 | 自然语言描述，仅 instruct 模型生效 |

## 📖 获取 API Key 与接口地址

点击设置界面中的「获取接口地址与 API Key」链接，或在百炼控制台查看：
`https://bailian.console.aliyun.com/cn-beijing?tab=api#/api`

Qwen3-TTS 官方模型文档：[qwen3-tts-flash 模型信息](https://help.aliyun.com/zh/model-studio/qwen3-tts-flash) ｜ [Qwen-TTS API 接口文档](https://help.aliyun.com/zh/model-studio/qwen-tts-api)

## 🛠 开发

```bash
dotnet restore
dotnet build -c Release
```

## 📄 许可

[MIT](LICENSE)
