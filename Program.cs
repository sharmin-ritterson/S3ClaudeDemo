using System.Text.RegularExpressions;
using Amazon;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.Runtime;
using Microsoft.Extensions.Configuration;
using S3ClaudeDemo;

try
{
    var sts = new AmazonSecurityTokenServiceClient(RegionEndpoint.USWest2);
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

IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile("appsettings.Local.json", optional: true)
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

var s3 = new AmazonS3Client(RegionEndpoint.USWest2);
string? bucket = config["S3:BucketName"];
if (string.IsNullOrWhiteSpace(bucket))
{
    Console.WriteLine("No S3 bucket is set.");
    Console.WriteLine("Put S3:BucketName in appsettings.Local.json, or set the S3__BucketName environment variable.");
    return;
}
string? folder = config["S3:LocalLibraryFolder"];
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
Console.Write("Your question: ");
string? question = Console.ReadLine();

if(String.IsNullOrEmpty(question))
{
    Console.Write("No Question. Good bye.");
}

ClaudeResponse answer = await claude.AskOnceAsync(question);

foreach (var item in answer.Content)
{
    if (item.Type == "text")
        Console.WriteLine(item.Text);
}
Console.WriteLine("Stop reason: " + answer.StopReason);
Console.WriteLine("Tokens: " + answer.Usage.InputTokens + " in, " + answer.Usage.OutputTokens + " out");

var listRequest = new ListObjectsV2Request
{
    BucketName = bucket,
    Prefix = "library/"
};

ListObjectsV2Response listResponse;
try
{
    listResponse = await s3.ListObjectsV2Async(listRequest);
}
catch (NoSuchBucketException)
{
    Console.WriteLine("The S3 bucket \"" + bucket + "\" was not found.");
    Console.WriteLine("Check S3:BucketName in appsettings.json, or the S3__BucketName environment variable.");
    return;
}
catch (AmazonS3Exception ex) when (ex.ErrorCode == "AccessDenied")
{
    Console.WriteLine("Access to the S3 bucket \"" + bucket + "\" was denied.");
    Console.WriteLine("The bucket exists, but your AWS user may not list it. Check the bucket name and your permissions.");
    return;
}


Console.WriteLine("Documents in S3:");
foreach (var obj in listResponse.S3Objects ?? [])
{
    double sizeMb = Math.Round((obj.Size ?? 0) / 1024.0 / 1024.0, 1);
    Console.WriteLine("  " + obj.Key + " (" + sizeMb + " MB)");
}


string downloadKey = "library/oso-landslide-older-deposits-ofr2014-1065.pdf";

using var getResponse = await s3.GetObjectAsync(bucket, downloadKey);
using var memory = new MemoryStream();
await getResponse.ResponseStream.CopyToAsync(memory);
byte[] pdfBytes = memory.ToArray();

Console.WriteLine("Downloaded: " + downloadKey + " (" + pdfBytes.Length + " bytes)");
Console.WriteLine("First 5 characters: " + System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));