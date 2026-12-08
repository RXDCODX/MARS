namespace MARS.Gateway.Tests;

/// <summary>
/// Проверки публикации Storybook на GitHub Pages.
/// </summary>
/// <remarks>
/// Ловушка, которую эти тесты закрывают, уже сработала на релизе v0.0.5.
/// Workflow слушал <c>release: published</c>, но релиз создаёт job <c>release</c>
/// в release-microservices.yml через <c>gh release create</c> с GITHUB_TOKEN, а
/// события от GITHUB_TOKEN не запускают workflow (исключения — только
/// workflow_dispatch и repository_dispatch). Внешне всё было зелёным: тег
/// запушен, образы собраны, релиз опубликован, — а сайт не обновлялся и в
/// истории workflow не появилось ни одного запуска.
///
/// Поэтому триггером служит <c>workflow_run</c> по завершении release-workflow:
/// его запускает пуш тега человеком, токен в цепочке не участвует.
/// </remarks>
public class StorybookPagesWorkflowTests
{
    private const string StorybookWorkflowFile = "storybook-pages.yml";

    private const string ReleaseWorkflowFile = "release-microservices.yml";

    private static string ReadStorybookWorkflow() =>
        File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                ".github",
                "workflows",
                StorybookWorkflowFile
            )
        );

    private static string ReadReleaseWorkflow() =>
        File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                ".github",
                "workflows",
                ReleaseWorkflowFile
            )
        );

    /// <summary>
    /// Имя workflow в <c>workflow_run.workflows</c> — точная строка из поля
    /// <c>name</c> релизного workflow. Опечатка или переименование релизного
    /// workflow отключают публикацию молча: workflow валиден, но не совпадает
    /// ни с одним запуском.
    /// </summary>
    [Fact]
    public void Pages_trigger_names_the_release_workflow_exactly()
    {
        var releaseName = ReadReleaseWorkflow()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .First(line => line.StartsWith("name:", StringComparison.Ordinal))["name:".Length..]
            .Trim();

        Assert.False(string.IsNullOrWhiteSpace(releaseName));

        var pages = ReadStorybookWorkflow();

        Assert.Contains($"workflows: [\"{releaseName}\"]", pages, StringComparison.Ordinal);
        Assert.Contains("types: [completed]", pages, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>release: published</c> для автодеплоя не работает: релиз создаётся
    /// GITHUB_TOKEN'ом. Вернуть этот триггер — значит снова получить молчаливый
    /// пропуск публикации.
    /// </summary>
    [Fact]
    public void Pages_trigger_does_not_rely_on_the_release_event()
    {
        var pages = ReadStorybookWorkflow();

        Assert.DoesNotContain("\n  release:", pages, StringComparison.Ordinal);
        Assert.DoesNotContain("\n    release:", pages, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>workflow_run</c> приходит на любой исход релиза, включая провал
    /// сборки образов. Публиковать сайт в этом случае нельзя.
    /// </summary>
    [Fact]
    public void Pages_job_runs_only_after_successful_release()
    {
        var pages = ReadStorybookWorkflow();

        Assert.Contains(
            "github.event.workflow_run.conclusion == 'success'",
            pages,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "github.event_name == 'workflow_dispatch'",
            pages,
            StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Событие приходит на коммит main, а публиковать нужно ровно тот коммит,
    /// который ушёл в релиз. Без явного <c>head_sha</c> сайт собирался бы из
    /// ветки, ушедшей вперёд после тега.
    /// </summary>
    [Fact]
    public void Pages_build_uses_the_released_commit()
    {
        var pages = ReadStorybookWorkflow();

        Assert.Contains(
            "ref: ${{ github.event.workflow_run.head_sha || github.sha }}",
            pages,
            StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Публикуется тот каталог, который проверил smoke: скрипт деплоя, а не
    /// inline-шаги, чтобы локальный запуск и CI шли одним путём.
    /// </summary>
    [Fact]
    public void Pages_deploy_goes_through_the_shared_script()
    {
        var pages = ReadStorybookWorkflow();

        Assert.Contains(
            "bash scripts/unix/deploy-storybook-pages.sh",
            pages,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "--dir src/MARS.ClientUi/storybook-static",
            pages,
            StringComparison.Ordinal
        );
        Assert.Contains("STORYBOOK_BASE: /MARS/", pages, StringComparison.Ordinal);
    }
}
