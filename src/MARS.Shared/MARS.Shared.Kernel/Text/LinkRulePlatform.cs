namespace MARS.Shared.Kernel.Text;

/// <summary>
/// Платформа, для которой включено правило. Значения складываются битовой
/// маской: сервис Telegram и сервис Discord используют один движок.
/// </summary>
public enum LinkRulePlatform
{
    Telegram = 1,
    Discord = 2,
}
