using System.Text.Json.Serialization;

namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Базовый параметр вызова обработчика алерта из команды. Виртуальный метод
/// <c>InvokeFromCommandAsync</c> в базовом классе обработчиков принимает этот
/// тип; конкретные обработчики переопределяют его и читают свой наследник.
/// Сериализация — полиморфная: дискриминатор <c>$type</c> определяет конкретный
/// payload на стороне MARS.Alerts.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(AdhdAlertCommandPayload), "adhd")]
[JsonDerivedType(typeof(MikubeamAlertCommandPayload), "mikubeam")]
[JsonDerivedType(typeof(FumoAlertCommandPayload), "fumo")]
[JsonDerivedType(typeof(WaifuRollAlertCommandPayload), "waifu_roll")]
[JsonDerivedType(typeof(FumoRollAlertCommandPayload), "fumo_roll")]
[JsonDerivedType(typeof(FrogRollAlertCommandPayload), "frog_roll")]
[JsonDerivedType(typeof(MikuRollAlertCommandPayload), "miku_roll")]
[JsonDerivedType(typeof(MikuMondayAlertCommandPayload), "miku_monday")]
[JsonDerivedType(typeof(VipAlertCommandPayload), "vip_alert")]
[JsonDerivedType(typeof(EmojiRouletteAlertCommandPayload), "emoji_roulette")]
public abstract record AlertCommandPayload;
