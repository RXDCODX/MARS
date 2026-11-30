using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace MARS.MediaStorage.Models;

[method: SetsRequiredMembers]
public struct MediaDto(MediaInfo mediaInfo)
{
    [Required]
    public MediaInfo MediaInfo { get; init; } = mediaInfo;

    public DateTime UploadStartTime { get; set; } = DateTime.Now;
}
