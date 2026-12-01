using Microsoft.AspNetCore.Http;

namespace DocumentManagement.Api.Dtos;

public class UploadDocumentRequest
{
    public IFormFile? File { get; set; }
}