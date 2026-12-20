using Amazon.S3;
using Amazon.S3.Model;

namespace S3ClaudeDemo;

// One document in the library: its name and its exact size in bytes
public class LibraryDocument
{
    public string Name { get; set; } = "";
    public long Bytes { get; set; }
}

// Everything about the S3 library: listing and reading. Only this folder, only reading.
public class S3Library
{
    private const string Prefix = "library/";

    private readonly IAmazonS3 s3;
    private readonly string bucket;

    // Two dependencies, both from outside: the S3 client and the bucket name
    public S3Library(IAmazonS3 s3, string bucket)
    {
        this.s3 = s3;
        this.bucket = bucket;
    }

    // The catalog: names (without "library/") and exact sizes
    public async Task<List<LibraryDocument>> ListAsync()
    {
        var request = new ListObjectsV2Request { BucketName = bucket, Prefix = Prefix };
        ListObjectsV2Response response = await s3.ListObjectsV2Async(request);

        var documents = new List<LibraryDocument>();
        foreach (S3Object obj in response.S3Objects ?? [])
        {
            documents.Add(new LibraryDocument
            {
                Name = obj.Key.Substring(Prefix.Length),
                Bytes = obj.Size ?? 0
            });
        }
        return documents;
    }
}