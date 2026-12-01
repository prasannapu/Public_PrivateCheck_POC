namespace AzurePrivateNetworkingLab.Services;

/// <summary>Reads secrets from the configured Azure Key Vault.</summary>
public interface IKeyVaultService
{
    /// <summary>Gets a secret value by name.</summary>
    Task<string> GetSecretAsync(string secretName, CancellationToken cancellationToken = default);

    /// <summary>Checks whether the configured vault can be reached with the current identity.</summary>
    Task CheckConnectionAsync(CancellationToken cancellationToken = default);
}
