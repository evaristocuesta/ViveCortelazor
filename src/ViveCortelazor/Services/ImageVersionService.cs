using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace ViveCortelazor.Services;

public class ImageVersionService
{
    private readonly IWebHostEnvironment _environment;
    private readonly ConcurrentDictionary<string, string> _versions = new(StringComparer.OrdinalIgnoreCase);

    public ImageVersionService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public string VersionedUrl(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return imagePath ?? string.Empty;
        }

        string path = imagePath;
        int queryIndex = path.IndexOf('?');
        if (queryIndex >= 0)
        {
            path = path[..queryIndex];
        }

        if (!path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
        {
            return imagePath;
        }

        string? physicalPath = GetPhysicalPath(path);
        if (physicalPath is null || !File.Exists(physicalPath))
        {
            return imagePath;
        }

        string version = _versions.GetOrAdd(path, _ => ComputeVersion(physicalPath));
        return $"{path}?v={version}";
    }

    private string? GetPhysicalPath(string imagePath)
    {
        string webRoot = string.IsNullOrEmpty(_environment.WebRootPath)
            ? Path.Combine(_environment.ContentRootPath, "wwwroot")
            : _environment.WebRootPath;

        string fullWebRoot = Path.GetFullPath(webRoot);
        string candidate = Path.GetFullPath(Path.Combine(fullWebRoot, imagePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));

        if (!candidate.StartsWith(fullWebRoot, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return candidate;
    }

    private static string ComputeVersion(string physicalPath)
    {
        using FileStream stream = File.OpenRead(physicalPath);
        byte[] hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash)[..12].ToLowerInvariant();
    }
}
