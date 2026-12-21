using MARS.Shared.Constants.MediaStorage;

namespace MARS.Shared.Constants.MediaStorage;

public static class IndexModelConstants
{
    /// <summary>
    /// Сколько файлов показывать в узле дерева. В каталогах вроде miku_monday
    /// лежат сотни файлов: полный список в дереве вытесняет сами каталоги.
    /// </summary>
    public const int TreeFileLimit = 40;
}
