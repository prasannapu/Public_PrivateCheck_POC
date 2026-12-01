using AzurePrivateNetworkingLab.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzurePrivateNetworkingLab.Controllers;

/// <summary>Reads secrets from Azure Key Vault using the application's Azure identity.</summary>
[ApiController]
[Route("api/keyvault")]
public sealed class KeyVaultController(IKeyVaultService keyVault, ILogger<KeyVaultController> logger) : ControllerBase
{
    /// <summary>Gets a named secret from the configured vault.</summary>
    /// <param name="secretName">The Key Vault secret name.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("secret/{secretName}")]
    [ProducesResponseType<SecretResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SecretResponse>> GetSecret(string secretName, CancellationToken cancellationToken)
    {
        logger.LogInformation("Key Vault secret request for {SecretName}", secretName);
        var value = await keyVault.GetSecretAsync(secretName, cancellationToken);
        return Ok(new SecretResponse(secretName, value));
    }
}

/// <summary>Secret name and value response.</summary>
public sealed record SecretResponse(string Name, string Value);
