using System.Text.RegularExpressions;
using Amazon;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;

using Amazon.S3;
using Amazon.S3.Model;
using Amazon.Runtime;
using Microsoft.Extensions.Configuration;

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
//foreach (string localFile in Directory.GetFiles(folder, "*.pdf"))
//{
//    string key = "library/" + Path.GetFileName(localFile);

//    var request = new PutObjectRequest
//    {
//        BucketName = bucket,
//        Key = key,
//        FilePath = localFile
//    };

//    var response = await s3.PutObjectAsync(request);
//    Console.WriteLine("Uploaded: " + key + " (status " + (int)response.HttpStatusCode + ")");
//}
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