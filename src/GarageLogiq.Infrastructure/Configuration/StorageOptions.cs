using System.ComponentModel.DataAnnotations;
using GarageLogiq.Domain.Attachments;

namespace GarageLogiq.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options for binary attachment file storage.
/// </summary>
public sealed class StorageOptions
{
    /// <summary>Configuration section name in <c>appsettings.json</c>.</summary>
    public const string SectionName = "Storage";

    /// <summary>Gets the root directory path (outside webroot) where attachments are stored locally.</summary>
    [Required]
    public string RootPath { get; init; } = "storage/attachments";

    /// <summary>Gets the maximum allowed file upload size in bytes (1 KB .. 50 MB).</summary>
    [Range(1024L, 50L * 1024L * 1024L)]
    public long MaxFileSizeBytes { get; init; } = AttachmentErrors.DefaultMaxFileSizeBytes;
}
