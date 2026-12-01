namespace DocumentManagement.Api.Services;

public class LocalDocumentStorageService : IDocumentStorageService
{
    private readonly string _storageDirectory;

    private static readonly HashSet<string> AllowedExtensions =
    [
        ".pdf",
        ".docx",
        ".txt"
    ];

    public LocalDocumentStorageService(IWebHostEnvironment environment)
    {
        _storageDirectory = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "uploads");

        Directory.CreateDirectory(_storageDirectory);
    }

    public async Task<string> SaveAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken = default)
    {
        extension = extension.ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
        {
            throw new ArgumentException("Unsupported file extension.", nameof(extension));
        }

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var destinationPath = GetSafePath(storedFileName);

        try
        {
            await using var destination = new FileStream(
                destinationPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous);

            await content.CopyToAsync(destination, cancellationToken);

            return storedFileName;
        }
        catch
        {
            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            throw;
        }
    }

    public Stream OpenRead(string storedFileName)
    {
        return File.OpenRead(GetSafePath(storedFileName));
    }

    public bool Exists(string storedFileName)
    {
        return File.Exists(GetSafePath(storedFileName));
    }

    public void Delete(string storedFileName)
    {
        var path = GetSafePath(storedFileName);

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetSafePath(string storedFileName)
    {
        var fileName = Path.GetFileName(storedFileName);
        var extension = Path.GetExtension(fileName);

        if (fileName != storedFileName ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _) ||
            !AllowedExtensions.Contains(extension))
        {
            throw new ArgumentException("Invalid stored filename.", nameof(storedFileName));
        }

        return Path.Combine(_storageDirectory, fileName);
    }
}