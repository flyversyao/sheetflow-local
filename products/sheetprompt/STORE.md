# SheetPrompt Local — itch.io 商品页文案（草稿，未发布）

> 状态：商品页文案；**定价已确认（2026-12-19）**：Lite 免费（每次 ≤50 行、并发 1），Pro $19 早鸟 → $29。
> 待办：itch.io 账号下尚未确认/创建 `SheetPrompt Local` 项目页；上架与可见性仍需网页后台操作。

## 英文（itch.io 主文案）

**Title:** SheetPrompt Local

**Tagline:** Batch-process CSV and Excel with your local LLM. Your rows stay on your machine.

**Short description:**
Point SheetPrompt at any OpenAI-compatible endpoint (Ollama, LM Studio, vLLM, llama.cpp, or your own server), write a prompt with {{column}} placeholders, and get a new result column for every row. Preview a few rows first, then run the whole file with progress, retries, and resume.

**Full description:**

### What it does

SheetPrompt Local adds an AI column to your spreadsheet without writing code:

1. Pick a CSV or XLSX file.
2. Write a prompt like `Classify this review as positive or negative: {{review}}`.
3. Choose an OpenAI-compatible endpoint (default: local Ollama at `http://localhost:11434/v1`).
4. Dry-run the prompt first, try 5 rows, then process the whole file.

The output keeps every original column and adds `ai_result` and `ai_error`. Your input file is never overwritten.

### Features

- Works with any OpenAI-compatible `/chat/completions` endpoint (Ollama, LM Studio, vLLM, llama.cpp server, cloud-compatible APIs you configure).
- Column placeholders: `{{column}}`, case-insensitive, clear errors for unknown columns.
- Preview prompt rendering without calling the model; 5-row live preview before the full run.
- Concurrency 1–4, automatic retries, per-row error column so one bad row doesn't stop the file.
- Resume support: interrupt or cancel safely, then continue from the rows already completed.
- CSV and XLSX input/output; atomic output writes; progress bar and cancel button.
- Optional system prompt; API key kept out of logs.
- Offline license keys (no account, no phone-home).

### Requirements

- Windows 10/11 (x64).
- A local or remote OpenAI-compatible chat endpoint. For a fully local setup, install Ollama or LM Studio and pull a model (e.g. `qwen2.5:7b`).
- No .NET runtime installation needed (self-contained build).

### Pricing

- **Lite (free):** up to 50 rows per run, concurrency 1.
- **Pro:** unlimited rows, concurrency, resume — **$19 early bird**, regularly **$29**.
- Offline license file; activation inside the app.

### Privacy

By default SheetPrompt talks only to the endpoint you configure. With a local endpoint (Ollama/LM Studio/vLLM), your data does not leave your machine. If you configure a remote endpoint, rows are sent there by your own choice. No telemetry.

### FAQ

**Do I need a GPU?** No — you only need an OpenAI-compatible endpoint. A small model on CPU works for testing, larger models are faster with a GPU.

**Which models are supported?** Any chat model exposed through `/v1/chat/completions`. Start with `qwen2.5:7b`, `llama3.1:8b`, or whatever your server offers.

**What if the model returns extra text?** Use the system prompt (e.g. "Reply with one word only") and the error/retry columns to spot bad rows. Keep `temperature` at 0 (built in).

**Can it translate or summarize?** Yes — the template is free-form: classification, translation, extraction, rewriting, scoring, etc.

**Is my data uploaded anywhere?** Only to the endpoint you configure. The app itself sends no telemetry.

**Refunds / support:** contact via itch.io message; include the log line and the prompt template.

## 中文（备用）

**标题：** SheetPrompt Local

**一句话：** 用本地 LLM 批量处理 CSV/Excel，数据默认不出本机。

**介绍：**
把表格交给 SheetPrompt，填一句模板（比如「把这条评价分为正面/负面：{{review}}」），每行就会多出一列 AI 结果。支持任意 OpenAI 兼容端点（Ollama、LM Studio、vLLM、llama.cpp 等），先用 5 行试跑预览，再全量处理；原文件只读，输出新增 `ai_result` / `ai_error` 两列。

**功能：** 模板列替换、端点测试、预览提示词、试跑 5 行、可调并发（Lite 固定为 1）、重试、失败行单独标记、断点续跑、CSV/XLSX 输入输出、进度条与取消、离线许可证。

**定价（已确认）：** Lite 免费（每次 ≤50 行、并发 1）；Pro $19 早鸟 / $29（不限行数、并发、续跑）。

**隐私：** 默认只访问你配置的端点；用本地端点时数据不离开本机；无遥测。

**常见问题：** 需要 GPU 吗？不需要，只要有 OpenAI 兼容端点；支持哪些模型？任何 `/v1/chat/completions` 聊天模型；数据上传吗？只发到你配置的端点。
