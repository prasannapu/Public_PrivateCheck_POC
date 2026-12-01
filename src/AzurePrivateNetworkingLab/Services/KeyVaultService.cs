using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using AzurePrivateNetworkingLab.Options;
using Microsoft.Extensions.Options;

namespace AzurePrivateNetworkingLab.Services;

/// <inheritdoc />
public sealed class KeyVaultService : IKeyVaultService
{
    private readonly SecretClient? _client;
    private readonly ILogger<KeyVaultService> _logger;

    /// <summary>Creates the Key Vault client using the shared default Azure credential chain.</summary>
    public KeyVaultService(IOptions<AzureLabOptions> options, DefaultAzureCredential credential, ILogger<KeyVaultService> logger)
    {
        _logger = logger;
        if (Uri.TryCreate(options.Value.KeyVaultUri, UriKind.Absolute, out var vaultUri) && vaultUri.Scheme == Uri.UriSchemeHttps)
            _client = new SecretClient(vaultUri, credential);
    }

    /// <inheritdoc />
    public async Task<string> GetSecretAsync(string secretName, CancellationToken cancellationToken = default)
    {
        var client = GetClient();
        _logger.LogInformation("Reading Key Vault secret {SecretName}", secretName);
        var response = await client.GetSecretAsync(secretName, cancellationToken: cancellationToken);
        return response.Value.Value;
    }

    /// <inheritdoc />
    public async Task CheckConnectionAsync(CancellationToken cancellationToken = default)
    {
        var client = GetClient();
        _logger.LogInformation("Checking Key Vault connectivity");
        // Enumerating secret properties validates DNS, network reachability, authentication, and list permission.
        await foreach (var _ in client.GetPropertiesOfSecretsAsync(cancellationToken).WithCancellation(cancellationToken)) break;
    }

    private SecretClient GetClient() => _client ?? throw new InvalidOperationException(
        "KeyVaultUri is not configured. Set it in appsettings.json or the KeyVaultUri environment setting.");
}
