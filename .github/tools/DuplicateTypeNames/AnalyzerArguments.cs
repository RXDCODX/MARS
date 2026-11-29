internal sealed record AnalyzerArguments(
    string? BaseSha,
    int? MaxFilesToDisplay,
    bool WriteBaseline
);
