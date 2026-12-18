using SheetPrompt.Core;

namespace SheetPrompt.Tests;

internal sealed class TempWorkspace : IDisposable
{
    public string Root { get; }

    public TempWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "sheetprompt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string PathOf(string name) => Path.Combine(Root, name);

    public string WriteFile(string name, string content)
    {
        var path = PathOf(name);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch { /* 测试清理失败忽略 */ }
    }
}

internal sealed class FakeClient : IChatCompletionClient
{
    private readonly Func<string, int, CancellationToken, Task<string>> _handler;
    private readonly object _lock = new();
    private int _calls;
    private int _active;
    private int _maxActive;

    public FakeClient(Func<string, int, CancellationToken, Task<string>> handler)
    {
        _handler = handler;
    }

    public int Calls
    {
        get { lock (_lock) return _calls; }
    }

    public int MaxActive
    {
        get { lock (_lock) return _maxActive; }
    }

    public async Task<string> CompleteAsync(string userPrompt, CancellationToken cancellationToken = default)
    {
        int call;
        lock (_lock)
        {
            call = ++_calls;
            _active++;
            if (_active > _maxActive) _maxActive = _active;
        }
        try
        {
            await Task.Yield();
            return await _handler(userPrompt, call, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (_lock) _active--;
        }
    }
}
