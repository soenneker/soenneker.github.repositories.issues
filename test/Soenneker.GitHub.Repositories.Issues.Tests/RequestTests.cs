using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;

namespace Soenneker.GitHub.Repositories.Issues.Tests;

public sealed class RequestTests
{
    [Test]
    public async Task Pagination_uses_unfiltered_page_size(CancellationToken cancellationToken)
    {
        string first = "[" + string.Join(",", Enumerable.Repeat("""{"title":"Update dependency x"}""", 100)) + "]";
        using var client = new LocalGitHubClient(request => request.RequestUri!.Query.Contains("page=2", StringComparison.Ordinal)
            ? """[{"title":"keep"},{"title":"pull","pull_request":{"url":"test"}}]"""
            : first);
        var util = new GitHubRepositoriesIssuesUtil(NullLogger<GitHubRepositoriesIssuesUtil>.Instance, client, null!);
        var result = await util.GetAll("owner", "repo", false, cancellationToken);
        if (client.Calls != 2 || result.Count != 1 || result[0].Title != "keep")
            throw new InvalidOperationException("Unexpected issue filtering or request count.");

        await util.LogAll("owner", "repo", false, cancellationToken);
        if (client.Calls != 4)
            throw new InvalidOperationException("Logging should stop on the short page.");
    }
}
