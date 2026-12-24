# S3ClaudeDemo

A small C# console app that answers questions about recent earthquakes in Washington State, and about USGS documents on earthquakes, volcanoes and landslides.

Claude chooses which tool to use. The C# code decides what is allowed to run, and what Claude may see.

**Video (2.5 minutes):** [I built a small AI agent in C# with Claude and Amazon S3](https://youtu.be/jfkjWDk49fo)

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

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- An AWS account, and the [AWS CLI](https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html) to sign in with `aws login`
- Your own S3 bucket, with PDF files in a folder named `library/` (the setup below shows how)
- A Claude API key from the [Claude Console](https://platform.claude.com). Every question uses tokens, and they are paid by the owner of the key.

## Setup

1. Get the code:

   ```text
   git clone https://github.com/sharmin-ritterson/S3ClaudeDemo.git
   cd S3ClaudeDemo
   ```

2. Sign in to AWS, and create a bucket in your region (for example `us-west-2`). Bucket names must be unique in the whole world, so choose your own:

   ```text
   aws login
   aws s3 mb s3://YOUR-BUCKET-NAME --region YOUR-REGION
   ```

3. Create a file named `appsettings.Local.json` next to `appsettings.json`. Git ignores this file, so your values stay on your computer:

   ```json
   {
     "S3": {
       "Region": "YOUR-REGION",
       "BucketName": "YOUR-BUCKET-NAME",
       "LocalLibraryFolder": "C:\\path\\to\\your\\pdf-folder"
     }
   }
   ```

4. Save your own Claude API key. Run this inside the project folder. .NET stores the key in your user folder, outside the project, so Git never sees it. You do not need Visual Studio for this:

   ```text
   dotnet user-secrets set "Claude:ApiKey" "YOUR-KEY"
   ```

5. Start the app:

   ```text
   dotnet run
   ```

6. The library is empty the first time. Type `upload` to send your PDF files to S3. Then ask a question, or type `exit` to stop.

## Security choices

- **Claude can only read.** It has three tools: get earthquakes, list documents, read a document. The `upload` command can only be typed by the user.
- **Guards in the C# code.** A tool description guides Claude, but the C# code makes the final decision: Washington addresses only, PDF files only, only documents that are in the library list, and at most 8 MB.
- **Least privilege in AWS.** The file `iam-policy-read-only.json` is a policy for an IAM role that can list and read one bucket, but cannot upload, change or delete files. So AWS also says no, even if the C# code has a bug.
- **No secrets in the repo.** The API key is in .NET User Secrets, and personal settings are in a file that Git ignores.
- **A limit on the loop.** Claude gets at most 5 rounds for each question.

## Costs

Two real questions from my tests, with Claude Haiku 5.5 (prices from December 2026):

| Question | Rounds | Tokens in | Tokens out | Cost |
|---|---|---|---|---|
| Earthquakes near an address, and a list of documents | 2 | 4,938 | 680 | less than $0.001 |
| Read one small PDF report (0.3 MB) | 3 | 15,256 | 553 | about $0.002 |

Reading a PDF costs more, because the whole document is sent to Claude as tokens. That is why the app has a size limit.

The S3 storage for a small library costs less than one cent per month.