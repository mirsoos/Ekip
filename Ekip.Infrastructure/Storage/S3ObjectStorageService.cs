using System.Net;
using System.Text.Json;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Storage;

public sealed class S3ObjectStorageService : IObjectStorageService, IDisposable
{
    private readonly ObjectStorageOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<S3ObjectStorageService> _logger;
    private readonly AmazonS3Client _internalClient;
    private readonly AmazonS3Client _presignClient;
    private readonly bool _publicUseHttp;
    private readonly SemaphoreSlim _bucketInitLock = new(1, 1);
    private volatile bool _bucketsInitialized;

    public S3ObjectStorageService(
        ObjectStorageOptions options,
        TimeProvider timeProvider,
        ILogger<S3ObjectStorageService> logger)
    {
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;

        var credentials = new BasicAWSCredentials(options.AccessKey, options.SecretKey);
        _internalClient = CreateS3Client(credentials, options.ServiceUrl, options.Region, options.ForcePathStyle);

        _presignClient = string.Equals(options.ServiceUrl, options.PublicServiceUrl, StringComparison.OrdinalIgnoreCase)
            ? _internalClient
            : CreateS3Client(credentials, options.PublicServiceUrl, options.Region, options.ForcePathStyle);

        _publicUseHttp = Uri.TryCreate(options.PublicServiceUrl, UriKind.Absolute, out var publicUri)
            && string.Equals(publicUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

        if (!options.AutoCreateBuckets)
            _bucketsInitialized = true;
    }

    public Result ValidateUploadRequest(
        MediaUsageContext usageContext,
        string contentType,
        long fileSizeBytes)
    {
        if (!Enum.IsDefined(usageContext) || !_options.ContextRules.TryGetValue(usageContext, out var rule))
            return MediaErrors.InvalidUsageContext;

        if (string.IsNullOrWhiteSpace(contentType))
            return MediaErrors.InvalidContentType;

        var normalizedContentType = contentType.Trim().ToLowerInvariant();
        if (!rule.AllowedContentTypes.Contains(normalizedContentType))
            return MediaErrors.InvalidContentType;

        if (fileSizeBytes <= 0 || fileSizeBytes > rule.MaxFileSizeBytes)
            return MediaErrors.InvalidFileSize;

        return Result.Success();
    }

    public async Task<PresignedUploadUrlResult> CreatePresignedUploadUrlAsync(
        StorageBucketKind bucket,
        string storageKey,
        string contentType,
        long contentLengthBytes,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketsExistAsync(cancellationToken);

        var normalizedContentType = contentType.Trim().ToLowerInvariant();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAtUtc = utcNow.AddMinutes(_options.PresignedUploadExpiryMinutes);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = ResolveBucketName(bucket),
            Key = storageKey.Trim(),
            Verb = HttpVerb.PUT,
            Expires = expiresAtUtc,
            ContentType = normalizedContentType,
            Protocol = _publicUseHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        var url = await _presignClient.GetPreSignedURLAsync(request);

        var requiredHeaders = new Dictionary<string, string>(1, StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = normalizedContentType
        };

        return new PresignedUploadUrlResult(url, expiresAtUtc, requiredHeaders);
    }

    public async Task<StoredObjectMetadata?> GetObjectMetadataAsync(
        StorageBucketKind bucket,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketsExistAsync(cancellationToken);

        try
        {
            var response = await _internalClient.GetObjectMetadataAsync(
                new GetObjectMetadataRequest
                {
                    BucketName = ResolveBucketName(bucket),
                    Key = storageKey.Trim()
                },
                cancellationToken);

            return new StoredObjectMetadata(
                ContentType: response.Headers.ContentType ?? string.Empty,
                ContentLengthBytes: response.Headers.ContentLength,
                ETag: response.ETag);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<PresignedReadUrlResult> CreatePresignedReadUrlAsync(
        StorageBucketKind bucket,
        string storageKey,
        TimeSpan? expiryOverride = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var expiry = expiryOverride ?? TimeSpan.FromMinutes(_options.PresignedReadExpiryMinutes);
        var expiresAtUtc = utcNow.Add(expiry);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = ResolveBucketName(bucket),
            Key = storageKey.Trim(),
            Verb = HttpVerb.GET,
            Expires = expiresAtUtc,
            Protocol = _publicUseHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        var url = await _presignClient.GetPreSignedURLAsync(request);
        return new PresignedReadUrlResult(url, expiresAtUtc);
    }

    public async Task CopyObjectAsync(
        StorageBucketKind sourceBucket,
        string sourceKey,
        StorageBucketKind destinationBucket,
        string destinationKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketsExistAsync(cancellationToken);

        await _internalClient.CopyObjectAsync(
            new CopyObjectRequest
            {
                SourceBucket = ResolveBucketName(sourceBucket),
                SourceKey = sourceKey.Trim(),
                DestinationBucket = ResolveBucketName(destinationBucket),
                DestinationKey = destinationKey.Trim()
            },
            cancellationToken);
    }

    public async Task<byte[]?> GetObjectBytesAsync(
        StorageBucketKind bucket,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketsExistAsync(cancellationToken);

        try
        {
            using var response = await _internalClient.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = ResolveBucketName(bucket),
                    Key = storageKey.Trim()
                },
                cancellationToken);

            await using var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream, cancellationToken);
            return memoryStream.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public string BuildPublicUrl(string storageKey)
    {
        var cleanKey = storageKey.Trim().TrimStart('/');

        if (!string.IsNullOrWhiteSpace(_options.PublicCdnBaseUrl))
            return $"{_options.PublicCdnBaseUrl}/{cleanKey}";

        var baseUrl = _options.PublicServiceUrl.TrimEnd('/');
        return $"{baseUrl}/{_options.PublicBucketName}/{cleanKey}";
    }

    private string ResolveBucketName(StorageBucketKind bucket) => bucket switch
    {
        StorageBucketKind.Private => _options.PrivateBucketName,
        StorageBucketKind.Public => _options.PublicBucketName,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket), bucket, "Unsupported storage bucket kind.")
    };

