namespace Stunstick.App.Pack;

/// <summary>Files that Finder and Windows Explorer leave in folders, which never belong in a game package.</summary>
internal static class SystemMetadataFiles
{
	public static bool Contains(string path)
	{
		var name = Path.GetFileName(path);
		return name.Equals(".DS_Store", StringComparison.OrdinalIgnoreCase)
			|| name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)
			|| name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
			|| name.StartsWith("._", StringComparison.Ordinal);
	}
}
