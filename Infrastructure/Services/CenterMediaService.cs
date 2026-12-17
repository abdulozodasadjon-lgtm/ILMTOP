using ILMTOP.Application.Common;
using ILMTOP.Application.Interfaces;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class UploadOptions
{
    public const string PublicPrefix = "/uploads/";
    public required string RootPath { get; init; }
    public long MaxPhotoBytes { get; init; } = 3 * 1024 * 1024;
}

/// <summary>
/// Сохраняет фото центра на диск. Тип файла определяется по сигнатуре (а не по имени или Content-Type),
/// имя генерируется сервером — пользователь не влияет на путь.
/// </summary>
public sealed class CenterMediaService(AppDbContext db, UploadOptions options) : ICenterMediaService
{
    public async Task<ServiceResult> SavePhotoAsync(
        Guid ownerId,
        string centerId,
        Stream content,
        long length,
        CancellationToken cancellationToken)
    {
        var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == centerId && item.OwnerId == ownerId, cancellationToken);
        if (center is null)
            return ServiceResult.NotFound();
        if (length <= 0)
            return ServiceResult.BadRequest("Выберите файл с фотографией");
        if (length > options.MaxPhotoBytes)
            return ServiceResult.BadRequest($"Фото должно быть не больше {options.MaxPhotoBytes / 1024 / 1024} МБ");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > options.MaxPhotoBytes)
            return ServiceResult.BadRequest($"Фото должно быть не больше {options.MaxPhotoBytes / 1024 / 1024} МБ");
        var extension = DetectImageExtension(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        if (extension is null)
            return ServiceResult.BadRequest("Поддерживаются только JPEG, PNG и WebP");

        Directory.CreateDirectory(options.RootPath);
        var fileName = $"center-{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(options.RootPath, fileName);
        await File.WriteAllBytesAsync(fullPath, buffer.ToArray(), cancellationToken);

        var previous = center.Image;
        center.Image = UploadOptions.PublicPrefix + fileName;
        await db.SaveChangesAsync(cancellationToken);
        DeleteLocalFile(previous);
        return ServiceResult.Ok(new { image = center.Image });
    }

    public async Task<ServiceResult> DeletePhotoAsync(Guid ownerId, string centerId, CancellationToken cancellationToken)
    {
        var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == centerId && item.OwnerId == ownerId, cancellationToken);
        if (center is null)
            return ServiceResult.NotFound();
        var previous = center.Image;
        center.Image = string.Empty;
        await db.SaveChangesAsync(cancellationToken);
        DeleteLocalFile(previous);
        return ServiceResult.NoContent();
    }

    private void DeleteLocalFile(string? publicPath)
    {
        if (string.IsNullOrEmpty(publicPath) || !publicPath.StartsWith(UploadOptions.PublicPrefix, StringComparison.Ordinal))
            return;
        var name = Path.GetFileName(publicPath);
        var fullPath = Path.Combine(options.RootPath, name);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    internal static string? DetectImageExtension(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return ".jpg";
        if (data.Length >= 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return ".png";
        if (data.Length >= 12 &&
            data[..4].SequenceEqual("RIFF"u8) &&
            data[8..12].SequenceEqual("WEBP"u8))
            return ".webp";
        return null;
    }
}
