using System.Data;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Win32;
using SheetFlow.Core.Licensing;
using SheetFlow.Core.Models;
using SheetFlow.Core.Tables;
using SheetPrompt.Core;

namespace SheetPrompt.Gui;

public partial class MainWindow : Window
{
    private static readonly string[] SupportedExtensions = { ".csv", ".tsv", ".txt", ".xlsx", ".xlsm", ".xls" };
    private static readonly string PreviewTemp = Path.Combine(Path.GetTempPath(), "sheetprompt-preview.csv");
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(180) };
    private LicenseInfo? _license;
    private CancellationTokenSource? _cts;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        var version = typeof(MainWindow).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion;
        Title = string.IsNullOrEmpty(version) ? "SheetPrompt Local" : $"SheetPrompt Local {version}";
        _license = PromptLicenseStore.Load();
        UpdateLicenseText();
    }

    private LicenseTier Tier => _license?.Tier ?? LicenseTier.Lite;

    private void UpdateLicenseText()
    {
        LicenseText.Text = "许可：" + LicensePolicy.Describe(_license) +
                           (Tier == LicenseTier.Lite ? "（Lite：每次最多 50 行、并发 1、不可续跑）" : string.Empty);
    }

    private void ActivateLicense_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "许可证文件|*.txt;*.lic|所有文件|*.*",
            Title = "选择许可证文件"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var code = File.ReadAllText(dialog.FileName);
            var info = PromptLicenseStore.Activate(code);
            if (info is null)
            {
                MessageBox.Show("许可证无效（签名或格式不正确）", "激活");
                return;
            }
            _license = info;
            UpdateLicenseText();
            Log("许可证已激活：" + LicensePolicy.Describe(info));
        }
        catch (Exception ex)
        {
            MessageBox.Show("读取许可证失败：" + ex.Message, "激活");
        }
    }

    private void Log(string message)
    {
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        LogBox.ScrollToEnd();
    }

    private void LogReport(OperationReport report)
    {
        foreach (var entry in report.Entries) Log($"[{entry.Level}] {entry.Message}");
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        TestButton.IsEnabled = !busy;
        DryRunButton.IsEnabled = !busy;
        PreviewButton.IsEnabled = !busy;
        RunButton.IsEnabled = !busy;
        CancelButton.IsEnabled = busy;
        if (!busy)
        {
            Progress.IsIndeterminate = false;
            Progress.Value = 0;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_cts is { IsCancellationRequested: false })
        {
            StatusText.Text = "正在取消…";
            _cts.Cancel();
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (files.Length == 0) return;
        if (!SupportedExtensions.Contains(Path.GetExtension(files[0]).ToLowerInvariant())) return;
        InputBox.Text = files[0];
        if (string.IsNullOrWhiteSpace(OutputBox.Text)) OutputBox.Text = SuggestOutput(files[0]);
    }

    private void InputBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "表格文件|*.csv;*.tsv;*.txt;*.xlsx;*.xlsm;*.xls|所有文件|*.*",
            Title = "选择输入文件"
        };
        if (dialog.ShowDialog() != true) return;
        InputBox.Text = dialog.FileName;
        if (string.IsNullOrWhiteSpace(OutputBox.Text)) OutputBox.Text = SuggestOutput(dialog.FileName);
    }

    private void OutputBrowse_Click(object sender, RoutedEventArgs e)
    {
        var input = InputBox.Text.Trim();
        var defaultName = input.Length > 0 ? Path.GetFileNameWithoutExtension(input) + "-ai.csv" : "output-ai.csv";
        var dialog = new SaveFileDialog
        {
            Filter = "CSV 文件|*.csv|Excel 工作簿|*.xlsx",
            FileName = defaultName,
            Title = "选择输出文件"
        };
        if (dialog.ShowDialog() == true) OutputBox.Text = dialog.FileName;
    }

    private static string SuggestOutput(string input) =>
        Path.Combine(Path.GetDirectoryName(input) ?? ".", Path.GetFileNameWithoutExtension(input) + "-ai.csv");

    private bool TryBuildEndpoint(out string baseUrl, out string model, out string? apiKey)
    {
        baseUrl = BaseUrlBox.Text.Trim();
        model = ModelBox.Text.Trim();
        apiKey = string.IsNullOrWhiteSpace(ApiKeyBox.Password) ? null : ApiKeyBox.Password;
        if (baseUrl.Length == 0)
        {
            MessageBox.Show("请填写 Base URL（例如 http://localhost:11434/v1）", "缺少参数");
            return false;
        }
        if (model.Length == 0)
        {
            MessageBox.Show("请填写模型名（例如 qwen2.5:7b）", "缺少参数");
            return false;
        }
        return true;
    }

    private PromptRunOptions? BuildOptions(bool dryRun, bool preview)
    {
        var input = InputBox.Text.Trim();
        if (input.Length == 0 || !File.Exists(input))
        {
            MessageBox.Show("请选择存在的输入文件", "输入");
            return null;
        }
        var template = TemplateBox.Text;
        if (string.IsNullOrWhiteSpace(template))
        {
            MessageBox.Show("请填写提示词模板（用 {{列名}} 引用列）", "输入");
            return null;
        }
        var output = OutputBox.Text.Trim();
        if (!dryRun && !preview)
        {
            if (output.Length == 0)
            {
                MessageBox.Show("请选择输出文件", "输入");
                return null;
            }
            if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("输出文件不能与输入文件相同", "输入");
                return null;
            }
        }

        var concurrency = int.TryParse(ConcurrencyBox.Text.Trim(), out var c) && c > 0 ? c : 1;
        var retries = int.TryParse(RetriesBox.Text.Trim(), out var r) && r >= 0 ? r : 2;
        var maxRows = int.TryParse(MaxRowsBox.Text.Trim(), out var m) && m > 0 ? m : 0;
        var resume = ResumeCheck.IsChecked == true;
        var delimiterText = DelimiterBox.Text.Trim();
        var delimiter = delimiterText.Length > 0 ? delimiterText[0] : ',';

        if (preview)
        {
            maxRows = 5;
            concurrency = 1;
            resume = false;
            output = PreviewTemp;
        }
        else if (!dryRun)
        {
            var policy = PromptPolicy.Resolve(Tier, maxRows, concurrency, resume);
            if (policy.Error is not null)
            {
                MessageBox.Show(policy.Error, "Lite 限制");
                return null;
            }
            if (policy.Warning is not null) Log("提示：" + policy.Warning);
            maxRows = policy.MaxRows;
            concurrency = policy.Concurrency;
        }

        return new PromptRunOptions(
            input,
            dryRun ? string.Empty : output,
            template,
            string.IsNullOrWhiteSpace(SystemBox.Text) ? null : SystemBox.Text,
            maxRows,
            concurrency,
            retries,
            delimiter,
            AllTextCheck.IsChecked == true,
            resume,
            dryRun);
    }

    private async Task RunAsync(string label, Func<CancellationToken, Task> work)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SetBusy(true);
        try
        {
            await work(token);
        }
        catch (OperationCanceledException)
        {
            Log($"{label}已取消");
            StatusText.Text = "已取消";
        }
        catch (Exception ex)
        {
            Log("错误：" + ex.Message);
            StatusText.Text = $"{label}失败";
        }
        finally
        {
            SetBusy(false);
            _cts.Dispose();
            _cts = null;
        }
    }

    private async void TestConnection_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (!TryBuildEndpoint(out var baseUrl, out var model, out var apiKey)) return;
        await RunAsync("测试连接", async token =>
        {
            Progress.IsIndeterminate = true;
            StatusText.Text = "测试连接中…";
            var client = new OpenAiCompatibleClient(_http, baseUrl, model, apiKey,
                string.IsNullOrWhiteSpace(SystemBox.Text) ? null : SystemBox.Text);
            var sw = Stopwatch.StartNew();
            var reply = await Task.Run(() => client.CompleteAsync("Reply with the single word: OK", token), token);
            sw.Stop();
            Log($"连接成功（{sw.ElapsedMilliseconds} ms）：{reply}");
            StatusText.Text = "连接成功";
        });
    }

    private async void DryRun_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var options = BuildOptions(dryRun: true, preview: false);
        if (options is null) return;
        await RunAsync("预览", async token =>
        {
            Progress.IsIndeterminate = true;
            StatusText.Text = "生成提示词预览…";
            var result = await Task.Run(() => PromptRunner.RunAsync(options, null, token), token);
            LogReport(result.Report);
            StatusText.Text = result.Report.HasError ? "预览失败" : "预览完成";
        });
    }

    private async void PreviewPrompt_Click(object sender, RoutedEventArgs e) => await ExecutePromptAsync(preview: true);

    private async void RunPrompt_Click(object sender, RoutedEventArgs e) => await ExecutePromptAsync(preview: false);

    private async Task ExecutePromptAsync(bool preview)
    {
        if (_busy) return;
        if (!TryBuildEndpoint(out var baseUrl, out var model, out var apiKey)) return;
        var options = BuildOptions(dryRun: false, preview: preview);
        if (options is null) return;

        await RunAsync(preview ? "试跑" : "处理", async token =>
        {
            var client = new OpenAiCompatibleClient(_http, baseUrl, model, apiKey,
                string.IsNullOrWhiteSpace(SystemBox.Text) ? null : SystemBox.Text);
            Progress.IsIndeterminate = true;
            StatusText.Text = preview ? "试跑中…" : "处理中…";
            if (preview && File.Exists(PreviewTemp)) File.Delete(PreviewTemp);

            var result = await Task.Run(() => PromptRunner.RunAsync(options, client, token,
                (done, total) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    Progress.IsIndeterminate = false;
                    Progress.Maximum = Math.Max(1, total);
                    Progress.Value = Math.Min(done, total);
                }))), token);

            LogReport(result.Report);
            if (preview)
            {
                if (!result.Report.HasError)
                {
                    PreviewGrid.ItemsSource = LoadPreview(PreviewTemp, 5, options.Delimiter).DefaultView;
                    StatusText.Text = "试跑完成（仅预览，未写入最终输出）";
                }
                else
                {
                    StatusText.Text = "试跑失败";
                }
                try
                {
                    if (File.Exists(PreviewTemp)) File.Delete(PreviewTemp);
                    if (File.Exists(PreviewTemp + ".state.jsonl")) File.Delete(PreviewTemp + ".state.jsonl");
                }
                catch
                {
                    // 预览临时文件清理失败不影响结果
                }
            }
            else
            {
                Log($"统计: 输入 {result.RowsIn} | 成功 {result.Succeeded} | 失败 {result.Failed} | 续跑跳过 {result.Resumed} | 超限保留 {result.Skipped}");
                if (!result.Report.HasError) Log("输出文件: " + options.OutputPath);
                StatusText.Text = result.Report.HasError ? "处理失败" : "处理完成";
            }
        });
    }

    private static DataTable LoadPreview(string path, int maxRows, char delimiter)
    {
        var table = new DataTable();
        using var reader = TableFactory.Open(path, delimiter);
        for (var i = 0; i < reader.Header.Length; i++)
        {
            var name = string.IsNullOrWhiteSpace(reader.Header[i]) ? "col" + (i + 1) : reader.Header[i];
            var unique = name;
            var k = 2;
            while (table.Columns.Contains(unique)) unique = $"{name}_{k++}";
            table.Columns.Add(unique);
        }
        var n = 0;
        while (n < maxRows && reader.TryReadRow(out var row))
        {
            var values = new object[table.Columns.Count];
            for (var i = 0; i < values.Length; i++) values[i] = i < row.Length ? row[i] : string.Empty;
            table.Rows.Add(values);
            n++;
        }
        return table;
    }
}
