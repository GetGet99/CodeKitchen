namespace CodeKitchen.Contracts.Git;

public sealed record RemoteRef(string Remote, string Branch)
{
    public string FullName => $"{Remote}/{Branch}";
}

public sealed record RefCatalog(
    IReadOnlyList<string> LocalBranches,
    IReadOnlyList<RemoteRef> RemoteBranches,
    string? DefaultBaseRef,
    string? SuggestedDefaultRef);
