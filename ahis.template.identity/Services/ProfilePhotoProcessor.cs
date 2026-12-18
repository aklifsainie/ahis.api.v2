using System.Buffers.Binary;
using SkiaSharp;

namespace ahis.template.identity.Services;

internal static class ProfilePhotoProcessor
{
    internal const int MaxBytes = 2 * 1024 * 1024;
    private static readonly SemaphoreSlim Slots = new(2);

    internal static async Task<byte[]?> NormalizeAsync(byte[] bytes, CancellationToken ct, bool thumbnail = false)
    {
        await Slots.WaitAsync(ct);
        try { return Normalize(bytes, thumbnail); }
        finally { Slots.Release(); }
    }

    private static byte[]? Normalize(byte[] bytes, bool thumbnail)
    {
        if (bytes.Length is 0 or > MaxBytes) return null;
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;
        var w = codec.Info.Width;
        var h = codec.Info.Height;
        if (w is < 1 or > 4096 || h is < 1 or > 4096 || w * h > 12_000_000)
            return null;

        if (codec.EncodedFormat == SKEncodedImageFormat.Png)
        {
            if (!IsStillPng(bytes)) return null;
        }
        else if (codec.EncodedFormat != SKEncodedImageFormat.Jpeg ||
                 bytes[^2] != 0xff || bytes[^1] != 0xd9) return null;
        if (codec.FrameCount > 1) return null;

        using var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;

        var size = thumbnail ? 96 : 256;
        using var target = new SKBitmap(size, size);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.White);
        canvas.Translate(size / 2f, size / 2f);
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.RotateDegrees(-90); break;
        }
        canvas.Scale((float)size / Math.Min(w, h));
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, -w / 2f, -h / 2f, new SKSamplingOptions(SKFilterMode.Linear));
        if (thumbnail)
        {
            for (var quality = 88; quality >= 40; quality -= 12)
            {
                using var preview = target.Encode(SKEncodedImageFormat.Jpeg, quality);
                if (preview is { Size: > 0 and <= 32768 }) return preview.ToArray();
            }
            return null;
        }

        using var jpeg = target.Encode(SKEncodedImageFormat.Jpeg, 88);
        return jpeg is not null && jpeg.Size <= 256 * 1024 ? jpeg.ToArray() : null;
    }

    // Some codecs expose only the first frame of an animated PNG.
    private static bool IsStillPng(ReadOnlySpan<byte> bytes)
    {
        bytes = bytes[8..];
        while (bytes.Length >= 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes);
            if (length > bytes.Length - 12) return false;
            var type = bytes.Slice(4, 4);
            if (type.SequenceEqual("acTL"u8)) return false;
            if (type.SequenceEqual("IEND"u8)) return length == 0 && bytes.Length == 12;
            bytes = bytes[(12 + (int)length)..];
        }
        return false;
    }
}
