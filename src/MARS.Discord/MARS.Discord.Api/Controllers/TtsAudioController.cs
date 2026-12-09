using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

/// <summary>
/// Отдаёт Lavalink готовые WAV-фразы TTS по идентификатору.
/// </summary>
/// <remarks>
/// Lavalink v4 скачивает аудио сам, поэтому узлу нужен URL, а не байты в
/// сообщении. Эндпоинт внутренний: он не публикуется наружу и не имеет
/// маршрута в YARP — Gateway проксирует только <c>/api/Discord/**</c>, так что
/// из docker-сети узел обращается к сервису напрямую по
/// <c>http://discord:8080/tts/audio/{id}</c>. Отсутствие файла — штатный ответ
/// (истёк TTL или запись уже забрали), поэтому оно не логируется.
/// </remarks>
[ApiController]
[Route("tts/audio")]
public class TtsAudioController(ITtsAudioBuffer buffer) : ControllerBase
{
    [HttpGet("{id}")]
    [Produces("audio/wav")]
    public IActionResult Get(string id)
    {
        var wav = buffer.Get(id);

        return wav is null ? NotFound() : File(wav, "audio/wav");
    }
}
