namespace FruitStore.Services;

public class ImageService
{
    public const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly IWebHostEnvironment _env;

    public ImageService(IWebHostEnvironment env) { _env = env; }

    /// <summary>
    /// Saves an uploaded picture and returns its public path, or null when the file isn't a
    /// real JPG / PNG / WebP of 5 MB or less. The extension comes from the file's actual
    /// content, never from the name the browser sent.
    /// </summary>
    public async Task<string?> SaveImageAsync(IFormFile? file, string folder = "products")
    {
        if (file == null || file.Length == 0 || file.Length > MaxImageBytes) return null;

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        var ext = DetectExtension(header.AsSpan(0, read));
        if (ext == null) return null;
        input.Position = 0;

        var uploadPath = Path.Combine(_env.WebRootPath, "images", folder);
        Directory.CreateDirectory(uploadPath);

        var fileName = $"{Guid.NewGuid()}{ext}";
        await using var output = new FileStream(Path.Combine(uploadPath, fileName), FileMode.CreateNew);
        await input.CopyToAsync(output);

        return $"/images/{folder}/{fileName}";
    }

    public void DeleteImage(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath)) return;

        // Only files under wwwroot/images may ever be removed, whatever the stored path says.
        var root = Path.GetFullPath(Path.Combine(_env.WebRootPath, "images")) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(_env.WebRootPath, imagePath.TrimStart('/', '\\')));
        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full)) File.Delete(full);
    }

    private static string? DetectExtension(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h.Slice(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }
}
