using AzurePrivateNetworkingLab.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzurePrivateNetworkingLab.Controllers;

/// <summary>Uploads, downloads, and lists files in Azure Blob Storage.</summary>
[ApiController]
[Route("api/storage")]
public sealed class StorageController(IBlobStorageService storage, ILogger<StorageController> logger) : ControllerBase
{
    /// <summary>Uploads a file and returns its blob URL.</summary>
    /// <param name="file">File supplied as multipart form data.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<UploadResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UploadResponse>> Upload([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return BadRequest(new ProblemDetails { Title = "A non-empty file is required." });
        var safeFileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        logger.LogInformation("Blob upload request for {FileName} ({Length} bytes)", safeFileName, file.Length);
        await using var stream = file.OpenReadStream();
        var url = await storage.UploadAsync(safeFileName, stream, file.ContentType, cancellationToken);
        return Ok(new UploadResponse(safeFileName, url.ToString()));
    }

    /// <summary>Downloads a file by its blob name.</summary>
    /// <param name="fileName">Name returned from the upload endpoint.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("download/{fileName}")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(string fileName, CancellationToken cancellationToken)
    {
        logger.LogInformation("Blob download request for {FileName}", fileName);
        var result = await storage.DownloadAsync(fileName, cancellationToken);
        return File(result.Content, result.ContentType, fileName);
    }

    /// <summary>Lists all files in the lab container.</summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("list")]
    [ProducesResponseType(typeof(IReadOnlyList<BlobItemInfo>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BlobItemInfo>>> List(CancellationToken cancellationToken)
    {
        logger.LogInformation("Blob list request");
        return Ok(await storage.ListAsync(cancellationToken));
    }
}

/// <summary>Upload result containing the stored blob location.</summary>
public sealed record UploadResponse(string FileName, string BlobUrl);
