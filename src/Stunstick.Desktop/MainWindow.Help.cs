using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App;
using System.Runtime.InteropServices;

namespace Stunstick.Desktop;

// The Help and About tabs.
public sealed partial class MainWindow
{
	private void InitializeHelpAndAbout()
	{
		try
		{
			GetRequiredControl<TextBox>("HelpSettingsPathTextBox").Text = GetSettingsPath();

			GetRequiredControl<TextBlock>("AboutVersionTextBlock").Text = $"Version {AppInfo.Version}";
			GetRequiredControl<TextBlock>("AboutCreditTextBlock").Text = AppInfo.Credit;
		}
		catch
		{
		}
	}

	private void OnHelpOpenSettingsFileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var settingsPath = GetSettingsPath();
			if (!File.Exists(settingsPath))
			{
				SaveSettings();
			}

			TryOpenFile(settingsPath);
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnHelpOpenTutorialClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/groups/CrowbarTool/discussions/1/340412122422375600/");
	}

	private void OnHelpOpenContentsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/groups/CrowbarTool/discussions/1");
	}

	private void OnHelpOpenIndexClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/groups/CrowbarTool/discussions/");
	}

	private void OnHelpOpenTipsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/groups/CrowbarTool/discussions/1/340412122422375600/");
	}

	private void OnHelpOpenGuideClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/sharedfiles/filedetails/?id=504080023");
	}

	private void OnHelpOpenFaqClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("FAQ.md", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/FAQ.md");
	}

	private void OnHelpOpenIssuesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://github.com/programmer1o1/Stunstick/issues");
	}

	private void OnHelpOpenChangelogClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("CHANGELOG.md", webUrl: "https://github.com/programmer1o1/Stunstick/releases");
	}

	private void OnHelpOpenRepoClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://github.com/programmer1o1/Stunstick");
	}

	private async void OnHelpCopyLogClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var logText = GetLogText();
		await CopyToClipboardAsync(logText, "Copied log to clipboard.");
	}

	private async void OnHelpSaveLogClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var logText = GetLogText();
			var path = await BrowseSaveFileAsync(
				"Save log",
				new[]
				{
					new FilePickerFileType("Text") { Patterns = new[] { "*.txt" } },
					new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
				},
				defaultExtension: "txt",
				suggestedFileName: $"stunstick-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}

			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, logText);
			AppendLog($"Saved log to: {path}");
			TryOpenFile(path);
		}
		catch (Exception ex)
		{
			AppendLog($"Save log failed: {ex.Message}");
		}
	}

	private async void OnHelpCopyVersionInfoClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var info = GetVersionInfoSummary();
		await CopyToClipboardAsync(info, "Copied version info.");
	}

	private void OnHelpOpenWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var folder = GetText("OptionsWorkFolderTextBox");
			if (string.IsNullOrWhiteSpace(folder))
			{
				folder = GetDefaultStunstickDocumentsFolder();
			}

			if (string.IsNullOrWhiteSpace(folder))
			{
				AppendLog("Work folder is not set.");
				return;
			}

			Directory.CreateDirectory(folder);
			TryOpenFolder(folder);
		}
		catch (Exception ex)
		{
			AppendLog($"Open work folder failed: {ex.Message}");
		}
	}

	private void OnHelpOpenReadmeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("README.md", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/README.md");
	}

	private void OnHelpOpenCrossPlatformClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("CROSS_PLATFORM.md", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/CROSS_PLATFORM.md");
	}

	private void OnHelpOpenParityClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("parity.md", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/parity.md");
	}

	private void OnHelpOpenCliDocsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("CROSS_PLATFORM.md", "README.md", "https://github.com/programmer1o1/Stunstick/blob/master/CROSS_PLATFORM.md#cli");
	}

	private void OnHelpOpenSettingsFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var settingsPath = GetSettingsPath();
			var settingsDir = Path.GetDirectoryName(settingsPath);
			if (string.IsNullOrWhiteSpace(settingsDir))
			{
				return;
			}

			Directory.CreateDirectory(settingsDir);
			TryOpenFolder(settingsDir);
		}
		catch (Exception ex)
		{
			AppendError(ex);
			}
		}

	private async void OnHelpCopySettingsPathClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await CopyToClipboardAsync(GetSettingsPath(), "Copied settings path.");
	}

	private async Task CopyToClipboardAsync(string? text, string successMessage)
	{
		if (string.IsNullOrEmpty(text))
		{
			AppendLog("Nothing to copy.");
			return;
		}

		try
		{
			var topLevel = TopLevel.GetTopLevel(this);
			if (topLevel?.Clipboard is null)
			{
				AppendLog("Clipboard unavailable on this platform.");
				return;
			}

			await topLevel.Clipboard.SetTextAsync(text);
			AppendLog(successMessage);
		}
		catch (Exception ex)
		{
			AppendLog($"Clipboard error: {ex.Message}");
		}
	}

	private string GetVersionInfoSummary()
	{
		var os = RuntimeInformation.OSDescription;
		var framework = RuntimeInformation.FrameworkDescription;
		var arch = RuntimeInformation.ProcessArchitecture.ToString();
		return $"Stunstick {AppInfo.Version} — {framework} — {os} — {arch}";
	}

	private void OnAboutOpenLicenseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("LICENSE.txt", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/LICENSE.txt");
	}

	private void OnAboutOpenNoticesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenHelpResource("THIRD-PARTY-NOTICES.md", webUrl: "https://github.com/programmer1o1/Stunstick/blob/master/THIRD-PARTY-NOTICES.md");
	}

	private void OnAboutOpenCrowbarClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		OpenUrl("https://steamcommunity.com/groups/CrowbarTool");
	}

	private void OpenHelpResource(string? relativePath, string? fallbackRelativePath = null, string? webUrl = null)
	{
		try
		{
			var candidates = new List<string>();

			void AddCandidate(string? basePath, string? rel)
			{
				if (string.IsNullOrWhiteSpace(basePath) || string.IsNullOrWhiteSpace(rel))
				{
					return;
				}

				try
				{
					candidates.Add(Path.GetFullPath(Path.Combine(basePath, rel)));
				}
				catch
				{
				}
			}

			AddCandidate(AppInfo.ResourceDirectory, relativePath);
			AddCandidate(Environment.CurrentDirectory, relativePath);
			AddCandidate(AppInfo.ResourceDirectory, fallbackRelativePath);
			AddCandidate(Environment.CurrentDirectory, fallbackRelativePath);

			foreach (var candidate in candidates)
			{
				if (File.Exists(candidate))
				{
					TryOpenFile(candidate);
					return;
				}
			}

			if (!string.IsNullOrWhiteSpace(webUrl))
			{
				OpenUrl(webUrl!);
			}
			else
			{
				AppendLog("Help file not found.");
			}
		}
		catch (Exception ex)
		{
			AppendLog($"Help open failed: {ex.Message}");
		}
	}
}
