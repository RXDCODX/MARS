using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace MARS.Gateway.Tests;

/// <summary>
/// Скрипт провижининга Grafana: ACL папки, Alertmanager, правила логирования.
/// </summary>
/// <remarks>
/// Проверяется поведение функций скрипта на подставном opener, а не текст
/// исходника: так тест ловит и неверную форму payload, и пропавшую проверку
/// ответа Grafana. Без Python проверка пропускается, как и остальные скриптовые
/// тесты репозитория.
/// </remarks>
public class GrafanaProvisioningScriptTests
{
    private const string PublicUrl = "https://monitor.example/grafana/";

    [Fact]
    public void AlertRulePayload_ИспользуетReduceThresholdИExploreСсылку()
    {
        var result = RunScript(
            """
            import importlib.util, json, sys
            spec = importlib.util.spec_from_file_location("grafana_acl", sys.argv[1])
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)
            payload = mod.alert_rule_payload(
                "mars",
                "MarsLogError",
                'sum by (container, level, category) (count_over_time({container!="telegram", level=~"Error|Fatal"}[12h]))',
                "Ошибки в журнале {{ $labels.container }} ({{ $labels.category }}): {{ $values.B }} за 12h",
            )
            print(json.dumps(payload))
            """
        );

        Assert.True(result.ExitCode == 0, result.StandardError);

        using var document = JsonDocument.Parse(result.StandardOutput);
        var root = document.RootElement;

        Assert.Equal("marslogerror", root.GetProperty("uid").GetString());
        Assert.Equal("mars", root.GetProperty("folderUID").GetString());
        Assert.Equal("C", root.GetProperty("condition").GetString());

        var data = root.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(3, data.Count);

        var query = data[0];
        Assert.Equal("A", query.GetProperty("refId").GetString());
        Assert.Equal("range", query.GetProperty("queryType").GetString());
        Assert.Equal("loki", query.GetProperty("datasourceUid").GetString());
        Assert.Contains(
            "count_over_time",
            query.GetProperty("model").GetProperty("expr").GetString(),
            StringComparison.Ordinal
        );

        var reduce = data[1].GetProperty("model");
        Assert.Equal("__expr__", data[1].GetProperty("queryType").GetString());
        Assert.Equal("reduce", reduce.GetProperty("type").GetString());
        Assert.Equal("A", reduce.GetProperty("expression").GetString());
        Assert.Equal("last", reduce.GetProperty("reducer").GetString());

        var threshold = data[2].GetProperty("model");
        Assert.Equal("__expr__", data[2].GetProperty("queryType").GetString());
        Assert.Equal("threshold", threshold.GetProperty("type").GetString());
        Assert.Equal("B", threshold.GetProperty("expression").GetString());
        var condition = threshold.GetProperty("conditions")[0].GetProperty("evaluator");
        Assert.Equal("gt", condition.GetProperty("type").GetString());
        Assert.Equal(0, condition.GetProperty("params")[0].GetInt32());

        var annotations = root.GetProperty("annotations");
        var summary = annotations.GetProperty("summary").GetString()!;
        Assert.Contains("{{ $labels.container }}", summary, StringComparison.Ordinal);
        Assert.Contains("{{ $labels.category }}", summary, StringComparison.Ordinal);
        Assert.Contains("{{ $values.B }}", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("{{ $value }}", summary, StringComparison.Ordinal);

        var description = annotations.GetProperty("description").GetString()!;
        Assert.Contains(PublicUrl + "explore?left=", description, StringComparison.Ordinal);
        Assert.Contains("%22datasource%22%3A%22loki%22", description, StringComparison.Ordinal);
        Assert.Contains(
            "%22range%22%3A%7B%22from%22%3A%22now-12h%22%2C%22to%22%3A%22now%22%7D",
            description,
            StringComparison.Ordinal
        );
        Assert.Contains("{{ urlquery $labels.container }}", description, StringComparison.Ordinal);
        Assert.Contains("{{ urlquery $labels.level }}", description, StringComparison.Ordinal);
        Assert.Contains("{{ urlquery $labels.category }}", description, StringComparison.Ordinal);
        Assert.Contains("{{ $values.B }}", description, StringComparison.Ordinal);
        Assert.DoesNotContain("{{ $value }}", description, StringComparison.Ordinal);
    }

    [Fact]
    public void AlertRulePayload_ПериодИзОкружения_МеняетОкноИExplore()
    {
        var result = RunScript(
            """
            import importlib.util, json, os, sys
            os.environ["MARS_LOG_ALERT_PERIOD"] = "30m"
            spec = importlib.util.spec_from_file_location("grafana_acl", sys.argv[1])
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)
            payload = mod.alert_rule_payload(
                "mars",
                "MarsLogError",
                "expr [30m]",
                "Ошибки за 30m",
            )
            print(json.dumps({
                "period": mod.LOG_ALERT_PERIOD,
                "seconds": mod.LOG_ALERT_PERIOD_SECONDS,
                "payload": payload,
            }))
            """
        );

        Assert.True(result.ExitCode == 0, result.StandardError);

        using var document = JsonDocument.Parse(result.StandardOutput);
        var root = document.RootElement;

        Assert.Equal("30m", root.GetProperty("period").GetString());
        Assert.Equal(1800, root.GetProperty("seconds").GetInt32());

        var payload = root.GetProperty("payload");
        Assert.Equal(
            1800,
            payload
                .GetProperty("data")[0]
                .GetProperty("relativeTimeRange")
                .GetProperty("from")
                .GetInt32()
        );

        var description = payload
            .GetProperty("annotations")
            .GetProperty("description")
            .GetString()!;
        Assert.Contains(
            "%22range%22%3A%7B%22from%22%3A%22now-30m%22%2C%22to%22%3A%22now%22%7D",
            description,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void ConfigureAlertmanager_Принимает201ИПроверяетВнешнийВыбор()
    {
        var result = RunScript(
            """
            import importlib.util, json, sys
            from urllib.parse import urlparse

            class Response:
                def __init__(self, status, body):
                    self.status = status
                    self._body = body
                def __enter__(self):
                    return self
                def __exit__(self, *args):
                    return False
                def read(self):
                    return self._body

            class Opener:
                def __init__(self, choice):
                    self.choice = choice
                    self.requests = []
                def open(self, req, timeout=None):
                    method = req.get_method()
                    path = urlparse(req.full_url).path
                    self.requests.append([method, path])
                    if method == "POST":
                        return Response(201, b"{}")
                    if method == "GET":
                        return Response(
                            200,
                            json.dumps({"alertmanagersChoice": self.choice}).encode(),
                        )
                    raise AssertionError(method)

            spec = importlib.util.spec_from_file_location("grafana_acl", sys.argv[1])
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)

            opener = Opener("external")
            mod.configure_alertmanager(opener)

            bad = Opener("internal")
            try:
                mod.configure_alertmanager(bad)
                bad_error = None
            except SystemExit as exc:
                bad_error = str(exc)

            print(json.dumps({"requests": opener.requests, "bad_error": bad_error}))
            """
        );

        Assert.True(result.ExitCode == 0, result.StandardError);

        using var document = JsonDocument.Parse(result.StandardOutput);
        var requests = document.RootElement.GetProperty("requests").EnumerateArray().ToList();

        Assert.Equal(2, requests.Count);
        Assert.Equal("POST", requests[0][0].GetString());
        Assert.Equal("/grafana/api/v1/ngalert/admin_config", requests[0][1].GetString());
        Assert.Equal("GET", requests[1][0].GetString());
        Assert.Equal("/grafana/api/v1/ngalert/admin_config", requests[1][1].GetString());

        var badError = document.RootElement.GetProperty("bad_error").GetString()!;
        Assert.Contains("alertmanagersChoice", badError, StringComparison.Ordinal);
        Assert.Contains("internal", badError, StringComparison.Ordinal);
    }

    [Fact]
    public void SeedAlertRules_ИщетПоПапкеИUidИОбновляетЧерезPut()
    {
        var result = RunScript(
            """
            import importlib.util, json, sys
            from urllib.parse import urlparse

            class Response:
                def __init__(self, status, body):
                    self.status = status
                    self._body = body
                def __enter__(self):
                    return self
                def __exit__(self, *args):
                    return False
                def read(self):
                    return self._body

            existing = [
                {"uid": "marslogerror", "title": "MarsLogError", "folderUID": "other-folder"},
                {"uid": "marstelegramfatallog", "title": "Old Fatal", "folderUID": "mars-folder"},
            ]

            class Opener:
                def __init__(self):
                    self.requests = []
                def open(self, req, timeout=None):
                    method = req.get_method()
                    path = urlparse(req.full_url).path
                    headers = {key.lower(): value for key, value in req.header_items()}
                    body = json.loads(req.data.decode()) if req.data else None
                    self.requests.append({
                        "method": method,
                        "path": path,
                        "headers": headers,
                        "uid": body.get("uid") if isinstance(body, dict) else None,
                    })
                    if method == "GET" and path.endswith("/api/v1/provisioning/alert-rules"):
                        return Response(200, json.dumps(existing).encode())
                    if method in ("POST", "PUT"):
                        return Response(200, b"{}")
                    raise AssertionError(method)

            class FailingOpener:
                def open(self, req, timeout=None):
                    return Response(403, json.dumps({"message": "forbidden"}).encode())

            spec = importlib.util.spec_from_file_location("grafana_acl", sys.argv[1])
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)

            opener = Opener()
            mod.seed_alert_rules(opener, "mars-folder")

            try:
                mod.existing_alert_rules(FailingOpener())
                fail_error = None
            except mod.GrafanaError as exc:
                fail_error = str(exc)

            print(json.dumps({"requests": opener.requests, "fail_error": fail_error}))
            """
        );

        Assert.True(result.ExitCode == 0, result.StandardError);

        using var document = JsonDocument.Parse(result.StandardOutput);
        var requests = document.RootElement.GetProperty("requests").EnumerateArray().ToList();
        var writes = requests
            .Where(request => request.GetProperty("method").GetString() is "POST" or "PUT")
            .ToList();

        Assert.Equal(2, writes.Count);

        var create = writes.Single(request => request.GetProperty("method").GetString() == "POST");
        Assert.Equal(
            "/grafana/api/v1/provisioning/alert-rules",
            create.GetProperty("path").GetString()
        );
        Assert.Equal("marslogerror", create.GetProperty("uid").GetString());
        Assert.Equal(
            "true",
            create.GetProperty("headers").GetProperty("x-disable-provenance").GetString()
        );

        var update = writes.Single(request => request.GetProperty("method").GetString() == "PUT");
        Assert.Equal(
            "/grafana/api/v1/provisioning/alert-rules/marstelegramfatallog",
            update.GetProperty("path").GetString()
        );
        Assert.Equal("marstelegramfatallog", update.GetProperty("uid").GetString());
        Assert.Equal(
            "true",
            update.GetProperty("headers").GetProperty("x-disable-provenance").GetString()
        );

        var failError = document.RootElement.GetProperty("fail_error").GetString()!;
        Assert.Contains("HTTP 403", failError, StringComparison.Ordinal);
        Assert.Contains("forbidden", failError, StringComparison.Ordinal);
    }

    [Fact]
    public void Request_СохраняетТело_ОшибкиGrafana()
    {
        var result = RunScript(
            """
            import importlib.util, io, json, sys
            import urllib.error

            class ErrorOpener:
                def open(self, req, timeout=None):
                    raise urllib.error.HTTPError(
                        req.full_url,
                        500,
                        "Internal Server Error",
                        {},
                        io.BytesIO(b'{"message":"grafana broke"}'),
                    )

            spec = importlib.util.spec_from_file_location("grafana_acl", sys.argv[1])
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)

            try:
                mod.request(ErrorOpener(), "GET", "/api/fail")
                error = None
            except mod.GrafanaError as exc:
                error = str(exc)

            print(json.dumps({"error": error}))
            """
        );

        Assert.True(result.ExitCode == 0, result.StandardError);

        using var document = JsonDocument.Parse(result.StandardOutput);
        var error = document.RootElement.GetProperty("error").GetString()!;

        Assert.Contains("GET /api/fail", error, StringComparison.Ordinal);
        Assert.Contains("HTTP 500", error, StringComparison.Ordinal);
        Assert.Contains("grafana broke", error, StringComparison.Ordinal);
    }

    private static ProcessResult RunScript(string harness)
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("Ни python, ни python3 не найдены — скрипт Grafana не проверяется.");
            return new ProcessResult(0, "", "");
        }

        var script = ClientUiImageWorkflowTests.FindRepositoryFile(
            "infrastructure",
            "grafana",
            "apply-folder-permissions.py"
        );
        var startInfo = new ProcessStartInfo(python.Executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in python.Prefix)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(harness);
        startInfo.ArgumentList.Add(script);
        startInfo.Environment["GRAFANA_PUBLIC_URL"] = PublicUrl;
        startInfo.Environment["GRAFANA_URL"] = "http://grafana:3000/grafana";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        using var process =
            Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Не удалось запустить {python.Executable}.");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return new ProcessResult(process.ExitCode, output, error);
    }

    private static PythonInterpreter? FindPython()
    {
        foreach (
            var candidate in new[]
            {
                new PythonInterpreter("python", Array.Empty<string>()),
                new PythonInterpreter("python3", Array.Empty<string>()),
                new PythonInterpreter("py", ["-3"]),
            }
        )
        {
            try
            {
                var startInfo = new ProcessStartInfo(candidate.Executable)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                foreach (var argument in candidate.Prefix)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                startInfo.ArgumentList.Add("--version");

                using var process = Process.Start(startInfo);

                if (process is null)
                {
                    continue;
                }

                process.WaitForExit();

                if (process.ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Кандидат не установлен — пробуем следующий.
            }
        }

        return null;
    }

    private sealed record PythonInterpreter(string Executable, string[] Prefix);

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
}
