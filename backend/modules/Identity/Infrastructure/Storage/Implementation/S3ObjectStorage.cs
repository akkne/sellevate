using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Sellevate.Identity.Contracts.Storage;
using Sellevate.Identity.Infrastructure.Configuration;

namespace Sellevate.Identity.Infrastructure.Storage.Implementation;

/// <summary>
/// S3-compatible implementation, used against MinIO in every environment today. Registered as a
/// singleton over a configuration snapshot: the underlying client is thread-safe and pools its
/// connections, so a per-request instance would only churn sockets.
///
/// <para>
/// <c>EnsureBucketExistsAsync</c> is idempotent by swallowing exactly the two "already exists" error
/// codes. The initial seed verifies access to every object before completing.
/// </para>
/// </summary>
internal sealed class S3ObjectStorage(IAmazonS3 client, string bucket) : IObjectStorage, IDisposable
{
    public S3ObjectStorage(S3Configuration configuration)
        : this(new AmazonS3Client(
            new BasicAWSCredentials(configuration.AccessKey, configuration.SecretKey),
            BuildClientConfig(configuration)), configuration.Bucket)
    {
    }

    public void Dispose() => client.Dispose();

    private static AmazonS3Config BuildClientConfig(S3Configuration configuration) =>
        new AmazonS3Config
        {
            ServiceURL = configuration.Endpoint,
            ForcePathStyle = configuration.ForcePathStyle,
            AuthenticationRegion = configuration.Region
        };

    public async Task EnsureBucketExistsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await client.PutBucketAsync(new PutBucketRequest
            {
                BucketName = bucket,
                UseClientRegion = true
            }, cancellationToken);
        }
        catch (AmazonS3Exception amazonS3Exception) when (
            amazonS3Exception.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
        }
    }

    public Task CreateAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default)
        => WriteAsync(key, content, contentType, createOnly: true, cancellationToken);

    public Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default)
        => WriteAsync(key, content, contentType, createOnly: false, cancellationToken);

    /// <summary>A conditional PUT keeps a concurrent writer's object even after a successful absence check.</summary>
    private async Task WriteAsync(
        string key, Stream content, string contentType, bool createOnly, CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        };

        if (createOnly)
        {
            request.IfNoneMatch = "*";
        }

        await client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<Stream> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        using var response = await client.GetObjectAsync(bucket, key, cancellationToken);

        var memoryStream = new MemoryStream();
        await response.ResponseStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;
        return memoryStream;
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await client.GetObjectMetadataAsync(bucket, key, cancellationToken);
            if (metadata.ContentLength <= 0)
            {
                throw new InvalidDataException($"Avatar object '{key}' is empty.");
            }

            return true;
        }
        catch (AmazonS3Exception amazonS3Exception) when (amazonS3Exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<string?> TryGetETagAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await client.GetObjectMetadataAsync(bucket, key, cancellationToken);
            return metadata.ETag;
        }
        catch (AmazonS3Exception amazonS3Exception) when (amazonS3Exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        await client.DeleteObjectAsync(bucket, key, cancellationToken);
    }
}
