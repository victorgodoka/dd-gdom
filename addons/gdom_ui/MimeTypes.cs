using System;
using System.Collections.Generic;
using System.IO;

namespace Gdom;

/// <summary>
/// Maps file extensions to the <c>Content-Type</c> served for them.
/// </summary>
internal static class MimeTypes
{
    /// <summary>
    /// The type served for an extension that is not listed.
    /// </summary>
    private const string Fallback = "application/octet-stream";

    /// <summary>
    /// Content types by file extension, with the leading dot.
    /// </summary>
    private static readonly Dictionary<string, string> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".htm"] = "text/html; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".mjs"] = "text/javascript; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".json"] = "application/json; charset=utf-8",
        [".map"] = "application/json; charset=utf-8",
        [".txt"] = "text/plain; charset=utf-8",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".ico"] = "image/x-icon",
        [".woff"] = "font/woff",
        [".woff2"] = "font/woff2",
        [".ttf"] = "font/ttf",
        [".otf"] = "font/otf",
        [".mp3"] = "audio/mpeg",
        [".ogg"] = "audio/ogg",
        [".wav"] = "audio/wav",
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
        [".wasm"] = "application/wasm",
    };

    /// <summary>
    /// Gets the content type for a file path.
    /// </summary>
    /// <param name="path">The file path or name.</param>
    /// <returns>The content type, or <c>application/octet-stream</c> for unknown extensions.</returns>
    public static string For(string path) => ByExtension.GetValueOrDefault(Path.GetExtension(path), Fallback);
}
