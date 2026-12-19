using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MARS.TestKit.Hosting;

/// <summary>
/// Запускает настоящий host MARS отдельным процессом на свободном loopback-порту.
/// Тест общается с ним по HTTP, а остановка убивает дерево процесса вместе с
/// фоновыми воркерами — как у реального контейнера.
/// </summary>
public sealed class HostProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _output = new();
    private readonly object _outputLock = new();

    private HostProcess(
        Process process,
        Uri baseAddress,
        Uri grpcBaseAddress,
        StringBuilder output,
        object outputLock
    )
    {
        _process = process;
        BaseAddress = baseAddress;
        GrpcBaseAddress = grpcBaseAddress;
        _output = output;
        _outputLock = outputLock;
    }

    public Uri BaseAddress { get; }

    /// <summary>Адрес gRPC-порта хоста (HTTP/2, loopback).</summary>
    public Uri GrpcBaseAddress { get; }

    /// <summary>
    /// Поднимает host из его проекта. Аргументы конфигурации передаются так же,
    /// как в production: <c>--ConnectionStrings:...</c>, <c>--RabbitMq:...</c>.
    /// </summary>
    public static async Task<HostProcess> StartAsync(
        string relativeHostProject,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default,
        TimeSpan? startupTimeout = null,
        string? workingDirectory = null
    )
    {
        var repositoryRoot = FindRepositoryRoot();
        var projectPath = Path.Combine(
            repositoryRoot,
            relativeHostProject.Replace('/', Path.DirectorySeparatorChar)
        );
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        var configuredAssemblyName = System
            .Xml.Linq.XDocument.Load(projectPath)
            .Descendants("AssemblyName")
            .Select(element => element.Value.Trim())
            .FirstOrDefault(value => value.Length > 0);
        var hostAssembly =
            (configuredAssemblyName ?? Path.GetFileNameWithoutExtension(projectPath)) + ".dll";
        var targetFramework = Path.GetFileName(
            Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
        );
        var configuration = Path.GetFileName(
            Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))
        );
        var hostDll = Path.Combine(
            projectDirectory,
            "bin",
            configuration ?? "Release",
            targetFramework,
            hostAssembly
        );

        if (!File.Exists(hostDll))
        {
            throw new FileNotFoundException(
                $"Host assembly not found: {hostDll}. Build the referenced host project first.",
                hostDll
            );
        }

        var port = ReserveFreePort();
        var grpcPort = ReserveOtherFreePort(port);
        var baseAddress = new Uri($"http://127.0.0.1:{port}");
        var grpcBaseAddress = new Uri($"http://127.0.0.1:{grpcPort}");
        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            WorkingDirectory =
                workingDirectory
                ?? Path.Combine(repositoryRoot, Path.GetDirectoryName(relativeHostProject)!),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(hostDll);
        startInfo.ArgumentList.Add($"--urls={baseAddress}");
        startInfo.ArgumentList.Add("--environment=Production");
        startInfo.ArgumentList.Add($"--Grpc:HttpPort={port}");
        startInfo.ArgumentList.Add($"--Grpc:GrpcPort={grpcPort}");
        if (workingDirectory is not null)
        {
            startInfo.ArgumentList.Add($"--contentRoot={workingDirectory}");
        }
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        var output = new StringBuilder();
        var outputLock = new object();

        void Append(object sender, DataReceivedEventArgs args)
        {
            if (args.Data is null)
            {
                return;
            }

            lock (outputLock)
            {
                output.AppendLine(args.Data);
            }
        }

        process.OutputDataReceived += Append;
        process.ErrorDataReceived += Append;

        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException($"Failed to start host {hostAssembly}.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var host = new HostProcess(process, baseAddress, grpcBaseAddress, output, outputLock);
        var timeout = startupTimeout ?? TimeSpan.FromSeconds(60);

        try
        {
            await host.WaitUntilLiveAsync(timeout, cancellationToken);
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromSeconds(5),
        };
        using var response = await client.GetAsync("health/ready", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public string Output
    {
        get
        {
            lock (_outputLock)
            {
                return _output.ToString();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync(CancellationToken.None);
            }
        }
        catch (InvalidOperationException)
        {
            // Процесс уже завершился.
        }
        finally
        {
            _process.Dispose();
        }
    }

    private async Task WaitUntilLiveAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        using var client = new HttpClient
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromSeconds(2),
        };

        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_process.HasExited)
            {
                throw new InvalidOperationException(
                    $"Host exited before becoming live (code {_process.ExitCode}).{Environment.NewLine}{Output}"
                );
            }

            try
            {
                using var response = await client.GetAsync("health/live", cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Порт ещё не открыт.
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Таймаут одной пробы.
            }

            await Task.Delay(200, cancellationToken);
        }

        throw new TimeoutException(
            $"Host did not become live within {timeout.TotalSeconds:0}s.{Environment.NewLine}{Output}"
        );
    }

    private static int ReserveFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static int ReserveOtherFreePort(int excludedPort)
    {
        int port;
        do
        {
            port = ReserveFreePort();
        } while (port == excludedPort);

        return port;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root (MARS.slnx) not found.");
    }
}
