using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stunstick.App;
using Stunstick.App.Progress;
using Stunstick.App.Toolchain;
using Stunstick.App.Unpack;
using Stunstick.App.Viewer;
using System.Diagnostics;

namespace Stunstick.Desktop;

public sealed partial class MainWindow : Window
{
	private readonly StunstickApplication app = new(new ToolchainLauncher(new SystemProcessLauncher()));
	private CancellationTokenSource? operationCancellation;
	private CancellationTokenSource? packSkipCurrentFolderCancellation;
	private int operationProgressVersion;
	private const int MaxLogLength = 1_000_000;
	private readonly System.Text.StringBuilder pendingLog = new();
	private string? latestLogMessage;
	private IReadOnlyList<PackageEntry>? unpackEntries;
	private IReadOnlyList<PackageEntry>? unpackFilteredEntries;
	private readonly List<string> unpackSavedSearches = new();
	private bool isUnpackSavedSearchesSyncing;
	private IReadOnlyList<ToolchainPresetListItem> toolchainAllPresets = Array.Empty<ToolchainPresetListItem>();
	private readonly List<ToolchainPresetOverrides> toolchainOverrides = new();
	private readonly List<ToolchainCustomPreset> toolchainCustomPresets = new();
	private readonly List<string> toolchainLibraryRoots = new();
	private readonly List<ToolchainMacro> toolchainMacros = new();
	private uint? toolchainSelectedAppId;
	private string? toolchainSelectedCustomId;
	private string? lastDecompileQcPath;
	private string? lastCompileOutputMdlPath;
	private bool enableGlobalDropRouting = true;
	private int dropMdlActionIndex;
	private int dropPackageActionIndex;
	private int dropFolderActionIndex;
	private int dropQcActionIndex;
	private bool isLoadingSettings = true;
	private string? lastWorkshopDownloadOutputPath;
	private bool isWorkshopDownloadUiSyncing;
	private ulong? lastWorkshopPublishPublishedFileId;
	private readonly List<WorkshopPublishDraft> workshopPublishDrafts = new();
	private string? workshopPublishSelectedDraftId;
	private bool isWorkshopPublishDraftFormLoading;
	private bool isWorkshopPublishGmodTagEnforcingLimit;
	private bool isWorkshopPublishTagPresetsSyncing;
	private uint? workshopPublishTagPresetsForAppId;
	private bool isWorkshopPublishGamePresetSyncing;
	private uint? workshopPublishSelectedAppId;
	private readonly List<WorkshopPublishedItemListItem> workshopPublishMyItems = new();
	private MdlPreviewResult? viewPreview;
	private bool isViewPreviewUiUpdating = true; // Until InitializeViewPreviewUi, because loading the window already selects items.
	private CancellationTokenSource? viewDataViewerCancellation;
		private static readonly ToolchainGameEngine[] ToolchainEngines = new[]
		{
			ToolchainGameEngine.Source,
			ToolchainGameEngine.GoldSrc,
			ToolchainGameEngine.Source2,
			ToolchainGameEngine.Unknown
		};

