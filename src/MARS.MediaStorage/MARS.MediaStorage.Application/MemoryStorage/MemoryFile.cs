using System.IO;
using MARS.MediaStorage.Application.Extensions;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.MemoryStorage;

public class MemoryFile
{
    public required string FileName { get; init; }
    public ushort UseCount { get; set; }

    /// <summary>Когда файл попал в память: по нему работает жёсткий предел.</summary>
    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>Когда файл в последний раз отдавали потребителю.</summary>
    public DateTimeOffset? LastAccessUtc { get; set; }

    public required MediaType MediaType { get; init; }
    public required byte[] FileContent
    {
        get =>
            field is not { Length: > 0 }
                ? throw new NullReferenceException("Trying get empty content")
                : field;
        set
        {
            if (value is not { Length: > 0 })
            {
                throw new NullReferenceException("Empty content is not allowed");
            }

            field = value;
        }
    }
    public required string Exstension
    {
        get => string.IsNullOrWhiteSpace(field) ? string.Empty : field;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new NullReferenceException("Empty string is not allowed");
            }
            else if (!value.Contains('.'))
            {
                throw new InvalidDataException("Only point extension is not allowed");
            }

            field = value;
        }
    }

    public string GetContentType()
    {
        return MediaType == MediaType.TelegramSticker
            ? "video/lottie+json"
            : MediaPath.GetContentType(FileName);
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryFile newDescription
            && FileName.Equals(newDescription.FileName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(FileName, MediaType);
    }
}
