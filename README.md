# Document Management API

A REST API for uploading, retrieving, downloading, listing, and deleting documents.

## Technologies Used

- C# and ASP.NET Core (.NET 10)
- Entity Framework Core
- MySQL 8
- xUnit
- Swagger

## Requirements

- .NET 10 SDK
- MySQL Server 8
- Entity Framework Core CLI

Install the EF Core CLI if needed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.12
```

## Getting Started

1. Clone the repository and open the project directory.

2. Create the `document_management` database in MySQL and configure an application user with access to it.

3. Set the database connection string through User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=127.0.0.1;Port=3306;Database=document_management;User=document_app;Password=YOUR_PASSWORD;"
```

Replace `YOUR_PASSWORD` with your MySQL user's password. The project already includes a `UserSecretsId`, so initializing User Secrets again is unnecessary.

4. Apply the migrations:

```powershell
dotnet ef database update
```

5. Start the API:

```powershell
dotnet run
```

The application runs at `http://localhost:5208` using the included launch profile.

Swagger UI: `http://localhost:5208/swagger`

## Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/documents` | Upload a document |
| GET | `/api/documents` | List uploaded documents |
| GET | `/api/documents/{id}` | Get document details |
| GET | `/api/documents/{id}/download` | Download a document |
| DELETE | `/api/documents/{id}` | Delete a document |

## File Upload

Uploads use `multipart/form-data` with a file field named `File`.

Supported formats: PDF, DOCX, and TXT.

Maximum file size: 10 MB.

## Storage

Document details are stored in MySQL, while the actual files are saved locally in `App_Data/uploads`. Each upload is assigned a generated filename to avoid using the original filename as a storage path.

## Running Tests

```powershell
dotnet test .\DocumentManagement.Api.Tests\DocumentManagement.Api.Tests.csproj
```

The automated tests use an in-memory database and a fake storage service. The API was also tested manually with MySQL and local file storage.

## Notes

- File validation checks the extension, content type, size, and basic file signature. It does not include malware scanning or comprehensive file inspection.
- Authentication is not included in this assessment.
- Files are stored locally rather than in cloud or distributed storage.
- Database and filesystem changes are not handled by a single transaction, so an unexpected failure during deletion may leave them out of sync.
