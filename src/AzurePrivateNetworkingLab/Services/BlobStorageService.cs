using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using AzurePrivateNetworkingLab.Options;
using Microsoft.Extensions.Options;

namespace AzurePrivateNetworkingLab.Services;

/// <inheritdoc />
public sealed class BlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient? _serviceClient;
    private readonly string _containerName;
    private readonly ILogger<BlobStorageService> _logger;

    /// <summary>Creates the Blob service client using the shared default Azure credential chain.</summary>
    public BlobStorageService(IOptions<AzureLabOptions> options, DefaultAzureCredential credential, ILogger<BlobStorageService> logger)
    {
        _logger = logger;
        _containerName = string.IsNullOrWhiteSpace(options.Value.ContainerName) ? "lab-files" : options.Value.ContainerName;
        if (Uri.TryCreate(options.Value.BlobStorageUrl, UriKind.Absolute, out var serviceUri) && serviceUri.Scheme == Uri.UriSchemeHttps)
            _serviceClient = new BlobServiceClient(serviceUri, credential);
    }

    /// <inheritdoc />
    public async Task<Uri> UploadAsync(string fileName, Stream content, string? contentType, CancellationToken cancellationToken = default)
    {
        var container = GetContainer();
        _logger.LogInformation("Uploading blob {FileName} to container {ContainerName}", fileName, _containerName);
        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        var blob = container.GetBlobClient(fileName);
        await blob.UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType }
        }, cancellationToken);
        return blob.Uri;
    }

    /// <inheritdoc />
    public async Task<BlobDownloadResult> DownloadAsync(string fileName, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Downloading blob {FileName} from container {ContainerName}", fileName, _containerName);
        var response = await GetContainer().GetBlobClient(fileName).DownloadStreamingAsync(cancellationToken: cancellationToken);
        return new BlobDownloadResult(response.Value.Content, response.Value.Details.ContentType ?? "application/octet-stream");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BlobItemInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Listing blobs in container {ContainerName}", _containerName);
        var results = new List<BlobItemInfo>();
        await foreach (BlobItem item in GetContainer().GetBlobsAsync(cancellationToken: cancellationToken).WithCancellation(cancellationToken))
        {
            var blob = GetContainer().GetBlobClient(item.Name);
            results.Add(new BlobItemInfo(item.Name, blob.Uri, item.Properties.ContentLength));
        }
        return results;
    }

    /// <inheritdoc />
    public async Task CheckConnectionAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Checking Blob Storage connectivity for container {ContainerName}", _containerName);
        await GetContainer().ExistsAsync(cancellationToken);
    }

    private BlobContainerClient GetContainer() => (_serviceClient ?? throw new InvalidOperationException(
        "BlobStorageUrl is not configured. Set it in appsettings.json or the BlobStorageUrl environment setting."))
        .GetBlobContainerClient(_containerName);
}
