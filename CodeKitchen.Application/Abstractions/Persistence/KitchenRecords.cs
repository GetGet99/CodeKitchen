using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;

namespace CodeKitchen.Application.Abstractions.Persistence;

public sealed record RepositoryIdentity(string RootPath, string GitCommonDir);

public sealed record RegisteredKitchen(
    long Id,
    string Name,
    string RepositoryRoot,
    string GitCommonDir);
