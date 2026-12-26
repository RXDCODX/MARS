using MARS.Shikimori.Models;

namespace MARS.Shikimori.Models;

/// <summary>
/// Персонаж Shikimori в виде, в каком его возвращает новый сервис
/// <c>MARS.Shikimori</c>.
/// </summary>
/// <remarks>
/// Это доменная модель, а не транспорт GraphQL: монолит отдавал наружу узлы
/// <c>FullCharacter</c> самописного клиента, и потребители зависели от формы
/// чужого запроса. Здесь наружу уходит ровно то, что реально нужно — плюс
/// абсолютные URL, чтобы потребителям не приходилось знать адрес сайта.
/// <para>
/// <c>ImagePath</c> — путь так, как его отдал Shikimori. В базе
/// MARS.WaifuGacha картинки хранятся именно в этой форме (так их нормализует
/// <c>WaifuRollController</c> на ссылках от UI), а <c>ImageUrl</c> — готовый
/// адрес для тех, кому склеивать ничего не нужно.
/// </para>
/// <para>
/// <c>AnimeTitle</c> — основное произведение персонажа: TV-сезон с самой ранней
/// датой выхода, иначе самое раннее не-PV произведение, и только затем самое
/// короткое название. <c>MangaTitle</c> — самое короткое название манги. Правило
/// живёт в <c>MARS.Shikimori</c>, где и данные.
/// </para>
/// </remarks>
public sealed record ShikimoriCharacterRef(
    long Id,
    string Name,
    string? RussianName,
    string? Description,
    string ImageUrl,
    string ImagePath,
    string? AnimeTitle,
    string? MangaTitle
);
