namespace MARS.Shared.Tests.Telemetry;

/// <summary>
/// prometheus-net хранит метрики в реестре, общем на весь процесс, а каждый
/// живой мост OTel → Prometheus подписывается на все инструменты процесса:
/// одно измерение попадает в один и тот же счётчик реестра столько раз,
/// сколько мостов сейчас живо. Поэтому тесты, проверяющие точные значения из
/// реестра, не должны выполняться рядом с другими мостами, и эта коллекция
/// идёт вне параллельного запуска.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PrometheusRegistryCollection
{
    public const string Name = "prometheus-registry";
}
