namespace AzurePrivateNetworkingLab.Services;

/// <summary>Stores and retrieves lab files in Azure Blob Storage.</summary>
public interface IBlobStorageService
{
    /// <summary>Uploads a stream and returns its canonical blob URL.</summary>
    Task<Uri> UploadAsync(string fileName, Stream content, string? contentType, CancellationToken cancellationToken = default);

    /// <summary>Downloads a blob stream and its content type.</summary>
    Task<BlobDownloadResult> DownloadAsync(string fileName, CancellationToken cancellationToken = default);

    /// <summary>Lists blob names and URLs in the lab container.</summary>
    Task<IReadOnlyList<BlobItemInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Checks whether the configured storage account can be reached.</summary>
    Task CheckConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>Metadata for a listed blob.</summary>
public sealed record BlobItemInfo(string FileName, Uri Url, long? Size);

/// <summary>Downloaded blob content and its media type.</summary>
public sealed record BlobDownloadResult(Stream Content, string ContentType);
