using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DocumentManagement.Api.Data;
using DocumentManagement.Api.Dtos;
using DocumentManagement.Api.Models;
using DocumentManagement.Api.Services;

namespace DocumentManagement.Api.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController : ControllerBase
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private readonly ApplicationDbContext _dbContext;
    private readonly IDocumentStorageService _storageService;

    public DocumentsController(
        ApplicationDbContext dbContext,
        IDocumentStorageService storageService)
    {
        _dbContext = dbContext;
        _storageService = storageService;
    }

    // POST: api/documents
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSizeBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileSizeBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload(
        [FromForm] UploadDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var file = request.File;

        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "A non-empty file is required." });
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return BadRequest(new { message = "File size must not exceed 10 MB." });
        }

        var originalFileName = Path.GetFileName(
            file.FileName.Replace('\\', '/'));

        if (string.IsNullOrWhiteSpace(originalFileName) ||
            originalFileName.Length > 255)
        {
            return BadRequest(new { message = "Invalid filename." });
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();

        var allowedContentTypes = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".txt"] = "text/plain"
        };

        if (!allowedContentTypes.TryGetValue(extension, out var expectedContentType))
        {
            return BadRequest(new { message = "Unsupported file extension." });
        }

        if (!string.Equals(
                file.ContentType,
                expectedContentType,
                StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "File content type does not match its extension." });
        }

        if (!await HasValidFileSignatureAsync(file, extension, cancellationToken))
        {
            return BadRequest(new { message = "File content does not match the expected format." });
        }

        var document = new Document
        {
            Id = Guid.NewGuid().ToString("N"),
            OriginalFileName = originalFileName,
            ContentType = expectedContentType,
            FileSize = file.Length,
            UploadedAtUtc = DateTime.UtcNow
        };

        await using var fileStream = file.OpenReadStream();

        document.StoredFileName = await _storageService.SaveAsync(
            fileStream,
            extension,
            cancellationToken);

        _dbContext.Documents.Add(document);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Remove the saved file if its database record could not be created.
            try
            {
                _storageService.Delete(document.StoredFileName);
            }
            catch (IOException)
            {
                // Preserve the original database exception.
            }

            throw;
        }

        var response = MapToResponse(document);

        return CreatedAtAction(
            nameof(GetById),
            new { id = document.Id },
            response);
    }

    // GET: api/documents
    [HttpGet]
    public async Task<ActionResult<IEnumerable<DocumentResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var documents = await _dbContext.Documents
            .AsNoTracking()
            .OrderByDescending(d => d.UploadedAtUtc)
            .ToListAsync(cancellationToken);

        return Ok(documents.Select(MapToResponse));
    }

    // GET: api/documents/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<DocumentResponse>> GetById(
        string id,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        if (document is null)
        {
            return NotFound(new { message = "Document not found." });
        }

        return Ok(MapToResponse(document));
    }

    // GET: api/documents/{id}/download
    [HttpGet("{id}/download")]
    public async Task<IActionResult> Download(
        string id,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        if (document is null)
        {
            return NotFound(new { message = "Document not found." });
        }

        if (!_storageService.Exists(document.StoredFileName))
        {
            return NotFound(new { message = "The document record exists, but its physical file is missing." });
        }

        try
        {
            var stream = _storageService.OpenRead(document.StoredFileName);

            return File(
                stream,
                document.ContentType,
                document.OriginalFileName);
        }
        catch (FileNotFoundException)
        {
            return NotFound(new { message = "The physical file could not be found." });
        }
    }

    // DELETE: api/documents/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(
        string id,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.Documents
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        if (document is null)
        {
            return NotFound(new { message = "Document not found." });
        }

        try
        {
            if (_storageService.Exists(document.StoredFileName))
            {
                _storageService.Delete(document.StoredFileName);
            }
        }
        catch (IOException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "File deletion failed.",
                detail: "The physical file could not be deleted. The document record was not removed.");
        }

        _dbContext.Documents.Remove(document);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private static DocumentResponse MapToResponse(Document document)
    {
        return new DocumentResponse
        {
            Id = document.Id,
            OriginalFileName = document.OriginalFileName,
            StoredFileName = document.StoredFileName,
            ContentType = document.ContentType,
            FileSize = document.FileSize,
            UploadedAtUtc = document.UploadedAtUtc
        };
    }

    private static async Task<bool> HasValidFileSignatureAsync(
        IFormFile file,
        string extension,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();

        var buffer = new byte[4096];

        var bytesRead = await stream.ReadAsync(
            buffer.AsMemory(),
            cancellationToken);

        if (bytesRead == 0)
        {
            return false;
        }

        return extension switch
        {
            ".pdf" => bytesRead >= 5 &&
                      Encoding.ASCII.GetString(buffer, 0, 5) == "%PDF-",

            ".docx" => bytesRead >= 4 &&
                       buffer[0] == 0x50 &&
                       buffer[1] == 0x4B &&
                       buffer[2] == 0x03 &&
                       buffer[3] == 0x04,

            ".txt" => !buffer.Take(bytesRead).Contains((byte)0),

            _ => false
        };
    }
}