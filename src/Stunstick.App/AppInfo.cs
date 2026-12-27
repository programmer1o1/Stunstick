using System.Reflection;

namespace Stunstick.App;

/// <summary>What the desktop app and the command line say about themselves.</summary>
public static class AppInfo
{
	/// <summary>The license of Crowbar asks for this credit.</summary>
	public const string Credit = "Based on Crowbar by ZeqMacaw. Modified by programmer1o1.";

	/// <summary>The release version, such as "0.3.0-experimental".</summary>
	public static string Version { get; } = GetVersion();

	/// <summary>The folder with the documents and tools that come with Stunstick.</summary>
	public static string ResourceDirectory { get; } = GetResourceDirectory(AppContext.BaseDirectory);

	internal static string GetResourceDirectory(string baseDirectory)
	{
		// A macOS app may hold only programs beside its executable. Its other files are in Contents/Resources.
		var programs = Path.TrimEndingDirectorySeparator(baseDirectory);
		var contents = Path.GetDirectoryName(programs);
		return Path.GetFileName(programs) == "MacOS" && Path.GetFileName(contents) == "Contents"
			? Path.Combine(contents!, "Resources")
			: baseDirectory;
	}

	private static string GetVersion()
	{
		var version = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

		// The build adds the commit after a plus sign.
		return version?.Split('+')[0] ?? "unknown";
	}

	/// <summary>The message of an error, including the file it is about.</summary>
	public static string Describe(Exception exception)
	{
		return exception is FileNotFoundException { FileName: { Length: > 0 } fileName } && !exception.Message.Contains(fileName, StringComparison.Ordinal)
			? $"{exception.Message.TrimEnd('.')}: \"{fileName}\"."
			: exception.Message;
	}
}
