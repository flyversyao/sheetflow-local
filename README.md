# SheetFlow Local

**Windows 本地离线的 CSV/XLSX 批处理工具：把多张订单/结算表按表头对齐合并、按字段拆分，并按订单号等关键列做差异对账。文件不出本机。**

[下载 Lite](#下载) · [Pro 早鸟 29 美元](#免费与付费) · [使用说明](#快速开始)

> 首发只做跨境电商、外贸和小型财务的高频窄场景，不做通用 ETL，也不做“上传后在线转换”。
>
> 当前为 Early Access：可交付功能、已知问题和版本差异以对应 Release 说明为准；未完成功能不会写成已交付。

## 本仓库的其他产品：SheetPrompt Local

同一仓库的 [`products/sheetprompt/`](products/sheetprompt/README.md) 目录还包含 **SheetPrompt Local**：用任意 OpenAI 兼容端点（Ollama、LM Studio、vLLM 等）批量处理 CSV/XLSX 表格——按行渲染 `{{列名}}` 提示词模板，把分类、翻译、抽取或摘要结果写入新列。它使用独立的离线许可证（与 SheetFlow 不通用），Lite 免费每次最多 50 行、并发 1，Pro 为 $19 早鸟 → $29。Windows x64 便携包见同一 [Release v0.1.0](https://github.com/flyversyao/sheetflow-local/releases/tag/v0.1.0)；itch.io 项目页尚在准备中。

## 适合谁

- **跨境电商运营**：合并多平台订单、按站点/日期拆分、核对结算金额。
- **外贸业务/跟单**：合并不同格式的客户订单、按订单号比对发货与收款记录。
- **小型财务/代账**：在本地合并流水、拆分凭证明细、核对差异清单。
- **不适合**：需要云端协作、API 集成、PDF/图片识别，或必须支持 `.xls`/宏/加密文件的人。

## 三条核心工作流

### 1. 合并：列结构不同也能对齐

把多个 CSV/TSV/XLSX 拖入，按**表头名称**而不是列位置映射；缺列、多列、重复表头会先提示。支持 UTF-8、UTF-16、GB18030 等编码检测和人工改选。

**输出**：合并结果 CSV 或 XLSX + 行数/字段映射/失败记录清单。

### 2. 拆分：按字段值批量出文件

选择拆分列（如站点、地区、客户、日期），预览每组行数和文件名；自动清理非法字符、处理重名，不覆盖已有文件。

**输出**：多个子文件 + 拆分清单。适合把一张总表交给不同仓库/同事。

### 3. 对账：按订单号找差异

选择左表、右表和关键列（可多列，如订单号+站点），输出：仅左表、仅右表、字段变化、重复键、解析失败。金额/状态差异会列明，但是否接受由您判断。

**输出**：差异明细 CSV + 汇总报告。**对账仅 Pro 提供，Lite 不含对账。**

## 隐私承诺

- **默认离线**：核心处理在本机完成，不上传订单、客户或结算文件。
- **默认不收集遥测**：不自动发送文件名、路径、表格内容或点击行为。
- **不自动上报崩溃**：当前版本不收集、不上传崩溃报告或遥测数据。
- **拆分可先预览**：dry-run 显示输出分组、文件名与行数，确认后才写文件。
- **原文件不覆盖**：输出写入新目录；失败不会留下“看似成功”的半成品。
- **输出处理报告**：记录输入/输出行数、输出文件数、警告和失败原因。

详细说明见 [隐私政策](docs/隐私政策.md)。

## 下载

| 渠道 | 用途 | 链接 |
|---|---|---|
| GitHub Releases | 版本、SHA-256、更新说明、便携包 | [v0.1.0](https://github.com/flyversyao/sheetflow-local/releases/tag/v0.1.0) |
| itch.io | 购买 Pro、下载构建 | [SheetFlow Local](https://flyversyao.itch.io/sheetflow-local)（上线后可见） |
| 独立落地页 | 功能介绍、教程、FAQ | 暂无，以本 README 与 Release 为准 |

发布包以 Release 页为准；下载后请核对 SHA-256。当前版本未做代码签名，Windows 可能提示“未知发布者”，请确认下载来源与校验值后再运行。

## 免费与付费

| 版本 | 价格 | 边界 |
|---|---|---|
| **Lite** | 免费 | 每次运行 **≤3 个文件、≤5 万行**；支持合并/拆分；**不含对账** |
| **Pro（早鸟）** | **29 美元** | 解锁 Lite 限制、对账、保存/复用规则；GUI 与 CLI 共用同一离线许可证；一年更新 |
| **Pro（验证后）** | **39 美元** | 同上，早鸟结束后启用 |
| **Team（后置）** | **149 美元/5 席位** | Pro 权益、共享规则包、优先支持；有真实团队需求后再上架 |

- 买断制：**当前版本永久可用 + 一年更新**；期满后不强制订阅。
- 早鸟截止时间、名额和 Team 开售时间 **待定**，以购买页为准。
- 退款按 itch.io 政策及适用法律处理；数字商品下载后通常不支持无理由退款。

## 性能：只报测过的

**在参考硬件上测试，数据见 docs/benchmarks.md。** 在基准文件发布前，本项目不引用未测数字，也不承诺“秒开几百 MB”或“无限大文件”。实际速度受文件格式、编码、列数、磁盘和内存影响。

## 已知限制

| 限制 | 说明 |
|---|---|
| 输入支持 | CSV / TSV / `.xlsx` / `.xlsm` / `.xls`（Excel 只读第一个工作表） |
| 输出格式 | CSV 或 XLSX。合并看 `--out` 扩展名；拆分/对账用 `--format csv\|xlsx` |
| XLSX 输出限制 | 内存型写出，20 万行约 31 s / 355 MB；超过 10 万行会提示改用 CSV；超过单表上限自动分工作表 |
| 数字识别 | 保留前导零（`00123` 不变成 `123`）；`--all-text` 可强制全部按文本写入 |
| 不支持宏 | 含宏工作簿只读取单元格值，不保留、不执行宏 |
| 不支持加密/密码文件 | 请先解密或另存；软件不会询问密码 |
| Excel 仅单表 | 每个工作簿只读取第一个工作表；多表请先拆分/另存 |
| 仅 Windows | 首发不提供 macOS/Linux 原生版本，不承诺虚拟机/兼容层体验 |
| 超大文件受硬件限制 | “不限行数”指软件不设上限，不等于任意机器都能处理 |

## 快速开始

1. 从 Release 下载 Windows 构建，解压到非系统目录；不要直接在压缩包内运行。
2. 启动图形界面（`SheetFlow.Local.exe`），选择“合并 / 拆分 / 对账”之一；也可用命令行 `SheetFlow.Cli.exe`。
3. 添加文件，查看日志与警告；拆分先点“预览计划（dry-run）”。
4. 指定**新的输出目录或输出文件**，不会覆盖原文件。
5. 执行后查看日志里的行数、差异统计与输出文件位置。

## 安装与便携版

发布包是 Windows x64 自包含版本（无需另外安装 .NET 运行时）：

- **便携使用**：解压 zip 后直接运行 `SheetFlow.Local.exe`。
- **安装**（无需管理员权限）：
  ```powershell
  powershell -ExecutionPolicy Bypass -File install.ps1
  # 需要桌面快捷方式时加 -DesktopShortcut
  ```
  会安装到 `%LOCALAPPDATA%\Programs\SheetFlow.Local`，创建开始菜单快捷方式，并在“应用和功能”中登记卸载项。
- **卸载**：从 Windows 设置卸载，或运行安装目录里的 `uninstall.ps1`。卸载会保留 `%APPDATA%\SheetFlow` 下的许可证和设置。
- 首次运行可能遇到 Windows SmartScreen 提示（当前未做代码签名）。

## CLI 用法

```powershell
# 合并：按列名对齐，输出格式由扩展名决定
SheetFlow.Cli.exe merge --out merged.csv a.csv b.xlsx

# 拆分：按列分组，先预览再执行
SheetFlow.Cli.exe split --in orders.xlsx --out .\out\by-shop --by shop --dry-run
SheetFlow.Cli.exe split --in orders.xlsx --out .\out\by-shop --by shop --format xlsx

# 对账（Pro）：输出 only_left / only_right / changed / duplicates
SheetFlow.Cli.exe reconcile --left orders.xlsx --right settlement.csv --keys order_id --out .\out\recon

# 规则（Pro）：保存本次参数，下次换文件直接复用
SheetFlow.Cli.exe split --in orders.xlsx --out .\out\by-shop --by shop --save-rule shop-split.json --license license.txt
SheetFlow.Cli.exe split --in orders-2027.xlsx --out .\out\by-shop --rule shop-split.json --license license.txt
```

未激活时为 **Lite** 版（每次最多 3 个文件、5 万行，不含对账）；Pro 许可证用 `--license <文件>` 或环境变量 `SHEETFLOW_LICENSE_FILE` 指定。

## 反馈

- Bug/功能建议：[GitHub Issues](https://github.com/flyversyao/sheetflow-local/issues)；请用合成数据，勿贴真实客户信息、密钥或完整文件。
- 安全问题：不要公开提 Issue；请通过 itch.io 项目页的支持/私信渠道联系（项目上线后可用），说明影响范围和复现条件。
- 购买/退款/下载问题：优先通过 itch.io 订单页或支持渠道处理，并附订单号。

## 许可证

SheetFlow Local 是商业软件。Lite 可免费使用；Pro/Team 按购买页面授权。使用前请阅读 [最终用户许可协议](docs/EULA.md)。GitHub 上的源码、构建脚本和文档不自动构成开源许可；如未来开源，将另行提供 LICENSE。

### 许可证激活（离线验证）

- 购买后会收到一个许可证文件（文本，格式 `SFL1....`），由椭圆曲线签名保护，**无需联网**即可验证。
- 图形界面：右上角「激活许可证…」选择该文件；命令行：`--license <文件>`。
- 许可证默认保存到 `%APPDATA%\SheetFlow\license.txt`，也可用环境变量 `SHEETFLOW_LICENSE_FILE` 指定。
- Pro 解除 Lite 限制（文件数、行数）、开放对账与保存/复用规则；许可证里的 `UpdatesUntil` 表示可获取更新的截止日，不阻止继续使用已安装版本。
- 许可证与邮箱/订单绑定仅用于记录；不要把许可证文件公开分享。

**最后更新：2026-12-19**
