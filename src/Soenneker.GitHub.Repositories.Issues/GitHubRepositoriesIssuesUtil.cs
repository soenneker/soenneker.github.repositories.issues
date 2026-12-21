using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.GitHub.ClientUtil.Abstract;
using Soenneker.GitHub.OpenApiClient;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Issues;
using Soenneker.GitHub.OpenApiClient.Models;
using Soenneker.GitHub.Repositories.Abstract;
using Soenneker.GitHub.Repositories.Issues.Abstract;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.GitHub.Repositories.Issues;

/// <inheritdoc cref="IGitHubRepositoriesIssuesUtil" />
public sealed class GitHubRepositoriesIssuesUtil : IGitHubRepositoriesIssuesUtil
{
    private const int _pageSize = 100;
    private readonly ILogger<GitHubRepositoriesIssuesUtil> _logger;
    private readonly IGitHubOpenApiClientUtil _gitHubClientUtil;
    private readonly IGitHubRepositoriesUtil _gitHubRepositoriesUtil;

    public GitHubRepositoriesIssuesUtil(ILogger<GitHubRepositoriesIssuesUtil> logger, IGitHubOpenApiClientUtil gitHubClientUtil,
        IGitHubRepositoriesUtil gitHubRepositoriesUtil)
    {
        _logger = logger;
        _gitHubClientUtil = gitHubClientUtil;
        _gitHubRepositoriesUtil = gitHubRepositoriesUtil;
    }

    public async ValueTask<List<Issue>> GetAll(string owner, string name, bool includeDependencyIssues = true, CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        return await ReadIssues(client.Repos[owner][name].Issues, includeDependencyIssues, null, cancellationToken).NoSync() ?? [];
    }

    private static async ValueTask<List<Issue>?> ReadIssues(IssuesRequestBuilder endpoint, bool includeDependencyIssues, List<Issue>? allIssues,
        CancellationToken cancellationToken)
    {
        var page = 1;
        Action<RequestConfiguration<IssuesRequestBuilder.IssuesRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.State = IssuesListForRepoStateParameter.Open;
            config.QueryParameters.PerPage = _pageSize;
            config.QueryParameters.Page = page;
        };

        while (true)
        {
            List<Issue>? issues = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();
            if (issues is not { Count: > 0 }) break;

            // Pull requests and dependency issues still count toward the API page size.
            int pageCount = issues.Count;
            issues.RemoveAll(includeDependencyIssues
                ? static issue => issue.PullRequest != null
                : static issue => !ShouldInclude(issue, false));
            if (issues.Count != 0)
            {
                if (allIssues == null) allIssues = issues;
                else allIssues.AddRange(issues);
            }

            if (pageCount < _pageSize || cancellationToken.IsCancellationRequested) break;
            page++;
        }

        return allIssues;
    }

    public async ValueTask<List<Issue>?> GetAllForOwner(string owner, bool includeDependencyIssues = true, DateTime? startAt = null, DateTime? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();

        if (repositories.Count == 0)
            return null;

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();
        var ownerRepos = client.Repos[owner];
        List<Issue>? result = null;

        foreach (MinimalRepository repo in repositories)
        {
            if (repo.Name is not { Length: > 0 } repoName)
                continue;

            result = await ReadIssues(ownerRepos[repoName].Issues, includeDependencyIssues, result, cancellationToken).NoSync();
        }

        return result;
    }

    public async ValueTask LogAll(string owner, string name, bool includeDependencyIssues = true, CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        await LogIssues(client.Repos[owner][name].Issues, name, includeDependencyIssues, cancellationToken).NoSync();
    }

    private async ValueTask LogIssues(IssuesRequestBuilder endpoint, string name, bool includeDependencyIssues, CancellationToken cancellationToken)
    {
        var page = 1;
        Action<RequestConfiguration<IssuesRequestBuilder.IssuesRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.State = IssuesListForRepoStateParameter.Open;
            config.QueryParameters.PerPage = _pageSize;
            config.QueryParameters.Page = page;
        };

        while (true)
        {
            List<Issue>? issues = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();
            if (issues is not { Count: > 0 })
                return;

            foreach (Issue issue in issues)
            {
                if (ShouldInclude(issue, includeDependencyIssues))
                    GitHubRepositoriesIssuesLog.Issue(_logger, name, issue.Title, issue.UpdatedAt, null);
            }

            if (issues.Count < _pageSize || cancellationToken.IsCancellationRequested)
                return;

            page++;
        }
    }

    public async ValueTask LogAllForOwner(string owner, bool includeDependencyIssues = true, DateTime? startAt = null, DateTime? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();

        if (repositories.Count == 0)
            return;

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        var ownerRepos = client.Repos[owner];
        foreach (MinimalRepository repo in repositories)
        {
            if (repo.Name is { Length: > 0 } name)
                await LogIssues(ownerRepos[name].Issues, name, includeDependencyIssues, cancellationToken).NoSync();
        }
    }

    private static bool ShouldInclude(Issue issue, bool includeDependencyIssues)
    {
        if (issue.PullRequest != null)
            return false;

        return includeDependencyIssues || issue.Title?.Contains("Update dependency", StringComparison.OrdinalIgnoreCase) != true;
    }
}
