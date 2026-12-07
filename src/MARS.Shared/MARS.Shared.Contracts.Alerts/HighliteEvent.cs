namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Contracts.Messaging;

/// <summary>
/// Подсвеченное сообщение чата.
/// </summary>
/// <remarks>
/// <para>
/// Направление: <c>ИЗ MARS.Alerts =&gt; В браузер</c> (метод хаба <c>Highlite</c>).
/// Событие несёт само сообщение, а не только текст: экран рисует ник, цвет и
/// бейджи, и без объекта сообщения ник приходилось бы подставлять пустым.
/// </para>
/// <para>
/// Лицо в бабле клиент выбирает локально из своего бандла — сервер поле
/// <c>faceUrl</c> не заполняет. Поле оставлено пустым намеренно: если сервер
/// когда-нибудь начнёт отдавать готовое лицо, клиент сможет его подхватить.
/// </para>
/// </remarks>
public class HighliteEvent : OverlayEventAbstract
{
    /// <summary>Идентификатор сообщения: по нему экран удаляет конкретную плашку.</summary>
    public string Id { get; set; } = "";

    /// <summary>Сообщение чата в форме, которую уже читают чат-экраны.</summary>
    public ChatEventMessageEvent? Message { get; set; }

    /// <summary>Цвет плашки; пустая строка означает «белый по умолчанию».</summary>
    public string Color { get; set; } = "";
}
