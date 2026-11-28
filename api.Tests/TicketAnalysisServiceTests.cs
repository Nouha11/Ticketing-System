using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TicketingApi.Services;

namespace TicketingApi.Tests;

// ── Fake HTTP handler ─────────────────────────────────────────────────────────

/// <summary>
/// Configurable <see cref="HttpMessageHandler"/> used in tests to intercept outbound
/// HTTP calls without hitting any real network endpoint.
/// </summary>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage? _response;
    private readonly Exception? _exception;

    public int CallCount { get; private set; }
    public HttpRequestMessage? LastRequest { get; private set; }

    public FakeHttpMessageHandler(HttpResponseMessage response)
    {
        _response = response;
    }

    public FakeHttpMessageHandler(Exception exception)
    {
        _exception = exception;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        LastRequest = request;

        if (_exception is not null)
            throw _exception;

        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_response!);
    }
}

// ── Helper to wire up the service ────────────────────────────────────────────

file static class ServiceFactory
{
    /// <summary>
    /// Builds a <see cref="TicketAnalysisService"/> backed by the given handler and config values.
    /// </summary>
    public static TicketAnalysisService Create(
        HttpMessageHandler handler,
        Dictionary<string, string?> config)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(config)
            .Build();

        var httpClient = new HttpClient(handler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient("LLMClient")).Returns(httpClient);

        return new TicketAnalysisService(
            mockFactory.Object,
            configuration,
            NullLogger<TicketAnalysisService>.Instance);
    }

    public static HttpResponseMessage OkJson(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    public static HttpResponseMessage ErrorResponse(HttpStatusCode code) =>
        new(code)
        {
            Content = new StringContent("error body", Encoding.UTF8, "text/plain")
        };
}

// ── Main test class ───────────────────────────────────────────────────────────

public class TicketAnalysisServiceTests
{
    // ── Requirement 5.3 / Property 7: null / empty / whitespace API key ───────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task NullOrEmptyApiKey_ReturnsNull_AndNoHttpCall(string? apiKey)
    {
        var handler = new FakeHttpMessageHandler(ServiceFactory.OkJson("{}"));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = apiKey,
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "description");

