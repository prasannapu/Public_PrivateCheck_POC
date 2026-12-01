using Azure;
using AzurePrivateNetworkingLab.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzurePrivateNetworkingLab.Controllers;

/// <summary>Reports application and Azure dependency health.</summary>
[ApiController]
[Route("api/health")]
public sealed class HealthController(IKeyVaultService keyVault, IBlobStorageService blobStorage, ILogger<HealthController> logger) : ControllerBase
{
    /// <summary>Checks the app and its Key Vault and Blob Storage dependencies.</summary>
    [HttpGet]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        logger.LogInformation("Health endpoint check started");
        var keyVaultStatus = await CheckAsync("Key Vault", keyVault.CheckConnectionAsync, cancellationToken);
        var blobStatus = await CheckAsync("Blob Storage", blobStorage.CheckConnectionAsync, cancellationToken);
        var response = new HealthResponse("Healthy", keyVaultStatus, blobStatus);
        var healthy = keyVaultStatus == "Connected" && blobStatus == "Connected";
        logger.LogInformation("Health endpoint check completed: Key Vault {KeyVaultStatus}, Blob Storage {BlobStatus}", keyVaultStatus, blobStatus);
        return healthy ? Ok(response) : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    private async Task<string> CheckAsync(string dependency, Func<CancellationToken, Task> check, CancellationToken cancellationToken)
    {
        try
        {
            await check(cancellationToken);
            return "Connected";
        }
        catch (Exception exception) when (exception is RequestFailedException or InvalidOperationException)
        {
            logger.LogWarning(exception, "Health check failed for {Dependency}", dependency);
            return "Disconnected";
        }
    }
}

/// <summary>Health state returned by the API.</summary>
public sealed record HealthResponse(string Application, string KeyVault, string BlobStorage);
