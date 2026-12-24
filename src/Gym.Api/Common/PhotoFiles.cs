using Gym.Application.Common.Files;

using Microsoft.Net.Http.Headers;

namespace Gym.Api.Common;

/// <summary>What every photo endpoint shares: a product's (16.3), the showcase's (16.4) and a trainer's (14.1).</summary>
internal static class PhotoFiles
{
    /// <summary>A little above the 10 MB a photo may be, for the form's own bytes.</summary>
    public const long RequestLimit = IImageProcessor.MaxUploadBytes + (512 * 1024);

    /// <summary>
    /// The stored WebP file. A photo's id never gets other bytes, so a browser may keep it for a
    /// year, and a second visit asks for none.
    /// </summary>
    public static IResult Webp(Stream stream, HttpResponse response)
    {
        response.Headers[HeaderNames.CacheControl] = "public, max-age=31536000, immutable";
        return Results.File(stream, "image/webp");
    }
}
