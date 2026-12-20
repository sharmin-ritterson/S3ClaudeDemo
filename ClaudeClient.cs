using System.Text;
using System.Text.Json;

namespace S3ClaudeDemo;

// Sends requests to the Claude API and reads the answers.
public class ClaudeClient
{
    // One HttpClient for the whole app
    private static readonly HttpClient http = new HttpClient();

    // Claude's JSON uses names like "stop_reason", C# uses names like StopReason
    private static readonly JsonSerializerOptions options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    // The rules for Claude. They are sent with every request.
    private const string systemPrompt =
         "You answer questions about earthquakes in Washington State and about USGS documents in a small library. " +
        "Use ONLY facts that come from your tools. If no tool gives you the facts, say honestly that you do not have that information. " +
        "Do not use your general knowledge for facts. " +
        "Write plain text for a console window: no Markdown, no ** or # signs. " +
        "Keep every answer to at most 6 sentences.";

    private readonly string apiKey;

    // The key comes IN from outside (from the configuration in Program.cs)
    public ClaudeClient(string apiKey)
    {
        this.apiKey = apiKey;
    }

    // Sends the whole conversation. Returns the answer as C# classes AND as raw JSON text.
    public async Task<(ClaudeResponse Response, string RawJson)> SendAsync(List<object> messages, object[] tools)
    {
        var requestBody = new
        {
            model = "claude-haiku-5-5",
            max_tokens = 1024,
            system = systemPrompt,
            tools = tools,
            messages = messages
        };
        string json = JsonSerializer.Serialize(requestBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", "2026-10-21");
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        string responseText = await response.Content.ReadAsStringAsync();

        ClaudeResponse result = JsonSerializer.Deserialize<ClaudeResponse>(responseText, options)
            ?? throw new InvalidOperationException("Could not read Claude's response.");

        return (result, responseText);
    }
}