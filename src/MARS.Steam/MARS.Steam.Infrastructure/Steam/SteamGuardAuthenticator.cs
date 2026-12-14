using SteamKit2.Authentication;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Ждёт код Steam Guard от HTTP-вызова.
/// </summary>
/// <remarks>
/// SteamKit2 запрашивает код через <see cref="IAuthenticator"/>. Положить его в
/// запрос заранее нельзя: тип кода (почта или устройство) известен только
/// Steam, поэтому ожидание живёт здесь, а код приходит следующим запросом.
/// </remarks>
public sealed class SteamGuardAuthenticator : IAuthenticator
{
    private TaskCompletionSource<string> _code = NewSource();

    public string? CodeKind { get; private set; }

    public string? EmailDomain { get; private set; }

    public bool NeedsCode => CodeKind is not null && !_code.Task.IsCompleted;

    public Task<string> GetDeviceCodeAsync(bool previousCodeWasIncorrect) =>
        Request("device", null);

    public Task<string> GetEmailCodeAsync(string email, bool previousCodeWasIncorrect) =>
        Request("email", email);

    public Task<bool> AcceptDeviceConfirmationAsync() => Task.FromResult(false);

    public void Submit(string code)
    {
        if (!_code.Task.IsCompleted)
        {
            _code.TrySetResult(code);
        }
    }

    private Task<string> Request(string kind, string? email)
    {
        // Повторный запрос после неверного кода — новый источник ожидания.
        if (_code.Task.IsCompleted)
        {
            _code = NewSource();
        }

        CodeKind = kind;
        EmailDomain = email;

        return _code.Task;
    }

    private static TaskCompletionSource<string> NewSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
