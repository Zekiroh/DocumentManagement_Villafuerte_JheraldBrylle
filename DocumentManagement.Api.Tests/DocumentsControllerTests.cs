using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DocumentManagement.Api.Controllers;
using DocumentManagement.Api.Data;
using DocumentManagement.Api.Dtos;
using DocumentManagement.Api.Models;
using DocumentManagement.Api.Services;

namespace DocumentManagement.Api.Tests;

public class DocumentsControllerTests
{
    private readonly ApplicationDbContext _dbContext;
    private readonly FakeDocumentStorageService _storage;
    private readonly DocumentsController _controller;

    public DocumentsControllerTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _storage = new FakeDocumentStorageService();

        _controller = new DocumentsController(_dbContext, _storage);
    }

    [Fact]
    public async Task Upload_ValidFile_ReturnsCreatedDocument()
    {
        var file = CreateTextFile();

        var result = await _controller.Upload(
            new UploadDocumentRequest { File = file },
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var response = Assert.IsType<DocumentResponse>(created.Value);

        Assert.Equal("test.txt", response.OriginalFileName);
        Assert.Equal("text/plain", response.ContentType);
        Assert.Equal(file.Length, response.FileSize);
        Assert.True(_storage.Exists(response.StoredFileName));
        Assert.Equal(1, await _dbContext.Documents.CountAsync());
    }

    [Fact]
    public async Task GetById_ExistingDocument_ReturnsDocument()
    {
        var document = await AddDocumentAsync();

        var result = await _controller.GetById(
            document.Id,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<DocumentResponse>(ok.Value);

        Assert.Equal(document.Id, response.Id);
        Assert.Equal(document.OriginalFileName, response.OriginalFileName);
    }

    [Fact]
    public async Task GetById_NonexistentDocument_ReturnsNotFound()
    {
        var result = await _controller.GetById(
            "nonexistent",
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task Upload_OversizedFile_ReturnsBadRequest()
    {
        var content = new byte[10 * 1024 * 1024 + 1];
        var file = new FormFile(
            new MemoryStream(content),
            0,
            content.Length,
            "File",
            "large.txt")
        {
            Headers = new HeaderDictionary(),
            ContentType = "text/plain"
        };

        var result = await _controller.Upload(
            new UploadDocumentRequest { File = file },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);

        Assert.Equal(0, await _dbContext.Documents.CountAsync());
        Assert.Empty(_storage.StoredFiles);
    }

    [Fact]
    public async Task Delete_ExistingDocument_RemovesRecordAndFile()
    {
        var document = await AddDocumentAsync();

        var result = await _controller.Delete(
            document.Id,
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Null(await _dbContext.Documents.FindAsync(document.Id));
        Assert.False(_storage.Exists(document.StoredFileName));
    }

    [Fact]
    public async Task Upload_UnsupportedExtension_ReturnsBadRequest()
    {
        var content = Encoding.ASCII.GetBytes("unsupported file");
        var file = CreateFile(content, "test.exe", "application/octet-stream");

        var result = await _controller.Upload(
            new UploadDocumentRequest { File = file },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(_storage.StoredFiles);
    }

    private static IFormFile CreateTextFile()
    {
        var content = Encoding.UTF8.GetBytes("Automated upload test.");
        return CreateFile(content, "test.txt", "text/plain");
    }

    private static IFormFile CreateFile(
        byte[] content,
        string fileName,
        string contentType)
    {
        return new FormFile(
            new MemoryStream(content),
            0,
            content.Length,
            "File",
            fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private async Task<Document> AddDocumentAsync()
    {
        var document = new Document
        {
            Id = Guid.NewGuid().ToString("N"),
            OriginalFileName = "existing.txt",
            StoredFileName = $"{Guid.NewGuid():N}.txt",
            ContentType = "text/plain",
            FileSize = 12,
            UploadedAtUtc = DateTime.UtcNow
        };

        _storage.Add(document.StoredFileName, "Existing file");
        _dbContext.Documents.Add(document);
        await _dbContext.SaveChangesAsync();

        return document;
    }
}

public class FakeDocumentStorageService : IDocumentStorageService
{
    private readonly Dictionary<string, byte[]> _files = new();

    public IReadOnlyDictionary<string, byte[]> StoredFiles => _files;

    public void Add(string fileName, string content)
    {
        _files[fileName] = Encoding.UTF8.GetBytes(content);
    }

    public async Task<string> SaveAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken = default)
    {
        var fileName = $"{Guid.NewGuid():N}{extension}";

        using var memoryStream = new MemoryStream();
        await content.CopyToAsync(memoryStream, cancellationToken);

        _files[fileName] = memoryStream.ToArray();

        return fileName;
    }

    public Stream OpenRead(string storedFileName)
    {
        return new MemoryStream(_files[storedFileName]);
    }

    public bool Exists(string storedFileName)
    {
        return _files.ContainsKey(storedFileName);
    }

    public void Delete(string storedFileName)
    {
        _files.Remove(storedFileName);
    }
}