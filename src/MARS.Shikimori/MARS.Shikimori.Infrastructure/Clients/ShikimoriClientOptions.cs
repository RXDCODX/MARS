using static MARS.Shared.Constants.Shikimori.ShikimoriClientOptionsConstants;

namespace MARS.Shikimori.Infrastructure.Clients;

public class ShikimoriClientOptions
{
    public string ClientName { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
}
