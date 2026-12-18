using SheetFlow.Core.Tables;
using SheetPrompt.Core;

namespace SheetPrompt.Tests;

public sealed class PromptRunnerTests
{
    private const string Csv5 = "id,review,shop\n1,good,a\n2,bad,b\n3,ugly,c\n4,nice,d\n5,meh,e\n";

    private static List<string[]> ReadAll(string path)
    {
        using var reader = TableFactory.Open(path, ',');
        var rows = new List<string[]> { reader.Header };
        while (reader.TryReadRow(out var row)) rows.Add(row);
        return rows;
    }

    [Fact]
    public async Task Run_writes_results_and_keeps_input_untouched()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var client = new FakeClient((prompt, _, _) => Task.FromResult("R:" + prompt));

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "shop={{shop}} review={{review}}"), client);

        Assert.False(result.Report.HasError);
        Assert.Equal(5, result.RowsIn);
        Assert.Equal(5, result.Succeeded);
        Assert.Equal(0, result.Failed);
        Assert.Equal(5, client.Calls);
        Assert.Equal(Csv5, File.ReadAllText(input));
        Assert.False(File.Exists(output + ".state.jsonl"));

        var rows = ReadAll(output);
        Assert.Equal(new[] { "id", "review", "shop", "ai_result", "ai_error" }, rows[0]);
        Assert.Equal(new[] { "1", "good", "a", "R:shop=a review=good", "" }, rows[1]);
        Assert.Equal(new[] { "5", "meh", "e", "R:shop=e review=meh", "" }, rows[5]);
    }

    [Fact]
    public async Task Dry_run_renders_prompts_without_client()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, Template: "review={{review}}", DryRun: true, MaxRows: 2), null);

        Assert.False(result.Report.HasError);
        Assert.Contains(result.Report.Entries, e => e.Message.Contains("review=good"));
        Assert.Contains(result.Report.Entries, e => e.Message.Contains("review=bad"));
        Assert.DoesNotContain(result.Report.Entries, e => e.Message.Contains("review=ugly"));
    }

    [Fact]
    public async Task Unknown_template_column_is_reported()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var client = new FakeClient((_, _, _) => Task.FromResult("x"));

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, ws.PathOf("out.csv"), "{{missing}}"), client);

        Assert.True(result.Report.HasError);
        Assert.Contains("missing", string.Join(" ", result.Report.Entries.Select(e => e.Message)));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task Output_cannot_equal_input()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var client = new FakeClient((_, _, _) => Task.FromResult("x"));

        var result = await PromptRunner.RunAsync(new PromptRunOptions(input, input, "{{review}}"), client);

        Assert.True(result.Report.HasError);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task Max_rows_limits_calls_and_keeps_remaining_rows_blank()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var client = new FakeClient((prompt, _, _) => Task.FromResult("R:" + prompt));

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", MaxRows: 2), client);

        Assert.False(result.Report.HasError);
        Assert.Equal(2, client.Calls);
        Assert.Equal(3, result.Skipped);
        var rows = ReadAll(output);
        Assert.Equal(6, rows.Count);
        Assert.Equal("R:good", rows[1][3]);
        Assert.Equal("R:bad", rows[2][3]);
        Assert.Equal("", rows[3][3]);
        Assert.Equal("", rows[5][3]);
    }

    [Fact]
    public async Task Failures_are_retried()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var badAttempts = 0;
        var client = new FakeClient((prompt, _, _) =>
        {
            if (prompt == "bad" && Interlocked.Increment(ref badAttempts) == 1)
                return Task.FromException<string>(new LlmException("temporary"));
            return Task.FromResult("ok:" + prompt);
        });

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", MaxRetries: 1), client);

        Assert.False(result.Report.HasError);
        Assert.Equal(0, result.Failed);
        Assert.Equal(5, result.Succeeded);
        Assert.Equal(6, client.Calls);
        Assert.Equal("ok:bad", ReadAll(output)[2][3]);
    }

    [Fact]
    public async Task Row_error_is_recorded_and_run_completes()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var client = new FakeClient((prompt, _, _) =>
            prompt == "bad"
                ? Task.FromException<string>(new LlmException("boom"))
                : Task.FromResult("ok:" + prompt));

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", MaxRetries: 0), client);

        Assert.False(result.Report.HasError);
        Assert.Equal(1, result.Failed);
        Assert.Equal(4, result.Succeeded);
        Assert.Contains(result.Report.Entries, e => e.Message.Contains("1 行失败"));
        var rows = ReadAll(output);
        Assert.Equal("", rows[2][3]);
        Assert.Equal("boom", rows[2][4]);
        Assert.Equal("ok:good", rows[1][3]);
    }

    [Fact]
    public async Task Cancel_leaves_state_and_resume_finishes_without_repeating_done_rows()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var state = output + ".state.jsonl";
        using var cts = new CancellationTokenSource();
        var client = new FakeClient((prompt, _, _) =>
        {
            if (prompt == "bad")
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            }
            return Task.FromResult("R:" + prompt);
        });

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            PromptRunner.RunAsync(new PromptRunOptions(input, output, "{{review}}"), client, cts.Token));

        Assert.False(File.Exists(output));
        Assert.True(File.Exists(state));

        var client2 = new FakeClient((prompt, _, _) => Task.FromResult("S:" + prompt));
        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", Resume: true), client2);

        Assert.False(result.Report.HasError);
        Assert.Equal(4, client2.Calls);
        Assert.Equal(1, result.Resumed);
        Assert.False(File.Exists(state));
        var rows = ReadAll(output);
        Assert.Equal("R:good", rows[1][3]);
        Assert.Equal("S:bad", rows[2][3]);
        Assert.Equal("S:meh", rows[5][3]);
    }

    [Fact]
    public async Task Resume_refuses_when_input_changed()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        using var cts = new CancellationTokenSource();
        var client = new FakeClient((prompt, _, _) =>
        {
            if (prompt == "bad") { cts.Cancel(); throw new OperationCanceledException(cts.Token); }
            return Task.FromResult("R:" + prompt);
        });
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            PromptRunner.RunAsync(new PromptRunOptions(input, output, "{{review}}"), client, cts.Token));

        File.WriteAllText(input, Csv5 + "6,extra,f\n");
        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", Resume: true),
            new FakeClient((_, _, _) => Task.FromResult("S")));

        Assert.True(result.Report.HasError);
        Assert.Contains("输入文件已变化", string.Join(" ", result.Report.Entries.Select(e => e.Message)));
    }

    [Fact]
    public async Task Custom_delimiter_is_used_for_read_and_write()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", "id;review\n1;good\n2;bad\n");
        var output = ws.PathOf("out.csv");
        var client = new FakeClient((prompt, _, _) => Task.FromResult("R:" + prompt));

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", Delimiter: ';'), client);

        Assert.False(result.Report.HasError);
        using var reader = TableFactory.Open(output, ';');
        Assert.Equal(new[] { "id", "review", "ai_result", "ai_error" }, reader.Header);
        Assert.True(reader.TryReadRow(out var row1));
        Assert.Equal(new[] { "1", "good", "R:good", "" }, row1);
    }

    [Fact]
    public async Task Concurrency_is_bounded()
    {
        using var ws = new TempWorkspace();
        var input = ws.WriteFile("orders.csv", Csv5);
        var output = ws.PathOf("out.csv");
        var client = new FakeClient(async (prompt, _, ct) =>
        {
            await Task.Delay(30, ct);
            return "ok:" + prompt;
        });

        var result = await PromptRunner.RunAsync(
            new PromptRunOptions(input, output, "{{review}}", Concurrency: 3), client);

        Assert.False(result.Report.HasError);
        Assert.InRange(client.MaxActive, 2, 3);
        Assert.Equal(5, result.Succeeded);
    }
}
