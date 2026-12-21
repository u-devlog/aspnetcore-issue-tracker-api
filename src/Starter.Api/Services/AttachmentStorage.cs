using System.Text;
using FluentValidation;
using Starter.Api.Common.Exceptions;

namespace Starter.Api.Services;

public sealed class AttachmentStorage(IConfiguration config, ILogger<AttachmentStorage> logger)
{
    public const long MaxFileSize = 10 * 1024 * 1024;
    public const long MaxRequestSize = MaxFileSize + 1024 * 1024;

    private readonly string directory = Path.GetFullPath(config["Attachments:Directory"] ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create), "IssueTracker", "Attachments"));

    private string Location(Guid id) => Path.Combine(directory, id.ToString("N"));

    public static string FileName(string supplied)
    {
        var name = Path.GetFileName(supplied.Replace('\\', '/')).Trim();
        if (name.Length is < 1 or > 255 || name.Any(char.IsControl))
            throw new ValidationException("Invalid file name.");
        return name;
    }

    public async Task<string> SaveAsync(Guid id, IFormFile file, string name)
    {
        if (file.Length is < 1 or > MaxFileSize)
            throw new ValidationException("File size must be between 1 byte and 10 MB.");

        var extension = Path.GetExtension(name).ToLowerInvariant();
        using var input = file.OpenReadStream();
        var bytes = new byte[checked((int)file.Length)];
        await input.ReadExactlyAsync(bytes);
        var contentType = extension switch
        {
            ".png" when bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) => "image/png",
            ".jpg" or ".jpeg" when bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) => "image/jpeg",
            ".pdf" when bytes.AsSpan().StartsWith("%PDF-"u8) => "application/pdf",
            ".txt" when IsText(bytes) => "text/plain",
            _ => throw new ValidationException("Allowed file types are PNG, JPG, PDF and UTF-8 TXT.")
        };

        Directory.CreateDirectory(directory);
        var path = Location(id);
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            await using (output)
                await output.WriteAsync(bytes);
        }
        catch
        {
            Delete(id);
            throw;
        }
        return contentType;
    }

    private static bool IsText(byte[] bytes)
    {
        try
        {
            var text = new UTF8Encoding(false, true).GetString(bytes);
            return !text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));
        }
        catch (DecoderFallbackException) { return false; }
    }

    public Stream Open(Guid id)
    {
        try { return new FileStream(Location(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
        catch (FileNotFoundException) { throw new NotFoundException(); }
        catch (DirectoryNotFoundException) { throw new NotFoundException(); }
    }

    public void Delete(Guid id)
    {
        try { File.Delete(Location(id)); }
        catch (IOException ex) { logger.LogWarning(ex, "Attachment file cleanup failed {AttachmentId}", id); }
        catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Attachment file cleanup failed {AttachmentId}", id); }
    }
}
