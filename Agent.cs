using System.Text.Json;

namespace S3ClaudeDemo;

// Runs the agentic loop: ask Claude, run the tools Claude asks for, repeat until Claude is done.
public class Agent
{
    private const int maxRounds = 5;   // safety limit, so we never loop (and pay) forever

    private readonly ClaudeClient claude;
    private readonly ToolBox toolBox;

    // The Agent depends on ClaudeClient AND ToolBox. It gets both from outside.
    public Agent(ClaudeClient claude, ToolBox toolBox)
    {
        this.claude = claude;
        this.toolBox = toolBox;
    }

    public async Task<string> AskAsync(string question)
    {
        // The conversation. It grows in every round.
        var messages = new List<object> { new { role = "user", content = question } };

        for (int round = 1; round <= maxRounds; round++)
        {
            // 1. Send the whole conversation
            var (result, rawJson) = await claude.SendAsync(messages, toolBox.Definitions);
            Console.WriteLine($"[Round {round}] {result.StopReason}, {result.Usage.InputTokens} tokens in, {result.Usage.OutputTokens} out");

            // 2. Collect the text from this round
            string answer = "";
            foreach (ContentBlock block in result.Content)
            {
                if (block.Type == "text")
                    answer += block.Text;
            }

            // 3. If Claude did NOT ask for a tool, return the answer.
            if (result.StopReason != "tool_use")
            {
                return answer;
            }

            // 4. Claude asked for a tool: add Claude's message to the conversation, exactly as it came
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            JsonElement assistantContent = doc.RootElement.GetProperty("content").Clone();
            messages.Add(new { role = "assistant", content = assistantContent });

            // 5. Run each tool that Claude asked for, and collect the results
            var toolResults = new List<object>();
            foreach (ContentBlock block in result.Content)
            {
                if (block.Type != "tool_use") continue;

                Console.WriteLine($"[Tool] {block.Name} {block.Input}");
                try
                {
                    object info = await toolBox.RunAsync(block.Name, block.Input!.Value);
                    toolResults.Add(new { type = "tool_result", tool_use_id = block.Id, content = info });

                }
                catch (Exception ex)
                {
                    // The full error is only for me. Claude gets a short, safe message.
                    Console.WriteLine($"[Tool] ERROR in {block.Name}: {ex.Message}");
                    toolResults.Add(new { type = "tool_result", tool_use_id = block.Id, content = "This data is not available right now.", is_error = true });
                }
            }

            // 6. Send the results back to Claude in the next round
            messages.Add(new { role = "user", content = toolResults });
        }

        return "Sorry, I could not finish the answer within " + maxRounds + " rounds.";
    }
}