namespace AzurePrivateNetworkingLab.Options;

/// <summary>Azure resource settings used by the lab.</summary>
public sealed class AzureLabOptions
{
    /// <summary>HTTPS URI of the Key Vault, for example https://my-vault.vault.azure.net/.</summary>
    public string KeyVaultUri { get; set; } = string.Empty;

    /// <summary>Blob service URL, for example https://mystorage.blob.core.windows.net/.</summary>
    public string BlobStorageUrl { get; set; } = string.Empty;

    /// <summary>Name of the blob container used by this application.</summary>
    public string ContainerName { get; set; } = "lab-files";
}
