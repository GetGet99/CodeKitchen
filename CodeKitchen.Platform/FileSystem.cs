using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class FileSystem : IFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public void CreateDirectory(string path)
    {
        if (path.Length > 0 && !Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
    }

    public void DeleteDirectory(string path, bool recursive)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive);
        }
    }

    public void MoveFile(string source, string destination) => File.Move(source, destination);

    public string CanonicalizePath(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public string GetFullPath(string path) => Path.GetFullPath(path);

    public bool IsPathUnder(string path, string root)
    {
        var fullPath = CanonicalizePath(path);
        var fullRoot = CanonicalizePath(root);
        if (OperatingSystem.IsWindows())
        {
            fullPath = fullPath.ToLowerInvariant();
            fullRoot = fullRoot.ToLowerInvariant();
        }

        return fullPath.Equals(fullRoot, StringComparison.Ordinal) ||
               fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
