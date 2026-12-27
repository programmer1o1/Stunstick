namespace Stunstick.App.Unpack;

/// <summary>Turns paths stored in a package into file paths that are safe to write.</summary>
internal static class PackageOutputPath
{
	/// <summary>Creates the output folder and returns its full path, ending with a separator.</summary>
	public static string PrepareRoot(string outputDirectory)
	{
		Directory.CreateDirectory(outputDirectory);
		var fullPath = Path.GetFullPath(outputDirectory);
		return Path.EndsInDirectorySeparator(fullPath) ? fullPath : fullPath + Path.DirectorySeparatorChar;
	}

	/// <summary>Resolves a packaged path inside <paramref name="outputRoot"/>, which must come from <see cref="PrepareRoot"/>.</summary>
	/// <exception cref="InvalidDataException">The path points outside the output folder.</exception>
	public static string Resolve(string outputRoot, string relativePath, bool keepFullPath)
	{
		// Packages made on Windows can use backslashes, which are ordinary characters in names on macOS and Linux.
		var normalized = relativePath.Replace('\\', '/');
		if (!keepFullPath)
		{
			normalized = normalized[(normalized.LastIndexOf('/') + 1)..];
		}

		normalized = normalized.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
		var candidate = Path.GetFullPath(Path.Combine(outputRoot, normalized));

		var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		if (candidate.Length <= outputRoot.Length || !candidate.StartsWith(outputRoot, comparison))
		{
			throw new InvalidDataException($"Refusing to write outside output directory: \"{relativePath}\".");
		}

		return candidate;
	}
}
