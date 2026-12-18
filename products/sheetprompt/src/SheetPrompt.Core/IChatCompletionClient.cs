namespace SheetPrompt.Core;

public interface IChatCompletionClient
{
    Task<string> CompleteAsync(string userPrompt, CancellationToken cancellationToken = default);
}

public sealed class LlmException : Exception
{
    public LlmException(string message, Exception? inner = null) : base(message, inner) { }
}
