using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using DocumentManagement.Api.Data;
using DocumentManagement.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Register application services.
builder.Services.AddControllers();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Document Management API",
        Version = "v1"
    });
});

// Configure the MySQL database connection.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySQL(connectionString));

// Register document storage.
builder.Services.AddScoped<IDocumentStorageService, LocalDocumentStorageService>();

var app = builder.Build();

// Enable Swagger documentation during development.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

app.MapControllers();

app.Run();