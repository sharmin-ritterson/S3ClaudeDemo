using System.Text.RegularExpressions;
using Amazon;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.Runtime;
using Microsoft.Extensions.Configuration;
using S3ClaudeDemo;

// Read the settings first, because the AWS sign-in needs the region
IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile("appsettings.Local.json", optional: true)
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

string? regionName = config["S3:Region"];
if (string.IsNullOrWhiteSpace(regionName))
{
    Console.WriteLine("No AWS region is set.");
    Console.WriteLine("Put S3:Region in appsettings.Local.json (for example us-west-2), or set the S3__Region environment variable.");
    return;
}
RegionEndpoint region = RegionEndpoint.GetBySystemName(regionName);

// Start-up check 1: are we signed in to AWS?
try
{
    var sts = new AmazonSecurityTokenServiceClient(region);
    var me = await sts.GetCallerIdentityAsync(new GetCallerIdentityRequest());

    string safeArn = Regex.Replace(me.Arn, @"\d{12}", "************");
    Console.WriteLine("Signed in to AWS as: " + safeArn);
}
catch (AmazonClientException)
{
    Console.WriteLine("Could not sign in to AWS.");
    Console.WriteLine("Please run \"aws login\" in PowerShell first, then start the app again.");
    return;
}

IAmazonS3 s3 = new AmazonS3Client(region);

// Start-up check 2: is a bucket name set?
string? bucket = config["S3:BucketName"];
if (string.IsNullOrWhiteSpace(bucket))
{
    Console.WriteLine("No S3 bucket is set.");
    Console.WriteLine("Put S3:BucketName in appsettings.Local.json, or set the S3__BucketName environment variable.");
    return;
}
var library = new S3Library(s3, bucket);

// Start-up check 3: can we read the library? (friendly messages for the usual problems)
List<LibraryDocument> documents;
try
{
    documents = await library.ListAsync();
}
catch (NoSuchBucketException)
{
    Console.WriteLine("The S3 bucket \"" + bucket + "\" was not found.");
    Console.WriteLine("Check S3:BucketName in appsettings.Local.json, or the S3__BucketName environment variable.");
    return;
}
catch (AmazonS3Exception ex) when (ex.ErrorCode == "AccessDenied")
{
    Console.WriteLine("Access to the S3 bucket \"" + bucket + "\" was denied.");
    Console.WriteLine("The bucket exists, but your AWS user may not list it. Check the bucket name and your permissions.");
    return;
}
Console.WriteLine("S3 library: " + documents.Count + " documents.");
string? folder = config["S3:LocalLibraryFolder"];
// Start-up check 4: is a Claude API key set?
string? claudeKey = config["Claude:ApiKey"];

if (string.IsNullOrWhiteSpace(claudeKey))
{
    Console.WriteLine("No Claude API key is set.");
    Console.WriteLine("Add Claude:ApiKey with Manage User Secrets (secrets.json), or set the Claude__ApiKey environment variable.");
    return;
}
var claude = new ClaudeClient(claudeKey);

Console.WriteLine();

Console.WriteLine("Ask me about earthquakes in Washington, or about the USGS documents in my S3 library.");
Console.WriteLine("Examples:");
Console.WriteLine("  - Have there been earthquakes near 600 4th Ave, Seattle, WA in the last 30 days?");
Console.WriteLine("  - Which documents do you have about Mount St. Helens?");
Console.WriteLine("  - What does the Oso report say about older landslide deposits?");
Console.WriteLine();

var toolBox = new ToolBox(library);
var agent = new Agent(claude, toolBox);

while (true)
{
    Console.WriteLine();
    Console.Write("Your question (or exit): ");
    string? question = Console.ReadLine();

    if (String.IsNullOrWhiteSpace(question) || question.Trim().ToLower() == "exit")
    {
        Console.WriteLine("Goodbye.");
        break;
    }
    if (question.Trim().ToLower() == "upload")
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            Console.WriteLine("The local library folder was not found. Check S3:LocalLibraryFolder in appsettings.Local.json.");
            continue;
        }

        try
        {
            foreach (string file in Directory.GetFiles(folder, "*.pdf"))
            {
                await library.UploadAsync(file);
                Console.WriteLine("Uploaded: " + Path.GetFileName(file));
            }
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "AccessDenied")
        {
            Console.WriteLine("Upload refused: your AWS sign-in may only read this library.");
            continue;
        }

        documents = await library.ListAsync();
        Console.WriteLine("S3 library: " + documents.Count + " documents.");
        continue;
    }

    try
    {
        string reply = await agent.AskAsync(question);
        Console.WriteLine();
        Console.WriteLine(reply);
    }
    catch (HttpRequestException ex)
    {
        string message = (int?)ex.StatusCode switch
        {
            401 => "Claude did not accept the API key. Check Claude:ApiKey in User Secrets, or the Claude__ApiKey environment variable.",
            429 => "Too many requests, or a usage limit was reached. Please wait a minute and try again.",
            529 => "Claude is very busy right now. Please try again in a few minutes.",
            null => "Could not reach Claude. Please check your internet connection.",
            _ => "Claude returned an error (" + (int?)ex.StatusCode + "). Please try again later."
        };
        Console.WriteLine(message);
    }
    catch (TaskCanceledException)
    {
        Console.WriteLine("Claude took too long to answer. Please try again.");
    }
}


