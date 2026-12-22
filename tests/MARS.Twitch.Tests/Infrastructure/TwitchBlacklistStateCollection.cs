using Xunit;

namespace MARS.Twitch.Tests.Infrastructure;

/// <summary>
/// Тесты, меняющие общий статический <c>TwitchBlacklistState.BlackListedUserIds</c>,
/// не должны выполняться параллельно: гонка за общим состоянием приводила к
/// ложным падениям (например, пустой коллекции в <c>UserIsAddedByTwitchId</c>).
/// </summary>
[CollectionDefinition("TwitchBlacklistState", DisableParallelization = true)]
public class TwitchBlacklistStateCollection;
