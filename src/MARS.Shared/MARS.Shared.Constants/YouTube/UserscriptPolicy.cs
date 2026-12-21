using MARS.Shared.Constants.YouTube;

namespace MARS.Shared.Constants.YouTube;

public static class UserscriptPolicy
{
    public const int MaxBytes = 128 * 1024;

    public const int MaxUnpinnedRevisions = 10;

    public const int DefaultLogLimit = 200;

    public const int MaxLogLimit = 500;

    public const int MaxClientLogMessageLength = 1000;

    public const int ClientLogActionMaxLength = 64;
}
