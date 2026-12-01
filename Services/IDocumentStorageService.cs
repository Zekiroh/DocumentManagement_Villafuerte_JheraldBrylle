namespace DocumentManagement.Api.Services;

public interface IDocumentStorageService
{
    Task<string> SaveAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken = default);

    Stream OpenRead(string storedFileName);

    bool Exists(string storedFileName);

    void Delete(string storedFileName);
}