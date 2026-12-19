# SheetPrompt Local

**状态：v0.1.0（Core + CLI + WPF GUI），已打包并在 [GitHub Release v0.1.0](https://github.com/flyversyao/sheetflow-local/releases/tag/v0.1.0) 提供 Windows x64 便携包；itch.io 项目页尚未确认，未上架。**

用本地（或任意 OpenAI 兼容）模型批量处理 CSV/XLSX：按行渲染提示词模板，把结果写到新列。

## GUI（SheetPrompt.Local.exe）

1. 选择输入文件（可拖进窗口），填写提示词模板（`{{列名}}`）。
2. 填 Base URL（默认 `http://localhost:11434/v1`）和模型名；本地端点 API Key 可留空。
3. 「测试连接」确认可达；「预览提示词」只看前几行渲染结果（不调模型）；
   「试跑 5 行」调用模型并在下方表格预览结果（不写最终输出）。
4. 选择输出文件（CSV 分隔符默认逗号，可在「分隔符」里改成 `;` 等）→「开始处理」；底部进度条与「取消」；日志显示行数统计与错误。
5. 「激活许可证…」选择 SheetPrompt 许可证文件。SheetPrompt 使用**独立**的离线许可证（默认保存到 `%APPDATA%\SheetPrompt\license.txt`，也可用 `SHEETPROMPT_LICENSE_FILE` 指定）；SheetFlow 的许可证不能解锁 SheetPrompt。

## 便携包

`scripts/package-sheetprompt.ps1` 生成 `dist/SheetPrompt.Local-0.1.0-win-x64.zip`（约 92 MB，自包含单文件 GUI+CLI）：
解压后直接运行 `SheetPrompt.Local.exe`，或运行 `install.ps1` 安装到 `%LOCALAPPDATA%\Programs\SheetPrompt.Local`（无需管理员），`uninstall.ps1` 卸载。

## CLI 用法

```powershell
# 干跑：只看前几行渲染出的提示词，不调模型、不写文件
SheetPrompt.Cli.exe run --in orders.xlsx --template "把这条评价分类为正面/负面: {{review}}" --dry-run --max-rows 3

# 测试端点
SheetPrompt.Cli.exe test --base-url http://localhost:11434/v1 --model qwen2.5:7b

# 全量运行（输出 = 原列 + ai_result + ai_error）
SheetPrompt.Cli.exe run --in orders.xlsx --out orders-ai.xlsx `
  --template "把这条评价分类为正面/负面: {{review}}" `
  --base-url http://localhost:11434/v1 --model qwen2.5:7b
```

常用参数：`--system "..."`（系统提示）、`--api-key`（或环境变量 `SHEETPROMPT_API_KEY`）、
`--max-rows N`、`--concurrency N`、`--retries N`、`--resume`（断点续跑）、
`--all-text`、`--delim ,`、`--license <文件>`。

## 行为说明

- 模板用 `{{列名}}` 引用当前行的单元格（列名不区分大小写）；引用不存在的列会直接报错。
- Base URL 为 OpenAI 兼容前缀（如 `http://localhost:11434/v1`），自动追加 `/chat/completions`；
  `temperature=0`，非流式。
- 输出文件不覆盖输入；先写临时文件再原子替换。
- 每完成一行就追加到状态文件 `<out>.state.jsonl`；取消/中断后重新运行并加 `--resume`
  可跳过已完成行（输入文件、模板或结果列变化时拒绝续跑）。
- 全部完成后删除状态文件；取消时不会留下半成品输出文件。
- 单行失败会重试（默认 2 次），最终失败写入 `ai_error` 列，其余行继续。

## 许可

- Lite：每次最多处理 50 行，并发固定为 1，不可续跑。
- Pro：解除上述限制。
- **独立密钥**：SheetPrompt 许可证与 SheetFlow 许可证不通用。许可证文件路径
  `%APPDATA%\SheetPrompt\license.txt`（可用 `--license <文件>` 或环境变量 `SHEETPROMPT_LICENSE_FILE` 指定）。
- 签发工具：`products/sheetprompt/tools/SheetPrompt.LicenseGen`
  - `init-keys`：生成新密钥对；私钥默认写到 `%APPDATA%\SheetPrompt\license-private-key.pem`（**请离线备份，勿提交/外传**），公钥嵌入 `PromptLicenseKeys.cs`
  - `issue --email a@b.com --order 12345 --out license.txt`：签发 Pro 许可证
- 已生成并嵌入 SheetPrompt 公钥（私钥仅在本机 `%APPDATA%\SheetPrompt\`，不入库）。

## 测试

- `dotnet test products/sheetprompt/tests/SheetPrompt.Tests`（27 项：模板、HTTP 客户端、运行器、续跑、策略、独立许可存储）
- 已用本地假 OpenAI 兼容端点手工验证 `test`、CSV 3 行运行、xlsx 输入输出、Lite 续跑拒绝。
- GUI 手工冒烟：启动标题 `SheetPrompt Local 0.1.0`、响应正常；解压包与安装/卸载脚本均已验证。
- 许可隔离手工验证：无许可证 / SheetFlow 许可证 → Lite（`--resume` 被拒）；SheetPrompt 许可证 → Pro（`--resume --concurrency 2` 成功）。
