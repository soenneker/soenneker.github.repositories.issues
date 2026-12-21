using Microsoft.Extensions.Logging;
using System;

namespace Soenneker.GitHub.Repositories.Issues;

internal static class GitHubRepositoriesIssuesLog
{
    internal static readonly Action<ILogger, string?, string?, DateTimeOffset?, Exception?> Issue =
        LoggerMessage.Define<string?, string?, DateTimeOffset?>(LogLevel.Information, default, "{repo}: title: {title}, updated at: {opened}");
}
