using AirbnbClone.Api.Models;
using AirbnbClone.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AirbnbClone.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{UserRole.Host},{UserRole.Admin}")]
public class UploadController : ControllerBase
{
    private const int MaxFilesPerRequest = 10;
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB per image

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".avif"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp", "image/avif"
    };

    private readonly ICloudinaryService _cloudinaryService;
    private readonly ILogger<UploadController> _logger;

    public UploadController(ICloudinaryService cloudinaryService, ILogger<UploadController> logger)
    {
        _cloudinaryService = cloudinaryService;
        _logger = logger;
    }

    [HttpPost("images")]
    [RequestSizeLimit(50 * 1024 * 1024)] // 50 MB total request cap
    public async Task<IActionResult> UploadImages([FromForm] List<IFormFile> files, CancellationToken cancellationToken)
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { error = "Aucun fichier fourni pour l'upload." });
        }

        if (files.Count > MaxFilesPerRequest)
        {
            return BadRequest(new { error = $"Maximum {MaxFilesPerRequest} images autorisées par requête." });
        }

        var urls = new List<string>();
        var publicIds = new List<string>();

        foreach (var file in files)
        {
            if (file.Length <= 0)
            {
                return BadRequest(new { error = $"Le fichier '{file.FileName}' est vide." });
            }

            if (file.Length > MaxFileSizeBytes)
            {
                return BadRequest(new { error = $"Le fichier '{file.FileName}' dépasse la limite de 10 Mo par image." });
            }

            var extension = System.IO.Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
            {
                return BadRequest(new { error = $"Format non autorisé pour '{file.FileName}'. Formats acceptés : JPG, PNG, WEBP, AVIF." });
            }

            if (string.IsNullOrWhiteSpace(file.ContentType) || !AllowedContentTypes.Contains(file.ContentType))
            {
                return BadRequest(new { error = $"Type MIME non autorisé ({file.ContentType}) pour '{file.FileName}'." });
            }

            await using var stream = file.OpenReadStream();
            if (!await HasValidImageSignatureAsync(stream, cancellationToken))
            {
                return BadRequest(new { error = $"Le contenu du fichier '{file.FileName}' ne correspond pas à une image valide." });
            }

            var uploadResult = await _cloudinaryService.UploadImageAsync(stream, System.IO.Path.GetFileName(file.FileName));

            if (uploadResult.Success)
            {
                urls.Add(uploadResult.Url);
                publicIds.Add(uploadResult.PublicId);
            }
            else
            {
                _logger.LogError("Failed to upload image {FileName}: {Error}", file.FileName, uploadResult.Error);
                return StatusCode(502, new { error = uploadResult.Error ?? $"Échec de l'upload pour {file.FileName}." });
            }
        }

        return Ok(new
        {
            urls,
            publicIds
        });
    }

    private static async Task<bool> HasValidImageSignatureAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (!stream.CanSeek)
        {
            return false;
        }

        var header = new byte[12];
        var bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        stream.Position = 0;

        if (bytesRead < 4)
        {
            return false;
        }

        // JPEG: FF D8 FF
        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return true;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytesRead >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return true;

        // WEBP: "RIFF" .... "WEBP"
        if (bytesRead >= 12 &&
            header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return true;

        // AVIF: .... "ftyp" (ISO Base Media File Format)
        if (bytesRead >= 12 &&
            header[4] == 0x66 && header[5] == 0x74 && header[6] == 0x79 && header[7] == 0x70)
            return true;

        return false;
    }
}