	private static readonly IReadOnlyDictionary<uint, IReadOnlyList<string>> WorkshopPublishTagPresets = new Dictionary<uint, IReadOnlyList<string>>
	{
		[362890] = new[] { "Singleplayer", "Multiplayer", "Creature", "Environment", "NPC", "Weapon" }, // Black Mesa
		[355180] = new[] { "Bomb Escape", "Survival", "Custom", "PvP", "Packs", "Skins", "Models", "Sounds", "Miscellaneous" }, // Codename CURE
		[238430] = new[]
		{
			"Escape (Co-op)",
			"Extraction (Co-op)",
			"Hunted (PVP)",
			"Contagion Panic Classic (CPC)",
			"Contagion Panic Objective (CPO)",
			"Weapons (Model/Texture)",
			"Survivors (Model/Texture)",
			"Zombies (Model/Texture)",
			"User Interface",
			"Sounds",
			"Flashlight",
			"Smartphone Wallpapers",
			"Misc",
			"Flatline"
		}, // Contagion
		[1583720] = new[] { "Custom Map", "Weapon", "Campaign Addon / Mod", "Misc Map", "NPC", "Item", "Sound", "Script", "Misc Asset" }, // Entropy : Zero 2
		[397680] = new[] { "Works with Store Menu", "Works with Reward System", "Spawner Spawnlist", "Skin", "Sound", "Player Voice", "Gamemode", "Character", "Map", "Overhaul", "Weapon" }, // Firefight Reloaded
		[723390] = new[] { "Alternate Story", "Particles", "Materials", "Models", "Sounds" }, // Hunt Down The Freeman
		[2158860] = new[] { "Singleplayer", "Multiplayer", "Skin", "Script", "Model", "Map" }, // JBMod
		[550] = new[]
		{
			"Campaigns",
			"Survival",
			"Co-op",
			"Single Player",
			"Versus",
			"Mutations",
			"Scripts",
			"Weapons",
			"Items",
			"Sounds",
			"Miscellaneous",
			"UI",
			"Bill",
			"Scavenge",
			"Francis",
			"Louis",
			"Zoey",
			"Coach",
			"Ellis",
			"Nick",
			"Rochelle",
			"Witch",
			"Tank",
			"Spitter",
			"Smoker",
			"Jockey",
			"Hunter",
			"Charger",
			"Boomer",
			"Common Infected",
			"Special Infected",
			"Models",
			"Textures",
			"Realism",
			"Realism Versus",
			"Grenade Launcher",
			"M60",
			"Melee",
			"Pistol",
			"Rifle",
			"Shotgun",
			"SMG",
			"Sniper",
			"Throwable",
			"Adrenaline",
			"Defibrillator",
			"Medkit",
			"Other",
			"Pills",
			"Survivors"
		}, // Left 4 Dead 2
		[313240] = new[] { "Particles", "Props", "Weapons", "NPCs", "Campaign", "Map", "Fixes" }, // Wilson Chronicles
		[17500] = new[] { "Survival", "Objective", "Hardcore", "Custom", "GUIs", "Weapons", "Props", "Characters", "Sound Pack", "Model Pack", "Weapon Sounds", "Characters Sounds" }, // Zombie Panic! Source
		[1012110] = new[]
		{
			"Weapons",
			"Deathmatch",
			"Conquest",
			"Capture The Flag",
			"Items",
			"Maps",
			"Models",
			"Scripts",
			"Sounds",
			"Maps ( Port )",
			"Miscellaneous",
			"UI",
			"Textures",
			"Team Deathmatch",
			"Gun Game",
			"Gun Game Deathmatch",
			"Custom"
		} // Military Conflict: Vietnam
	};

	public MainWindow()
	{
		InitializeComponent();
		InitializeHelpAndAbout();
		InitializeViewPreviewUi();
		InitializeToolchainEngineComboBox();
			EnablePathDragDrop();
			EnableGlobalDropRouting();
			LoadSettings();
			InitializeSingleInstanceOption();
			InitializeWorkshopDownloadUi();
			GetRequiredControl<ComboBox>("WorkshopPublishMyItemsFilterFieldComboBox").SelectionChanged += OnWorkshopPublishMyItemsFilterChanged;
			GetRequiredControl<TextBox>("WorkshopPublishMyItemsFilterTextBox").TextChanged += OnWorkshopPublishMyItemsFilterChanged;
			UpdatePackUiForMode(convertOutput: false);
			EnableWorkshopPublishDraftTracking();
			HandleStartupArgs(Environment.GetCommandLineArgs().Skip(1).ToArray());
			Closing += (_, _) => SaveSettings();
		}

	private void InitializeComponent()
	{
		AvaloniaXamlLoader.Load(this);
	}

	private static string SanitizeFileName(string input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return string.Empty;
		}

		var invalid = Path.GetInvalidFileNameChars();
		var sb = new System.Text.StringBuilder(input.Length);
		foreach (var c in input.Trim())
		{
			sb.Append(invalid.Contains(c) || c is '/' or '\\' ? '_' : c);
		}

