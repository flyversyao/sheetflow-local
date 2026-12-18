using System.IO;
using System.Windows;
using Microsoft.Win32;
using SheetFlow.Core.Licensing;
using SheetFlow.Core.Merge;
using SheetFlow.Core.Models;
using SheetFlow.Core.Reconcile;
using SheetFlow.Core.Rules;
using SheetFlow.Core.Split;
using SheetFlow.Core.Tables;

namespace SheetFlow.Gui;

public partial class MainWindow : Window
{
    private static readonly string[] SupportedExtensions = { ".csv", ".tsv", ".txt", ".xlsx", ".xlsm", ".xls" };
    private LicenseInfo? _license;
    private CancellationTokenSource? _cts;

    public MainWindow()
    {
        InitializeComponent();
        var version = typeof(MainWindow).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion;
        Title = string.IsNullOrEmpty(version) ? "SheetFlow Local" : $"SheetFlow Local {version}";
        _license = LicenseStore.Load();
        UpdateLicenseText();
    }

    private LicenseTier Tier => _license?.Tier ?? LicenseTier.Lite;

    private void UpdateLicenseText()
    {
        LicenseText.Text = "许可：" + LicensePolicy.Describe(_license) +
                           (_license is null ? "（Lite 限制：每次最多 3 个文件、5 万行，不含对账）" : string.Empty);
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
            var info = LicenseStore.Activate(code);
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
        Log($"输入 {report.RowsIn} 行，输出 {report.RowsOut} 行，生成 {report.Outputs.Count} 个文件");
        foreach (var output in report.Outputs) Log("  输出: " + output);
        foreach (var entry in report.Entries) Log($"  [{entry.Level}] {entry.Message}");
        if (report.Entries.Count == 0) Log("  无警告");
    }

