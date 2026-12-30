using System.Text.Json;

namespace MARS.OBS.Tests.Support;

public sealed record ObsRequestRecord(string RequestType, JsonElement? Data);
