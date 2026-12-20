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

    private readonly string apiKey;

    // The key comes IN from outside (from the configuration in Program.cs)
    public ClaudeClient(string apiKey)
    {
        this.apiKey = apiKey;
    }

    // One question, one answer. No tools, no loop yet.
    public async Task<ClaudeResponse> AskOnceAsync(string question)
    {
        var requestBody = new
        {
            model = "claude-haiku-5-5",
            max_tokens = 1024,
            messages = new[] { new { role = "user", content = question } }
        };
        string json = JsonSerializer.Serialize(requestBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", "2026-10-21");
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        string responseText = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<ClaudeResponse>(responseText, options)
            ?? throw new InvalidOperationException("Could not read Claude's response.");
    }
}