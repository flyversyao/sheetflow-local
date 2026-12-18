using System.Net;
using System.Text;
using SheetPrompt.Core;

namespace SheetPrompt.Tests;

public sealed class OpenAiCompatibleClientTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, string, HttpResponseMessage> respond) => _respond = respond;

        public HttpMethod? Method { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return _respond(request, Body ?? string.Empty);
        }
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private const string OkJson = "{\"choices\":[{\"message\":{\"content\":\"  positive \\n\"}}]}";

    [Fact]
    public async Task Posts_to_chat_completions_and_parses_content()
    {
        var handler = new StubHandler((_, _) => Json(OkJson));
        using var http = new HttpClient(handler);
        var client = new OpenAiCompatibleClient(http, "http://localhost:11434/v1/", "qwen2.5:7b", "sk-test", "be brief");

        var reply = await client.CompleteAsync("is this good?");

        Assert.Equal("positive", reply);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("http://localhost:11434/v1/chat/completions", handler.RequestUri!.ToString());
        Assert.Equal("Bearer sk-test", handler.Authorization);
        Assert.Contains("\"model\":\"qwen2.5:7b\"", handler.Body);
        Assert.Contains("\"temperature\":0", handler.Body);
        Assert.Contains("be brief", handler.Body);
        Assert.Contains("is this good?", handler.Body);
    }

    [Fact]
    public void Endpoint_is_not_duplicated_when_base_already_has_chat_completions()
    {
        using var http = new HttpClient(new StubHandler((_, _) => Json(OkJson)));
        var client = new OpenAiCompatibleClient(http, "http://localhost:8000/v1/chat/completions", "m");
        Assert.Equal("http://localhost:8000/v1/chat/completions", client.Endpoint);
    }

    [Fact]
    public async Task Non_success_status_throws_llm_exception_with_body()
    {
        var handler = new StubHandler((_, _) => Json("{\"error\":\"bad key\"}", HttpStatusCode.Unauthorized));
        using var http = new HttpClient(handler);
        var client = new OpenAiCompatibleClient(http, "http://localhost:11434/v1", "m", "sk-secret");

        var ex = await Assert.ThrowsAsync<LlmException>(() => client.CompleteAsync("hi"));

        Assert.Contains("401", ex.Message);
        Assert.Contains("bad key", ex.Message);
        Assert.DoesNotContain("sk-secret", ex.Message);
    }

    [Fact]
    public async Task Invalid_json_and_missing_choices_throw_llm_exception()
    {
        using (var http = new HttpClient(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
               { Content = new StringContent("not json", Encoding.UTF8, "text/plain") })))
        {
            var client = new OpenAiCompatibleClient(http, "http://localhost:11434/v1", "m");
            var ex = await Assert.ThrowsAsync<LlmException>(() => client.CompleteAsync("hi"));
            Assert.Contains("JSON", ex.Message);
        }

        using (var http = new HttpClient(new StubHandler((_, _) => Json("{\"foo\":1}"))))
        {
            var client = new OpenAiCompatibleClient(http, "http://localhost:11434/v1", "m");
            var ex = await Assert.ThrowsAsync<LlmException>(() => client.CompleteAsync("hi"));
            Assert.Contains("choices", ex.Message);
        }
    }
}
