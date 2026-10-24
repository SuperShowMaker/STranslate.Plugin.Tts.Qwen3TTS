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

需要注册 [阿里云百炼](https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key) 账号并：
1. 开通「通义千问语音合成」模型
2. 创建 API Key（`sk-xxx`）

接口地址默认使用官方公用地址 `https://dashscope.aliyuncs.com`，开箱即用，无需单独获取。

## ⚙️ 配置

| 参数 | 说明 |
|------|------|
| 接口地址 | 默认 `https://dashscope.aliyuncs.com`，通常无需修改；国际站（新加坡）填 `https://dashscope-intl.aliyuncs.com` |
| API Key | 百炼控制台创建的密钥（`sk-xxx`）|
| 模型 | `qwen3-tts-flash`（基础）/ `qwen3-tts-instruct-flash`（支持语气指令）|
| 性别 | 全部 / 男性 / 女性（音色分类筛选）|
| 音色 | 44 个官方音色，按性别+模型联动筛选 |
| 语言 | auto / Chinese / English |
| 语气指令 | 自然语言描述，仅 instruct 模型生效 |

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
