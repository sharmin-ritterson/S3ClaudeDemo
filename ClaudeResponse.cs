// These classes match the shape of the JSON that Claude sends back.
// We only include the fields we care about. The rest are ignored.

namespace S3ClaudeDemo
{
    public class ClaudeResponse
    {
        public string Id { get; set; } = "";
        public string Model { get; set; } = "";
        public List<ContentBlock> Content { get; set; } = new();
        public string? StopReason { get; set; }
        public Usage Usage { get; set; } = new();
    }

    public class ContentBlock
    {
        public string Type { get; set; } = "";
        public string? Text { get; set; }

        // Only used when Type == "tool_use"
        public string? Id { get; set; }                       // ID of this tool request
        public string? Name { get; set; }                     // which tool Claude wants
        public System.Text.Json.JsonElement? Input { get; set; } // the arguments, e.g. { "city": "Seattle" }
    }

    public class Usage
    {
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
    }

}