    private async Task RunCancelableAsync<T>(string label, Func<CancellationToken, T> work, Action<T> onCompleted)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        WorkProgress.Visibility = Visibility.Visible;
        WorkProgress.IsIndeterminate = true;
        CancelButton.IsEnabled = true;
        StatusText.Text = $"{label}处理中…";
        MainTabs.IsEnabled = false;
        try
        {
            var result = await Task.Run(() => work(token));
            onCompleted(result);
        }
        catch (OperationCanceledException)
        {
            Log($"{label}已取消");
            StatusText.Text = $"{label}已取消";
        }
        catch (Exception ex)
        {
            Log($"错误: {ex.Message}");
            StatusText.Text = $"{label}失败";
        }
        finally
        {
            MainTabs.IsEnabled = true;
            WorkProgress.Visibility = Visibility.Hidden;
            WorkProgress.IsIndeterminate = false;
            CancelButton.IsEnabled = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private Task RunAsync(string label, Func<CancellationToken, OperationReport> action) =>
        RunCancelableAsync(label, action, report =>
        {
            LogReport(report);
            StatusText.Text = report.HasError ? $"{label}失败" : $"{label}完成";
        });

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_cts is { IsCancellationRequested: false })
        {
            StatusText.Text = "正在取消…";
            _cts.Cancel();
        }
    }

    private static long CountRows(IEnumerable<string> files, long limit)
    {
        long total = 0;
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            try
            {
                using var reader = TableFactory.Open(file);
                while (reader.TryReadRow(out _))
                {
                    total++;
                    if (total > limit) return total;
                }
            }
            catch
            {
                // 交给正式流程报告错误
            }
        }
        return total;
    }

    private static string PickTableFile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "表格文件|*.csv;*.tsv;*.xlsx;*.xlsm;*.xls|所有文件|*.*",
            CheckFileExists = true
        };
        return dialog.ShowDialog() == true ? dialog.FileName : string.Empty;
    }

    private static string PickFolder()
    {
        var dialog = new OpenFolderDialog { Multiselect = false };
        return dialog.ShowDialog() == true ? dialog.FolderName : string.Empty;
    }

    // ---------- 合并 ----------

    private void MergeAdd_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "表格文件|*.csv;*.tsv;*.xlsx;*.xlsm;*.xls|所有文件|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog() == true) AddMergeFiles(dialog.FileNames);
    }

    private void AddMergeFiles(IEnumerable<string> files)
    {
        foreach (var f in files)
        {
            if (!SupportedExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)) continue;
            if (!MergeFiles.Items.Contains(f)) MergeFiles.Items.Add(f);
        }
    }

    private void MergeRemove_Click(object sender, RoutedEventArgs e)
    {
        if (MergeFiles.SelectedItem is string selected) MergeFiles.Items.Remove(selected);
    }

    private void MergeClear_Click(object sender, RoutedEventArgs e) => MergeFiles.Items.Clear();

    private void MergeFiles_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void MergeFiles_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddMergeFiles(files);
    }

    private void MergeOutputBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "CSV 文件|*.csv|Excel 工作簿|*.xlsx",
            FileName = "merged.csv",
            DefaultExt = ".csv"
        };
        if (dialog.ShowDialog() == true) MergeOutput.Text = dialog.FileName;
    }

    private async void MergeRun_Click(object sender, RoutedEventArgs e)
    {
        var files = MergeFiles.Items.Cast<string>().ToList();
        if (files.Count == 0) { MessageBox.Show("请先添加要合并的文件", "合并"); return; }
        var output = MergeOutput.Text.Trim();
        if (output.Length == 0) { MessageBox.Show("请选择输出文件", "合并"); return; }

        if (Tier != LicenseTier.Pro)
        {
            if (files.Count > LicensePolicy.LiteMaxFiles)
            {
                MessageBox.Show(LicensePolicy.CheckMerge(Tier, files.Count, 0)!, "Lite 限制");
                return;
            }
            var totalRows = await Task.Run(() => CountRows(files, LicensePolicy.LiteMaxRows));
            var gate = LicensePolicy.CheckMerge(Tier, files.Count, totalRows);
            if (gate is not null) { MessageBox.Show(gate, "Lite 限制"); return; }
        }

        var options = new MergeOptions(output, MergeAddSource.IsChecked == true);
        await RunAsync("合并", ct => CsvMerger.Merge(files, options, ct));
    }

    // ---------- 拆分 ----------

    private void SplitInputBrowse_Click(object sender, RoutedEventArgs e)
    {
        var file = PickTableFile();
        if (file.Length > 0) SplitInput.Text = file;
    }

    private void SplitDirBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dir = PickFolder();
        if (dir.Length > 0) SplitDir.Text = dir;
    }

    private async Task RunSplitAsync(bool dryRun)
    {
        var input = SplitInput.Text.Trim();
        var dir = SplitDir.Text.Trim();
        if (input.Length == 0 || dir.Length == 0) { MessageBox.Show("请填写输入文件和输出目录", "拆分"); return; }

        var by = string.IsNullOrWhiteSpace(SplitBy.Text) ? null : SplitBy.Text.Trim();
        int? maxRows = int.TryParse(SplitMaxRows.Text.Trim(), out var n) && n > 0 ? n : null;
        if (by is null && maxRows is null) { MessageBox.Show("请填写要按哪一列拆分，或每文件最大行数", "拆分"); return; }

        if (Tier != LicenseTier.Pro)
        {
            var totalRows = await Task.Run(() => CountRows(new[] { input }, LicensePolicy.LiteMaxRows));
            var gate = LicensePolicy.CheckSplit(Tier, totalRows);
            if (gate is not null) { MessageBox.Show(gate, "Lite 限制"); return; }
        }

        var ext = SplitFormat.SelectedIndex == 1 ? ".xlsx" : ".csv";
        var options = new SplitOptions(dir, by, maxRows, "{name}_{key}", dryRun, ',', ext);

        await RunCancelableAsync("拆分", ct =>
        {
            var report = CsvSplitter.Split(input, options, ct, out var plan);
            return (report, plan);
        }, result =>
        {
            LogReport(result.report);
            foreach (var item in result.plan) Log($"  计划: {item.FileName} ({item.RowCount} 行)");
            StatusText.Text = result.report.HasError ? "拆分失败" : (dryRun ? "预览完成（未写文件）" : "拆分完成");
        });
    }

    private async void SplitPreview_Click(object sender, RoutedEventArgs e) => await RunSplitAsync(true);

    private async void SplitRun_Click(object sender, RoutedEventArgs e) => await RunSplitAsync(false);

    // ---------- 对账 ----------

    private void ReconLeftBrowse_Click(object sender, RoutedEventArgs e)
    {
        var file = PickTableFile();
        if (file.Length > 0) ReconLeft.Text = file;
    }

    private void ReconRightBrowse_Click(object sender, RoutedEventArgs e)
    {
        var file = PickTableFile();
        if (file.Length > 0) ReconRight.Text = file;
    }

    private void ReconDirBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dir = PickFolder();
        if (dir.Length > 0) ReconDir.Text = dir;
    }

    private async void ReconRun_Click(object sender, RoutedEventArgs e)
    {
        var left = ReconLeft.Text.Trim();
        var right = ReconRight.Text.Trim();
        var dir = ReconDir.Text.Trim();
        if (left.Length == 0 || right.Length == 0 || dir.Length == 0)
        {
            MessageBox.Show("请填写左表、右表和输出目录", "对账");
            return;
        }

        var keys = ReconKeys.Text.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (keys.Count == 0) { MessageBox.Show("请填写关键列，例如 order_id", "对账"); return; }

        var reconcileGate = LicensePolicy.CheckReconcile(Tier);
        if (reconcileGate is not null) { MessageBox.Show(reconcileGate, "Lite 限制"); return; }

        var ext = ReconFormat.SelectedIndex == 1 ? ".xlsx" : ".csv";
        var options = new ReconcileOptions(left, right, keys, dir, ',', ext);

        await RunCancelableAsync("对账", ct =>
        {
            var report = CsvReconciler.Reconcile(options, ct, out var counts);
            return (report, counts);
        }, result =>
        {
            LogReport(result.report);
            var c = result.counts;
            Log($"仅左 {c.OnlyInLeft} | 仅右 {c.OnlyInRight} | 变化 {c.Changed} | 重复键 {c.DuplicateKeys} | 匹配 {c.Matched}");
            StatusText.Text = result.report.HasError ? "对账失败" : "对账完成";
        });
    }

    // ---------- 规则（Pro） ----------

    private OperationRule? PickRule(string kind)
    {
        if (Tier != LicenseTier.Pro) { MessageBox.Show(LicensePolicy.CheckRules(Tier)!, "Lite 限制"); return null; }
        var dialog = new OpenFileDialog
        {
            Filter = "规则文件|*.json|所有文件|*.*",
            Title = $"加载 {kind} 规则"
        };
        if (dialog.ShowDialog() != true) return null;

        var rule = RuleStore.Load(dialog.FileName);
        if (rule is null) { MessageBox.Show("规则文件无效", "加载规则"); return null; }
        if (!string.Equals(rule.Kind, kind, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show($"规则类型不匹配：需要 {kind}，实际 {rule.Kind}", "加载规则");
            return null;
        }
        return rule;
    }

    private string? PickRuleSavePath(string kind)
    {
        if (Tier != LicenseTier.Pro) { MessageBox.Show(LicensePolicy.CheckRules(Tier)!, "Lite 限制"); return null; }
        var dialog = new SaveFileDialog
        {
            Filter = "规则文件|*.json",
            FileName = $"sheetflow-{kind}.json"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private void MergeLoadRule_Click(object sender, RoutedEventArgs e)
    {
        var rule = PickRule("merge");
        if (rule is null) return;
        MergeAddSource.IsChecked = rule.AddSourceColumn;
        Log("已加载合并规则");
    }

    private void MergeSaveRule_Click(object sender, RoutedEventArgs e)
    {
        var path = PickRuleSavePath("merge");
        if (path is null) return;
        RuleStore.Save(path, new OperationRule("merge", AddSourceColumn: MergeAddSource.IsChecked == true));
        Log("规则已保存: " + path);
    }

    private void SplitLoadRule_Click(object sender, RoutedEventArgs e)
    {
        var rule = PickRule("split");
        if (rule is null) return;
        SplitBy.Text = rule.ByColumn ?? string.Empty;
        SplitMaxRows.Text = rule.MaxRowsPerFile?.ToString() ?? string.Empty;
        SplitFormat.SelectedIndex = rule.OutputFormat == "xlsx" ? 1 : 0;
        Log("已加载拆分规则");
    }

    private void SplitSaveRule_Click(object sender, RoutedEventArgs e)
    {
        var path = PickRuleSavePath("split");
        if (path is null) return;
        var by = string.IsNullOrWhiteSpace(SplitBy.Text) ? null : SplitBy.Text.Trim();
        int? maxRows = int.TryParse(SplitMaxRows.Text.Trim(), out var n) && n > 0 ? n : null;
        RuleStore.Save(path, new OperationRule("split", ByColumn: by, MaxRowsPerFile: maxRows,
            NameTemplate: "{name}_{key}", OutputFormat: SplitFormat.SelectedIndex == 1 ? "xlsx" : "csv"));
        Log("规则已保存: " + path);
    }

    private void ReconLoadRule_Click(object sender, RoutedEventArgs e)
    {
        var rule = PickRule("reconcile");
        if (rule is null) return;
        ReconKeys.Text = string.Join(",", rule.KeyColumns ?? Array.Empty<string>());
        ReconFormat.SelectedIndex = rule.OutputFormat == "xlsx" ? 1 : 0;
        Log("已加载对账规则");
    }

    private void ReconSaveRule_Click(object sender, RoutedEventArgs e)
    {
        var path = PickRuleSavePath("reconcile");
        if (path is null) return;
        var keys = ReconKeys.Text.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        RuleStore.Save(path, new OperationRule("reconcile", KeyColumns: keys,
            OutputFormat: ReconFormat.SelectedIndex == 1 ? "xlsx" : "csv"));
        Log("规则已保存: " + path);
    }
}
