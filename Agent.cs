using System.Text.Json;

namespace S3ClaudeDemo;

// Runs the agentic loop: ask Claude, run the tools Claude asks for, repeat until Claude is done.
public class Agent
{
    private const int maxRounds = 5;   // safety limit, so we never loop (and pay) forever

    private readonly ClaudeClient claude;

    // The Agent depends on ClaudeClient. It gets it from outside.
    public Agent(ClaudeClient claude)
    {
        this.claude = claude;
    }

    public async Task<string> AskAsync(string question)
    {
        // The conversation. It grows in every round.
        var messages = new List<object> { new { role = "user", content = question } };

        for (int round = 1; round <= maxRounds; round++)
        {
            // 1. Send the whole conversation
            var (result, rawJson) = await claude.SendAsync(messages);
            Console.WriteLine($"[Round {round}] {result.StopReason}, {result.Usage.InputTokens} tokens in, {result.Usage.OutputTokens} out");

            // 2. Collect the text from this round
            string answer = "";
            foreach (ContentBlock block in result.Content)
            {
                if (block.Type == "text")
                    answer += block.Text;
            }

            // 3. TODO Sharmin: if Claude did NOT ask for a tool, return the answer
            if (result.StopReason != "tool_use")
            {
                return answer;
            }

            // 4. Claude asked for a tool: add Claude's message to the conversation, exactly as it came
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            JsonElement assistantContent = doc.RootElement.GetProperty("content").Clone();
            messages.Add(new { role = "assistant", content = assistantContent });

            // 5. Run the tools (Block 3) and add their results to the conversation
            var toolResults = new List<object>();
            messages.Add(new { role = "user", content = toolResults });
        }

        return "Sorry, I could not finish the answer within " + maxRounds + " rounds.";
    }
}