		return sb.ToString().Trim().TrimEnd('.', ' ');
	}

	private static void OpenUrl(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return;
		}

		try
		{
			var psi = new ProcessStartInfo
			{
				FileName = url,
				UseShellExecute = true
			};

			Process.Start(psi);
		}
		catch
		{
			// Swallow; help links are non-critical.
		}
	}

	private void SetComboBoxSelectionByText(string comboBoxName, string? text, int defaultIndex = 0)
	{
		var combo = GetRequiredControl<ComboBox>(comboBoxName);
		var target = text?.Trim();
		if (string.IsNullOrWhiteSpace(target))
		{
			SetComboBoxIndex(comboBoxName, defaultIndex);
			return;
		}

		if (combo.Items is System.Collections.IEnumerable items)
		{
			var index = 0;
			foreach (var item in items)
			{
				var itemText = item switch
				{
					ComboBoxItem comboItem => comboItem.Content?.ToString(),
					_ => item?.ToString()
				};

				if (!string.IsNullOrWhiteSpace(itemText) && string.Equals(itemText.Trim(), target, StringComparison.OrdinalIgnoreCase))
				{
					SetComboBoxIndex(comboBoxName, index);
					return;
				}

				index++;
			}
		}

		SetComboBoxIndex(comboBoxName, defaultIndex);
	}

	private void OnCancelClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		operationCancellation?.Cancel();
	}

	private async Task RunOperationAsync(Func<IProgress<StunstickProgress>, CancellationToken, Task> action)
	{
		if (operationCancellation is not null)
		{
			AppendLog("An operation is already running.");
			return;
		}

		var version = Interlocked.Increment(ref operationProgressVersion);
		var cancelButton = GetRequiredControl<Button>("CancelButton");
		cancelButton.IsEnabled = true;

		operationCancellation = new CancellationTokenSource();
		latestLogMessage = null;
		var progress = new Progress<StunstickProgress>(p => UpdateOperationProgress(p, version));

		try
		{
			await action(progress, operationCancellation.Token);
		}
		catch (OperationCanceledException)
		{
			AppendLog("Canceled.");
			ResetOperationProgress(version);
		}
		catch (Exception ex)
		{
			AppendError(ex);
			ResetOperationProgress(version);
		}
		finally
		{
			operationCancellation.Dispose();
			operationCancellation = null;
			cancelButton.IsEnabled = false;
			ResetOperationProgress(version);
			Interlocked.Increment(ref operationProgressVersion); // invalidate any queued progress updates from this run
		}
	}

	private async Task<string?> BrowseOpenFileAsync(string title, IReadOnlyList<FilePickerFileType>? fileTypes = null)
	{
		if (!StorageProvider.CanOpen)
		{
			AppendLog("File picker is not supported on this platform.");
			return null;
		}

		var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = title,
			AllowMultiple = false,
			FileTypeFilter = fileTypes
		});

		return files.Count == 0 ? null : files[0].TryGetLocalPath();
	}

	private async Task<string?> BrowseSaveFileAsync(string title, IReadOnlyList<FilePickerFileType>? fileTypes, string defaultExtension, string suggestedFileName)
	{
		if (!StorageProvider.CanSave)
		{
			AppendLog("Save file picker is not supported on this platform.");
			return null;
		}

		var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = title,
			DefaultExtension = defaultExtension,
			SuggestedFileName = suggestedFileName,
			FileTypeChoices = fileTypes,
			ShowOverwritePrompt = true
		});

		return file?.TryGetLocalPath();
	}

	private async Task<string?> BrowseFolderAsync(string title)
	{
		if (!StorageProvider.CanPickFolder)
		{
			AppendLog("Folder picker is not supported on this platform.");
			return null;
		}

		var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
		{
			Title = title,
			AllowMultiple = false
		});

		return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
	}

	private void UpdateOperationProgress(StunstickProgress progress, int version)
	{
		if (version != Volatile.Read(ref operationProgressVersion))
		{
			return;
		}

		if (!Dispatcher.UIThread.CheckAccess())
		{
			Dispatcher.UIThread.Post(() => UpdateOperationProgress(progress, version));
			return;
		}

		var statusText = GetRequiredControl<TextBlock>("OperationStatusTextBlock");
		var bar = GetRequiredControl<ProgressBar>("OperationProgressBar");

		var parts = new List<string>(capacity: 4) { progress.Operation };
		if (!string.IsNullOrWhiteSpace(progress.CurrentItem))
		{
			parts.Add(progress.CurrentItem!);
		}

		if (!string.IsNullOrWhiteSpace(progress.Message))
		{
			parts.Add(progress.Message!);
		}

		if (progress.TotalBytes > 0)
		{
			parts.Add($"{FormatBytes(progress.CompletedBytes)} / {FormatBytes(progress.TotalBytes)}");
		}

		statusText.Text = string.Join(" — ", parts);

		if (progress.TotalBytes <= 0)
		{
			bar.IsIndeterminate = true;
			bar.Value = 0;
			return;
		}

		bar.IsIndeterminate = false;
		bar.Value = Math.Clamp((double)progress.CompletedBytes / progress.TotalBytes, 0, 1);
	}

	private void ResetOperationProgress(int? version = null)
	{
		if (version.HasValue && version.Value != Volatile.Read(ref operationProgressVersion))
		{
			return;
		}

		if (!Dispatcher.UIThread.CheckAccess())
		{
			Dispatcher.UIThread.Post(() => ResetOperationProgress(version));
			return;
		}

		var bar = GetRequiredControl<ProgressBar>("OperationProgressBar");

		ShowStatus(latestLogMessage);
		bar.IsIndeterminate = false;
		bar.Value = 0;
	}

	private static void AppendLimitedList(List<string> lines, string label, IReadOnlyList<string> items, int maxItems)
	{
		lines.Add($"  {label}: {items.Count}");
		for (var i = 0; i < items.Count && i < maxItems; i++)
		{
			lines.Add($"    {items[i]}");
		}

		if (items.Count > maxItems)
		{
			lines.Add($"    … ({items.Count - maxItems} more)");
		}
	}

			private static string FormatBytes(long bytes)
			{
		var units = new[] { "B", "KB", "MB", "GB", "TB" };
		double value = bytes;
		var unitIndex = 0;

		while (value >= 1024 && unitIndex < units.Length - 1)
		{
			value /= 1024;
			unitIndex++;
		}

				return $"{value:0.##} {units[unitIndex]}";
			}

			private static long ClampToInt64(ulong value)
			{
				return value > (ulong)long.MaxValue ? long.MaxValue : (long)value;
			}

				private void TryOpenFolder(string folderPath)
				{
					try
					{
				if (string.IsNullOrWhiteSpace(folderPath))
			{
				return;
			}

			var fullPath = Path.GetFullPath(folderPath);
			if (!Directory.Exists(fullPath))
			{
				return;
			}

				if (OperatingSystem.IsWindows())
				{
					var psi = new ProcessStartInfo
					{
						FileName = "explorer.exe",
						UseShellExecute = true
					};
					psi.ArgumentList.Add(fullPath);
					Process.Start(psi);
				}
				else if (OperatingSystem.IsMacOS())
				{
					var psi = new ProcessStartInfo
					{
						FileName = "open",
						UseShellExecute = false
					};
					psi.ArgumentList.Add(fullPath);
					Process.Start(psi);
				}
				else
				{
					var psi = new ProcessStartInfo
					{
						FileName = "xdg-open",
						UseShellExecute = false
					};
					psi.ArgumentList.Add(fullPath);
					Process.Start(psi);
				}
			}
			catch (Exception ex)
			{
			AppendLog($"Failed to open folder: {ex.Message}");
		}
	}

		private void TryOpenFile(string filePath)
		{
		try
		{
			if (string.IsNullOrWhiteSpace(filePath))
			{
				return;
			}

			var fullPath = Path.GetFullPath(filePath);
			if (!File.Exists(fullPath))
			{
				return;
			}

			if (OperatingSystem.IsWindows())
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = fullPath,
					UseShellExecute = true
				});
			}
			else if (OperatingSystem.IsMacOS())
			{
				var psi = new ProcessStartInfo
				{
					FileName = "open",
					UseShellExecute = false
				};
				psi.ArgumentList.Add(fullPath);
				Process.Start(psi);
			}
			else
			{
				var psi = new ProcessStartInfo
				{
					FileName = "xdg-open",
					UseShellExecute = false
				};
				psi.ArgumentList.Add(fullPath);
				Process.Start(psi);
			}
		}
		catch (Exception ex)
		{
			AppendLog($"Failed to open file: {ex.Message}");
			}
		}

			private void TryOpenUri(string uri)
			{
				try
				{
				if (string.IsNullOrWhiteSpace(uri))
				{
					return;
				}

				if (OperatingSystem.IsWindows())
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = uri,
						UseShellExecute = true
					});
				}
				else if (OperatingSystem.IsMacOS())
				{
					var psi = new ProcessStartInfo
					{
						FileName = "open",
						UseShellExecute = false
					};
					psi.ArgumentList.Add(uri);
					Process.Start(psi);
				}
				else
				{
					var psi = new ProcessStartInfo
					{
						FileName = "xdg-open",
						UseShellExecute = false
					};
					psi.ArgumentList.Add(uri);
					Process.Start(psi);
				}
				}
				catch (Exception ex)
				{
					AppendLog($"Failed to open link: {ex.Message}");
				}
			}

		private static void RequireNonEmpty(string value, string fieldName)
		{
		if (string.IsNullOrWhiteSpace(value))
		{
			throw new InvalidDataException($"{fieldName} is required.");
		}
	}

	private static void RequireFileExists(string path, string fieldName)
	{
		RequireNonEmpty(path, fieldName);
		if (!File.Exists(path))
		{
			throw new FileNotFoundException($"{fieldName} not found.", path);
		}
	}

	private static void RequireDirectoryExists(string path, string fieldName)
	{
		RequireNonEmpty(path, fieldName);
		if (!Directory.Exists(path))
		{
			throw new DirectoryNotFoundException($"{fieldName} not found: \"{path}\".");
		}
	}

	private static void RequireFileOrDirectoryExists(string path, string fieldName)
	{
		RequireNonEmpty(path, fieldName);
		if (!File.Exists(path) && !Directory.Exists(path))
		{
			throw new FileNotFoundException($"{fieldName} not found.", path);
		}
	}

		private void SelectMainTab(string tabItemName)
		{
			GetRequiredControl<TabControl>("MainTabControl").SelectedItem = GetRequiredControl<TabItem>(tabItemName);
		}

		private T GetRequiredControl<T>(string name) where T : Control
		{
			var control = this.FindControl<T>(name);
			if (control is null)
			{
			throw new InvalidOperationException($"Missing UI control: \"{name}\".");
		}

		return control;
	}

	private string GetText(string name)
	{
		return GetRequiredControl<TextBox>(name).Text?.Trim() ?? string.Empty;
	}

	private bool GetChecked(string name)
	{
		return GetRequiredControl<CheckBox>(name).IsChecked ?? false;
	}

	private void SetChecked(string name, bool value)
	{
		GetRequiredControl<CheckBox>(name).IsChecked = value;
	}

	private void SetText(string name, string? value)
	{
		if (value is null)
		{
			return;
		}

		GetRequiredControl<TextBox>(name).Text = value;
	}

	private int GetComboBoxIndex(string name)
	{
		return GetRequiredControl<ComboBox>(name).SelectedIndex;
	}

	private void SetComboBoxIndex(string name, int index)
	{
		var combo = GetRequiredControl<ComboBox>(name);
		if (index < 0)
		{
			return;
		}

		var count = combo.ItemCount;
		if (count > 0 && index >= count)
		{
			return;
		}

		combo.SelectedIndex = index;
	}

	private string? GetComboBoxText(string name)
	{
		var combo = GetRequiredControl<ComboBox>(name);
		return combo.SelectedItem switch
		{
			ComboBoxItem item => item.Content?.ToString(),
			_ => combo.SelectedItem?.ToString()
		};
	}

	private uint? ParseUInt(string text, string fieldName)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}

		if (!uint.TryParse(text.Trim(), out var value))
		{
			throw new InvalidDataException($"Invalid {fieldName}.");
		}

		return value;
	}

	internal void ReportUnexpectedError(Exception ex) => AppendLog($"Unexpected error: {ex}");

	private void AppendError(Exception ex) => AppendLog($"Error: {AppInfo.Describe(ex)}");

	private void AppendLog(string message)
	{
		if (!Dispatcher.UIThread.CheckAccess())
		{
			Dispatcher.UIThread.Post(() => AppendLog(message));
			return;
		}

		// The log is usually collapsed, so the status line also shows the latest message.
		latestLogMessage = message;
		if (operationCancellation is null)
		{
			ShowStatus(message);
		}

		// Tools can write thousands of lines. Add them together, because each change lays out the whole text again.
		if (pendingLog.Length == 0)
		{
			Dispatcher.UIThread.Post(FlushLog, DispatcherPriority.Background);
		}

		pendingLog.AppendLine(message);
	}

	private void FlushLog()
	{
		if (pendingLog.Length == 0)
		{
			return;
		}

		var log = GetRequiredControl<TextBox>("LogTextBox");
		var text = log.Text + pendingLog;
		pendingLog.Clear();

		if (text.Length > MaxLogLength)
		{
			text = text[(text.IndexOf('\n', text.Length - MaxLogLength) + 1)..];
		}

		log.Text = text;
		log.CaretIndex = text.Length;
	}

	private string GetLogText()
	{
		FlushLog();
		return GetText("LogTextBox") ?? string.Empty;
	}

	private void ShowStatus(string? message)
	{
		if (this.FindNameScope() is null)
		{
			return; // The window is still loading. The log shows the message later.
		}

		var statusText = GetRequiredControl<TextBlock>("OperationStatusTextBlock");
		statusText.Text = string.IsNullOrWhiteSpace(message) ? "Ready" : message.Trim().Split('\n')[0].TrimEnd();
		ToolTip.SetTip(statusText, string.IsNullOrWhiteSpace(message) ? null : message.Trim());
	}

	internal void BringToFrontFromIpc()
	{
		try
		{
			if (WindowState == WindowState.Minimized)
			{
				WindowState = WindowState.Normal;
			}

			Activate();
			Focus();
		}
		catch
		{
		}
	}
}
