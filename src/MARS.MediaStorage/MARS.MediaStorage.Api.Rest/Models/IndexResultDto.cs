using MARS.MediaStorage.Application.Storage;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Api.Rest.Models;

public class IndexResultDto
{
    public int Added { get; set; }

    public int Updated { get; set; }

    public IndexResultDto() { }

    public IndexResultDto(IndexResult result)
    {
        Added = result.Added;
        Updated = result.Updated;
    }
}
