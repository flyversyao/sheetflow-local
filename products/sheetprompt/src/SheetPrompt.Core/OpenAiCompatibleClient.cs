using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SheetPrompt.Core;

/// <summary>OpenAI 兼容的 chat/completions 客户端（Ollama / LM Studio / vLLM / 兼容端点）。</summary>
public sealed class OpenAiCompatibleClient : IChatCompletionClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly string _endpoint;
    private readonly string _model;
    private readonly string? _apiKey;
    private readonly string? _systemPrompt;

    public OpenAiCompatibleClient(HttpClient http, string baseUrl, string model, string? apiKey = null, string? systemPrompt = null)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) throw new ArgumentException("Base URL 不能为空");
        if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("模型名不能为空");
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _model = model.Trim();
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        _systemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt;

        var trimmed = baseUrl.Trim().TrimEnd('/');
        _endpoint = trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : trimmed + "/chat/completions";
    }

    public string Endpoint => _endpoint;

    public async Task<string> CompleteAsync(string userPrompt, CancellationToken cancellationToken = default)
    {
        var messages = new List<object>();
        if (_systemPrompt is not null) messages.Add(new { role = "system", content = _systemPrompt });
        messages.Add(new { role = "user", content = userPrompt });

        var payload = new
        {
            model = _model,
            messages,
            temperature = 0
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, Json), Encoding.UTF8, "application/json")
        };
        if (_apiKey is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new LlmException($"端点返回 {(int)response.StatusCode} {response.ReasonPhrase}: {Shorten(body, 300)}");

        try
        {
            using var doc = JsonDocument.Parse(body);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
            if (string.IsNullOrWhiteSpace(content)) throw new LlmException("模型返回空内容");
            return content.Trim();
        }
        catch (JsonException ex)
        {
            throw new LlmException("端点返回的不是有效 JSON: " + Shorten(body, 200), ex);
        }
        catch (KeyNotFoundException ex)
        {
            throw new LlmException("响应缺少 choices[0].message.content", ex);
        }
        catch (IndexOutOfRangeException ex)
        {
            throw new LlmException("响应缺少 choices[0].message.content", ex);
        }
        catch (InvalidOperationException ex)
        {
            throw new LlmException("响应缺少 choices[0].message.content", ex);
        }
    }

    private static string Shorten(string text, int max)
    {
        var s = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length <= max ? s : s[..max] + "…";
    }
}
