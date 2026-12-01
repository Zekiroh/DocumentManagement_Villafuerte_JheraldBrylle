using Microsoft.EntityFrameworkCore;
using DocumentManagement.Api.Models;

namespace DocumentManagement.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Document>(entity =>
        {
            entity.HasKey(d => d.Id);

            entity.Property(d => d.Id)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(d => d.OriginalFileName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(d => d.StoredFileName)
                .HasMaxLength(255)
                .IsRequired();

            entity.HasIndex(d => d.StoredFileName)
                .IsUnique();

            entity.Property(d => d.ContentType)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(d => d.FileSize)
                .IsRequired();

            entity.Property(d => d.UploadedAtUtc)
                .IsRequired();
        });
    }
}