using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TicketingApi.Models;

namespace TicketingApi.Services;

public class TicketAnalysisService : ITicketAnalysisService
{
    private static readonly HashSet<string> AllowedCategories =
        new(StringComparer.OrdinalIgnoreCase) { "Hardware", "Software", "Network", "Account", "Other" };

    private static readonly HashSet<string> AllowedPriorities =
        new(StringComparer.OrdinalIgnoreCase) { "Low", "Medium", "High", "Critical" };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TicketAnalysisService> _logger;

    public TicketAnalysisService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<TicketAnalysisService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<AnalysisResult?> AnalyzeAsync(string title, string description)
    {
        var apiKey = _configuration["LLM_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("LLM_API_KEY is not set. AI analysis is disabled.");
            return null;
        }

        var provider = _configuration["LLM_PROVIDER"] ?? "groq";

        HttpRequestMessage request;
        switch (provider.ToLowerInvariant())
        {
            case "groq":
                request = BuildGroqRequest(apiKey, title, description);
                break;
            case "gemini":
                request = BuildGeminiRequest(apiKey, title, description);
                break;
            default:
                _logger.LogWarning("Unknown LLM_PROVIDER value '{Provider}'. AI analysis is disabled.", provider);
                return null;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var client = _httpClientFactory.CreateClient("LLMClient");

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cts.Token);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("LLM API request timed out after 10 seconds.");
            return null;
        }

        var responseBody = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "LLM API returned non-success status {StatusCode}. Response body: {ResponseBody}",
                (int)response.StatusCode,
                responseBody);
            return null;
        }

        string? contentString;
        try
        {
            contentString = provider.ToLowerInvariant() == "gemini"
                ? ExtractGeminiContent(responseBody)
                : ExtractGroqContent(responseBody);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Failed to parse LLM outer response JSON. Raw body: {ResponseBody}", responseBody);
            return null;
        }

        if (contentString is null)
        {
            _logger.LogWarning("LLM response content string was null. Raw body: {ResponseBody}", responseBody);
            return null;
        }

        AnalysisResultDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<AnalysisResultDto>(contentString, JsonOptions);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Failed to parse LLM inner content JSON. Raw content: {ContentString}", contentString);
            return null;
        }

        if (dto is null)
        {
            _logger.LogWarning("LLM inner content deserialized to null. Raw content: {ContentString}", contentString);
            return null;
        }

        var category = NormalizeCategory(dto.Category);
        var priority = NormalizePriority(dto.Priority);
        var suggestedSolution = dto.SuggestedSolution ?? string.Empty;

        return new AnalysisResult(category, priority, suggestedSolution);
    }

    private static HttpRequestMessage BuildGroqRequest(string apiKey, string title, string description)
    {
        const string systemPrompt =
            "You are an IT support triage assistant. Respond with valid JSON only — no markdown, no commentary. " +
            "The JSON must have exactly three keys: " +
            "\"category\" (one of: Hardware, Software, Network, Account, Other), " +
            "\"priority\" (one of: Low, Medium, High, Critical), " +
            "and \"suggestedSolution\" (a brief plain-text suggestion).";

        var body = new
        {
            model = "llama-3.3-70b-versatile",
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user",   content = $"Title: {title}\n\nDescription: {description}" }
            }
        };

        var json = JsonSerializer.Serialize(body);
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return request;
    }

    private static HttpRequestMessage BuildGeminiRequest(string apiKey, string title, string description)
    {
        const string systemPart =
            "You are an IT support triage assistant. Respond with valid JSON only — no markdown, no commentary. " +
            "The JSON must have exactly three keys: " +
            "\"category\" (one of: Hardware, Software, Network, Account, Other), " +
            "\"priority\" (one of: Low, Medium, High, Critical), " +
            "and \"suggestedSolution\" (a brief plain-text suggestion).";

        var fullPrompt = $"{systemPart}\n\nTitle: {title}\n\nDescription: {description}";

        var body = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = fullPrompt }
                    }
                }
            }
        };

        var json = JsonSerializer.Serialize(body);
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash:generateContent?key={apiKey}";
        return new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private static string? ExtractGroqContent(string responseBody)
    {
        var groq = JsonSerializer.Deserialize<GroqResponse>(responseBody, JsonOptions);
        return groq?.Choices?[0]?.Message?.Content;
    }

    private static string? ExtractGeminiContent(string responseBody)
    {
        var gemini = JsonSerializer.Deserialize<GeminiResponse>(responseBody, JsonOptions);
        return gemini?.Candidates?[0]?.Content?.Parts?[0]?.Text;
    }

    internal static string NormalizeCategory(string? category)
    {
        if (category is not null && AllowedCategories.Contains(category))
        {
            // Return the canonical casing from the set
            return AllowedCategories.TryGetValue(category, out var canonical) ? canonical : category;
        }
        return "Other";
    }

    internal static string NormalizePriority(string? priority)
    {
        if (priority is not null && AllowedPriorities.Contains(priority))
        {
            return AllowedPriorities.TryGetValue(priority, out var canonical) ? canonical : priority;
        }
        return "Medium";
    }

    // ── Internal DTOs ─────────────────────────────────────────────────────────

    private record AnalysisResultDto(
        [property: JsonPropertyName("category")]        string? Category,
        [property: JsonPropertyName("priority")]        string? Priority,
        [property: JsonPropertyName("suggestedSolution")] string? SuggestedSolution);

    private record GroqResponse(
        [property: JsonPropertyName("choices")] List<GroqChoice>? Choices);

    private record GroqChoice(
        [property: JsonPropertyName("message")] GroqMessage? Message);

    private record GroqMessage(
        [property: JsonPropertyName("content")] string? Content);

    private record GeminiResponse(
        [property: JsonPropertyName("candidates")] List<GeminiCandidate>? Candidates);

    private record GeminiCandidate(
        [property: JsonPropertyName("content")] GeminiContent? Content);

    private record GeminiContent(
        [property: JsonPropertyName("parts")] List<GeminiPart>? Parts);

    private record GeminiPart(
        [property: JsonPropertyName("text")] string? Text);
}
