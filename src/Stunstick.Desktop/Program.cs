using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Stunstick.App.Workshop;
using Stunstick.SteamPipe;

namespace Stunstick.Desktop;

internal sealed class Program
{
	[STAThread]
	public static int Main(string[] args)
	{
		if (args.FirstOrDefault() == SteamPipeClient.HelperArgument)
		{
			return SteamPipeProgram.Main(args[1..]).GetAwaiter().GetResult();
		}

		if (OperatingSystem.IsMacOS())
		{
			AddCommonToolFoldersToPath();
		}

		if (DesktopSettings.ReadSingleInstanceEnabled() && !SingleInstanceIpc.TryStartOrForward(args))
		{
			return 0;
		}

		var builder = BuildAvaloniaApp();
		var exitCode = builder.StartWithClassicDesktopLifetime(args);

		SingleInstanceIpc.Stop();
		return exitCode;
	}

	/// <summary>Finder starts apps without the folders where Homebrew and others install Wine and SteamCMD.</summary>
	private static void AddCommonToolFoldersToPath()
	{
		var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
		var folders = path.Split(':', StringSplitOptions.RemoveEmptyEntries);
		Environment.SetEnvironmentVariable("PATH", string.Join(':', folders.Union(["/opt/homebrew/bin", "/usr/local/bin"])));
	}

	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder
			.Configure<App>()
			.UsePlatformDetect()
			.LogToTrace();
	}
}
