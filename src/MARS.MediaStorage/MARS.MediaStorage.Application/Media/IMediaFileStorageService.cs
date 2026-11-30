using MARS.MediaStorage.Models;
using Microsoft.AspNetCore.Http;

namespace MARS.MediaStorage.Application.Media;

public interface IMediaFileStorageService
{
    Task<MediaFileInfo> SaveFileAsync(IFormFile file, string? targetRelativePathHint = null);
    Task DeleteFileAsync(string relativePath);
    Task CopyToDevCopiesAsync(string relativePath);
}
