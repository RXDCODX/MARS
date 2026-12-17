using MARS.Shared.Kernel;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

/// <summary>
/// Единая точка развода: контроллер зависит от интерфейса, чтобы его можно было
/// собрать заглушками в обходе действий <c>ControllerSuite</c>.
/// </summary>
public interface IMergeWaifuService
{
    Task<OperationResult<UnmergeResult>> UnmergeByTwitchIdAsync(string twitchId);
}
