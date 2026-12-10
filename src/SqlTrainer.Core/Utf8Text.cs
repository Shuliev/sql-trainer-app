using System.Text;

namespace SqlTrainer.Core;

/// <summary>Decodes the text files of a database package: UTF-8 only, no guessing.</summary>
public static class Utf8Text
{
    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Decodes <paramref name="bytes"/> as UTF-8 and drops a leading byte order mark.</summary>
    /// <exception cref="InvalidDatabasePackageException">The bytes aren't valid UTF-8; the message is meant for the user.</exception>
    public static string Decode(byte[] bytes, string fileName)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(fileName);

        try
        {
            return _strictUtf8.GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDatabasePackageException($"Die Datei \"{fileName}\" ist nicht UTF-8-kodiert.", ex);
        }
    }
}
