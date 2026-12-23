# S3ClaudeDemo

A small C# console app that answers questions about recent earthquakes in Washington State, and about USGS documents on earthquakes, volcanoes and landslides.

Claude chooses which tool to use. The C# code decides what is allowed to run, and what Claude may see.

- **Earthquakes:** live data from the USGS, for an address in Washington State
- **Documents:** PDF reports stored in a private Amazon S3 bucket
- **AI:** Claude, called through the Anthropic API with tool use (an agentic loop)

## Example

One question, two tools:

```text
Your question (or exit): Were there recent earthquakes near 600 4th Ave, Seattle, WA 98104,
and which documents do you have about volcanoes?
[Round 1] tool_use, 960 tokens in, 92 out
[Tool] get_earthquakes {"address":"600 4th Ave, Seattle, WA 98104"}
[Tool] list_documents {}
[Round 2] end_turn, 3978 tokens in, 588 out

Yes, the USGS data shows 17 earthquakes within 100 km of 600 4th Ave in the last 30 days,
all magnitude 1.5 or higher. [...] For volcanoes, my library has three Mount St. Helens
documents [...]
```

A guard in the C# code refuses an address outside Washington:

```text
[Tool] get_earthquakes {"address":"1221 SW 4th Ave, Portland, OR 97204"}
[Guard] Address is outside Washington: OR
```

- **[Round]** is one call to Claude.
- **[Tool]** is a tool that Claude asked for.
- **[Guard]** is a refusal made by the C# code, not by Claude.