        Assert.Null(result);
        Assert.Equal(0, handler.CallCount);
    }

    // ── Requirement 1.4: Groq endpoint ────────────────────────────────────────

    [Fact]
    public async Task GroqProvider_UsesCorrectEndpoint()
    {
        const string groqJson = """
            {
              "choices": [
                {
                  "message": {
                    "content": "{\"category\":\"Software\",\"priority\":\"High\",\"suggestedSolution\":\"Restart\"}"
                  }
                }
              ]
            }
            """;

        var handler = new FakeHttpMessageHandler(ServiceFactory.OkJson(groqJson));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        await svc.AnalyzeAsync("title", "desc");

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(
            "https://api.groq.com/openai/v1/chat/completions",
            handler.LastRequest!.RequestUri!.ToString());
    }

    // ── Requirement 1.5: Gemini endpoint ──────────────────────────────────────

    [Fact]
    public async Task GeminiProvider_UsesCorrectEndpoint()
    {
        const string geminiJson = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      {
                        "text": "{\"category\":\"Software\",\"priority\":\"High\",\"suggestedSolution\":\"Restart\"}"
                      }
                    ]
                  }
                }
              ]
            }
            """;

        var handler = new FakeHttpMessageHandler(ServiceFactory.OkJson(geminiJson));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "gemini"
        };
        var svc = ServiceFactory.Create(handler, config);

        await svc.AnalyzeAsync("title", "desc");

        Assert.NotNull(handler.LastRequest);
        Assert.Contains(
            "generativelanguage.googleapis.com",
            handler.LastRequest!.RequestUri!.ToString());
    }

    // ── Requirement 2.3 & 2.4: system prompt categories and priorities ────────

    [Fact]
    public async Task SystemPrompt_ContainsAllCategoriesAndPriorities()
    {
        // Capture the request body
        string? capturedBody = null;
        var innerHandler = new FakeHttpMessageHandler(ServiceFactory.OkJson(
            """{"choices":[{"message":{"content":"{\"category\":\"Other\",\"priority\":\"Medium\",\"suggestedSolution\":\"x\"}"}}]}"""));

        // Wrap the handler to capture the body
        var capturingHandler = new CapturingHandler(innerHandler);

        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config).Build();
        var httpClient = new HttpClient(capturingHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient("LLMClient")).Returns(httpClient);
        var svc = new TicketAnalysisService(
            mockFactory.Object, configuration, NullLogger<TicketAnalysisService>.Instance);

        await svc.AnalyzeAsync("test-title", "test-description");

        capturedBody = capturingHandler.LastBody;
        Assert.NotNull(capturedBody);

        foreach (var keyword in new[] { "Hardware", "Software", "Network", "Account", "Other",
                                         "Low", "Medium", "High", "Critical" })
        {
            Assert.Contains(keyword, capturedBody);
        }
    }

    // ── Requirement 5.2: timeout returns null ─────────────────────────────────

    [Fact]
    public async Task Timeout_ReturnsNull()
    {
        var handler = new FakeHttpMessageHandler(new OperationCanceledException());
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "desc");

        Assert.Null(result);
    }

    // ── Requirement 5.1 / Property 6: 4xx responses return null ──────────────

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(429)]
    public async Task Http4xxResponse_ReturnsNull(int statusCode)
    {
        var handler = new FakeHttpMessageHandler(ServiceFactory.ErrorResponse((HttpStatusCode)statusCode));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "desc");

        Assert.Null(result);
    }

    // ── Requirement 5.1 / Property 6: 5xx responses return null ──────────────

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Http5xxResponse_ReturnsNull(int statusCode)
    {
        var handler = new FakeHttpMessageHandler(ServiceFactory.ErrorResponse((HttpStatusCode)statusCode));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "desc");

        Assert.Null(result);
    }

    // ── Requirement 2.6 / Property 3: malformed JSON returns null ────────────

    [Fact]
    public async Task MalformedJsonResponse_ReturnsNull()
    {
        var handler = new FakeHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not json at all", Encoding.UTF8, "text/plain")
        });
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "groq"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "desc");

        Assert.Null(result);
    }

    // ── Unknown provider returns null ─────────────────────────────────────────

    [Fact]
    public async Task UnknownProvider_ReturnsNull()
    {
        var handler = new FakeHttpMessageHandler(ServiceFactory.OkJson("{}"));
        var config = new Dictionary<string, string?>
        {
            ["LLM_API_KEY"] = "test-key",
            ["LLM_PROVIDER"] = "openai"
        };
        var svc = ServiceFactory.Create(handler, config);

        var result = await svc.AnalyzeAsync("title", "desc");

        Assert.Null(result);
        Assert.Equal(0, handler.CallCount);
    }
}

/// <summary>
/// Passes requests through to an inner handler while recording the request body text.
/// </summary>
public sealed class CapturingHandler : HttpMessageHandler
{
    private readonly HttpMessageHandler _inner;
    public string? LastBody { get; private set; }

    public CapturingHandler(HttpMessageHandler inner) => _inner = inner;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is not null)
            LastBody = await request.Content.ReadAsStringAsync(cancellationToken);

        // Invoke the inner handler via reflection since SendAsync is protected
        var method = typeof(HttpMessageHandler)
            .GetMethod("SendAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        return await (Task<HttpResponseMessage>)method.Invoke(_inner, [request, cancellationToken])!;
    }
}

// ── Normalization unit tests ──────────────────────────────────────────────────

public class NormalizationTests
{
    // ── Requirement 2.7 / Property 4: NormalizeCategory ──────────────────────

    [Theory]
    [InlineData("Hardware")]
    [InlineData("Software")]
    [InlineData("Network")]
    [InlineData("Account")]
    [InlineData("Other")]
    public void NormalizeCategory_AllowedValues_ReturnedUnchanged(string category)
    {
        var result = TicketAnalysisService.NormalizeCategory(category);
        Assert.Equal(category, result);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("Random")]
    [InlineData("")]
    [InlineData(null)]
    public void NormalizeCategory_UnknownValue_ReturnsOther(string? category)
    {
        var result = TicketAnalysisService.NormalizeCategory(category);
        Assert.Equal("Other", result);
    }

    // ── Requirement 2.8 / Property 5: NormalizePriority ──────────────────────

    [Theory]
    [InlineData("Low")]
    [InlineData("Medium")]
    [InlineData("High")]
    [InlineData("Critical")]
    public void NormalizePriority_AllowedValues_ReturnedUnchanged(string priority)
    {
        var result = TicketAnalysisService.NormalizePriority(priority);
        Assert.Equal(priority, result);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("Urgent")]
    [InlineData("")]
    [InlineData(null)]
    public void NormalizePriority_UnknownValue_ReturnsMedium(string? priority)
    {
        var result = TicketAnalysisService.NormalizePriority(priority);
        Assert.Equal("Medium", result);
    }
}
