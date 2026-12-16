namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenCharacterImageData
{
    public byte[] Bytes { get; set; } = [];
    public string ContentType { get; set; } = "image/png";
    public string ETag { get; set; } = string.Empty;
}
