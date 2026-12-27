namespace Stunstick.Core.Vpk;

/// <summary>
/// Converts between a file path and the extension, folder, and name that a VPK directory tree stores separately.
/// An empty string ends a list in the tree, so Valve writes a single space for "no extension" and "no folder".
/// </summary>
internal static class VpkEntryPath
{
	private const string None = " ";

	public static string Combine(string directory, string fileName, string extension)
	{
		var file = extension == None ? fileName : $"{fileName}.{extension}";
		return directory == None ? file : $"{directory.Replace('\\', '/')}/{file}";
	}

	public static (string Directory, string FileName, string Extension) Split(string normalizedPath)
	{
		var lastSlash = normalizedPath.LastIndexOf('/');
		var directory = lastSlash > 0 ? normalizedPath[..lastSlash] : None;
		var file = normalizedPath[(lastSlash + 1)..];

		// Names such as ".hidden" and "name." have no extension that could be stored on its own.
		var lastDot = file.LastIndexOf('.');
		return lastDot <= 0 || lastDot == file.Length - 1
			? (directory, file, None)
			: (directory, file[..lastDot], file[(lastDot + 1)..]);
	}
}