    private async Task EnsureBucketsExistAsync(CancellationToken cancellationToken)
    {
        if (_bucketsInitialized)
            return;

        await _bucketInitLock.WaitAsync(cancellationToken);
        try
        {
            if (_bucketsInitialized)
                return;

            await EnsureBucketAsync(_options.PrivateBucketName, applyPublicReadPolicy: false, cancellationToken);
            await EnsureBucketAsync(_options.PublicBucketName, applyPublicReadPolicy: true, cancellationToken);

            _bucketsInitialized = true;
        }
        finally
        {
            _bucketInitLock.Release();
        }
    }

    private async Task EnsureBucketAsync(
        string bucketName,
        bool applyPublicReadPolicy,
        CancellationToken cancellationToken)
    {
        var exists = await AmazonS3Util.DoesS3BucketExistV2Async(_internalClient, bucketName);
        if (!exists)
        {
            _logger.LogInformation("Creating object storage bucket '{BucketName}'.", bucketName);

            await _internalClient.PutBucketAsync(
                new PutBucketRequest
                {
                    BucketName = bucketName,
                    UseClientRegion = true
                },
                cancellationToken);
        }

        if (applyPublicReadPolicy)
        {
            var policy = JsonSerializer.Serialize(new
            {
                Version = "2012-10-17",
                Statement = new[]
                {
                    new
                    {
                        Sid = "PublicReadGetObject",
                        Effect = "Allow",
                        Principal = "*",
                        Action = new[] { "s3:GetObject" },
                        Resource = new[] { $"arn:aws:s3:::{bucketName}/*" }
                    }
                }
            });

            await _internalClient.PutBucketPolicyAsync(
                new PutBucketPolicyRequest
                {
                    BucketName = bucketName,
                    Policy = policy
                },
                cancellationToken);
        }

        if (_options.CorsAllowedOrigins.Count > 0)
        {
            await _internalClient.PutCORSConfigurationAsync(
                new PutCORSConfigurationRequest
                {
                    BucketName = bucketName,
                    Configuration = new CORSConfiguration
                    {
                        Rules =
                        [
                            new CORSRule
                            {
                                AllowedOrigins = [.. _options.CorsAllowedOrigins],
                                AllowedMethods = ["GET", "PUT", "HEAD"],
                                AllowedHeaders = ["*"],
                                ExposeHeaders = ["ETag", "Content-Length", "Content-Type"],
                                MaxAgeSeconds = 600
                            }
                        ]
                    }
                },
                cancellationToken);
        }

    }

    private static AmazonS3Client CreateS3Client(
        AWSCredentials credentials,
        string serviceUrl,
        string region,
        bool forcePathStyle)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = serviceUrl,
            AuthenticationRegion = region,
            ForcePathStyle = forcePathStyle
        };

        return new AmazonS3Client(credentials, config);
    }

    public void Dispose()
    {
        if (!ReferenceEquals(_presignClient, _internalClient))
            _presignClient.Dispose();

        _internalClient.Dispose();
        _bucketInitLock.Dispose();
    }
}