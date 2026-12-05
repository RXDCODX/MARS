using BenchmarkDotNet.Running;

namespace MARS.Alerts.Benchmarks;

public class Program
{
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
