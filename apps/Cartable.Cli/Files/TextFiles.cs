using System.Text;
using Cartable.Cli.Localization;

namespace Cartable.Cli.Files;

/// <summary>How the command reads a text file, a source or an <c>.editorconfig</c>, and says why it could not.</summary>
internal static class TextFiles
{
    static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// The text of a UTF-8 file. A byte that is not UTF-8 refuses the file rather than become U+FFFD, which a rewrite
    /// would save in place of the original bytes. A UTF-8 byte order mark is read, and is not part of the text.
    /// </summary>
    /// <exception cref="DecoderFallbackException">The file is not UTF-8.</exception>
    public static string ReadUtf8(string path)
    {
        ReadOnlySpan<byte> byteOrderMark = [0xEF, 0xBB, 0xBF];
        var bytes = File.ReadAllBytes(path).AsSpan();
        return StrictUtf8.GetString(bytes.StartsWith(byteOrderMark) ? bytes[byteOrderMark.Length..] : bytes);
    }

    /// <summary>Why a file could not be read or written, in the language of the user rather than in the English of .NET.</summary>
    public static UiText Reason(Exception exception) =>
        exception switch
        {
            UnauthorizedAccessException => UiText.FmtAccessDenied,
            FileNotFoundException or DirectoryNotFoundException => UiText.FmtNotFound,
            // ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION, which .NET also gives for a file locked on Unix.
            IOException { HResult: var result } when (result & 0xFFFF) is 32 or 33 => UiText.FmtInUse,
            _ => UiText.FmtIoError,
        };
}
