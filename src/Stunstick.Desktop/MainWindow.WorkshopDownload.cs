using Avalonia.Controls;
using Avalonia.Threading;
using Stunstick.App.Progress;
using Stunstick.App.Workshop;

namespace Stunstick.Desktop;

// The Download section of the Workshop tab.
public sealed partial class MainWindow
{
		private void InitializeWorkshopDownloadUi()
		{
			try
			{
				GetRequiredControl<CheckBox>("WorkshopDownloadSteamworksFallbackCheckBox").IsCheckedChanged += (_, _) =>
				{
					if (isLoadingSettings)
					{
						return;
					}

					UpdateWorkshopDownloadUiState();
				};

				GetRequiredControl<CheckBox>("WorkshopDownloadSteamCmdFallbackCheckBox").IsCheckedChanged += (_, _) =>
				{
					if (isLoadingSettings)
					{
						return;
					}

					UpdateWorkshopDownloadUiState();
				};
			}
			catch
			{
			}

			UpdateWorkshopDownloadUiState();
			UpdateWorkshopDownloadExampleOutput();
		}

	private async Task<string?> PromptSteamCmdAsync(SteamCmdPrompt prompt, CancellationToken cancellationToken)
	{
		return await Dispatcher.UIThread.InvokeAsync(async () =>
		{
			var dialog = new SteamCmdPromptWindow(prompt);

			using var cancellationRegistration = cancellationToken.Register(() =>
			{
				try
				{
					Dispatcher.UIThread.Post(() => dialog.Close(null));
				}
				catch
				{
				}
			});

			return await dialog.ShowDialog<string?>(this);
		});
	}

		private void OnWorkshopDownloadPreviewTextChanged(object? sender, TextChangedEventArgs e)
		{
			if (isLoadingSettings)
			{
				return;
			}

			UpdateWorkshopDownloadExampleOutput();
		}

			private void OnWorkshopDownloadPreviewCheckChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				if (isLoadingSettings)
				{
					return;
				}

				UpdateWorkshopDownloadUiState();
				UpdateWorkshopDownloadExampleOutput();
			}

			private void UpdateWorkshopDownloadUiState()
			{
				if (isWorkshopDownloadUiSyncing)
				{
					return;
				}

				try
				{
					isWorkshopDownloadUiSyncing = true;

					var includeTitle = GetChecked("WorkshopDownloadIncludeTitleCheckBox");
					var appendUpdated = GetChecked("WorkshopDownloadAppendUpdatedCheckBox");
					var requiresDetails = includeTitle || appendUpdated;

					var fetchDetailsCheckBox = GetRequiredControl<CheckBox>("WorkshopDownloadFetchDetailsCheckBox");
					if (requiresDetails)
					{
						fetchDetailsCheckBox.IsChecked = true;
					}
					fetchDetailsCheckBox.IsEnabled = !requiresDetails;

					var useSteamCmd = GetChecked("WorkshopDownloadSteamCmdFallbackCheckBox");
					GetRequiredControl<TextBox>("WorkshopDownloadSteamCmdTextBox").IsEnabled = useSteamCmd;
					GetRequiredControl<Button>("WorkshopDownloadSteamCmdBrowseButton").IsEnabled = useSteamCmd;
					GetRequiredControl<TextBox>("WorkshopDownloadSteamCmdUserTextBox").IsEnabled = useSteamCmd;
					GetRequiredControl<TextBox>("WorkshopDownloadSteamCmdInstallTextBox").IsEnabled = useSteamCmd;
					GetRequiredControl<Button>("WorkshopDownloadSteamCmdInstallBrowseButton").IsEnabled = useSteamCmd;
				}
				catch
				{
				}
				finally
				{
					isWorkshopDownloadUiSyncing = false;
				}
			}

			private void UpdateWorkshopDownloadExampleOutput()
			{
				try
				{
					var exampleTextBox = GetRequiredControl<TextBox>("WorkshopDownloadExampleTextBox");
				var noteTextBlock = GetRequiredControl<TextBlock>("WorkshopDownloadExampleNoteTextBlock");

				var idOrLink = GetText("WorkshopDownloadIdTextBox");
				if (!WorkshopIdParser.TryParsePublishedFileId(idOrLink, out var publishedFileId))
				{
					exampleTextBox.Text = string.Empty;
					noteTextBlock.Text = string.Empty;
					return;
				}

				var appIdText = GetText("WorkshopDownloadAppIdTextBox");
				var appId = 4000u;
				if (!string.IsNullOrWhiteSpace(appIdText))
				{
					if (!uint.TryParse(appIdText.Trim(), out appId) || appId == 0)
					{
						exampleTextBox.Text = string.Empty;
						noteTextBlock.Text = "Invalid AppID.";
						return;
					}
				}

				var includeTitle = GetChecked("WorkshopDownloadIncludeTitleCheckBox");
				var includeId = GetChecked("WorkshopDownloadIncludeIdCheckBox");
				var appendUpdated = GetChecked("WorkshopDownloadAppendUpdatedCheckBox");
				var replaceSpaces = GetChecked("WorkshopDownloadUnderscoresCheckBox");
				var convert = GetChecked("WorkshopDownloadConvertCheckBox");

				var outputDirectory = GetText("WorkshopDownloadOutputTextBox");
				var outputDirectoryForPreview = string.Empty;
				if (!string.IsNullOrWhiteSpace(outputDirectory))
				{
					outputDirectoryForPreview = Path.GetFullPath(outputDirectory);
				}

				string? contentNameBase = null;
				bool? isDirectory = null;
				string? extension = null;
				string? cacheNote = null;

				if (convert)
				{
					var steamRootText = GetText("WorkshopDownloadSteamRootTextBox");
					var steamRootOverride = string.IsNullOrWhiteSpace(steamRootText) ? null : steamRootText.Trim();
					var steamRoot = Stunstick.Core.Steam.SteamInstallLocator.FindSteamRoot(steamRootOverride);

					if (steamRoot is not null)
					{
						var contentDir = TryFindWorkshopContentDirectoryInCache(steamRoot, appId, publishedFileId);
						if (!string.IsNullOrWhiteSpace(contentDir))
						{
							try
							{
								var topDirectories = Directory.EnumerateDirectories(contentDir, "*", SearchOption.TopDirectoryOnly).ToArray();
								var topFiles = Directory.EnumerateFiles(contentDir, "*", SearchOption.TopDirectoryOnly).ToArray();

								if (topDirectories.Length == 0 && topFiles.Length == 1)
								{
									isDirectory = false;
									extension = Path.GetExtension(topFiles[0]);
									contentNameBase = Path.GetFileNameWithoutExtension(topFiles[0]);
								}
								else
								{
									isDirectory = true;
								}
							}
							catch
							{
								isDirectory = true;
							}
						}
						else
						{
							cacheNote = $"Not found in Steam Workshop cache for AppID {appId}.";
						}
					}
				}

				var baseName = WorkshopNaming.BuildOutputBaseName(
					publishedFileId,
					details: null,
					new WorkshopDownloadNamingOptions(
						IncludeTitle: includeTitle,
						IncludeId: includeId,
						AppendUpdatedTimestamp: appendUpdated,
						ReplaceSpacesWithUnderscores: replaceSpaces),
					contentNameBase);

				var previewPath = baseName;
				if (isDirectory == false)
				{
					previewPath = previewPath + (extension ?? string.Empty);
				}

				if (!string.IsNullOrWhiteSpace(outputDirectoryForPreview))
				{
					previewPath = Path.Combine(outputDirectoryForPreview, previewPath);
				}

				exampleTextBox.Text = previewPath;

				var notes = new List<string>();
				if (includeTitle || appendUpdated)
				{
					notes.Add("Title/date shown after Steam details fetch.");
				}

				if (!string.IsNullOrWhiteSpace(cacheNote))
				{
					notes.Add(cacheNote);
				}

				noteTextBlock.Text = string.Join(" ", notes);
			}
			catch
			{
			}
		}

		private static string? TryFindWorkshopContentDirectoryInCache(string steamRoot, uint appId, ulong publishedFileId)
		{
			foreach (var libraryRoot in Stunstick.Core.Steam.SteamLibraryScanner.GetLibraryRoots(steamRoot))
			{
				var candidate = Path.Combine(
					libraryRoot,
					"steamapps",
					"workshop",
					"content",
					appId.ToString(),
					publishedFileId.ToString());

				if (Directory.Exists(candidate))
				{
					return candidate;
				}
			}

			return null;
		}

			private async void OnWorkshopDownloadClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
			progress.Report(new StunstickProgress("Workshop Download", 0, 0, Message: "Starting..."));

			var idOrLink = GetText("WorkshopDownloadIdTextBox");
			RequireNonEmpty(idOrLink, "Item ID/Link");

			var outputDirectory = GetText("WorkshopDownloadOutputTextBox");
			RequireNonEmpty(outputDirectory, "Output folder");

			var appIdText = GetText("WorkshopDownloadAppIdTextBox");
			var appId = 4000u;
			if (!string.IsNullOrWhiteSpace(appIdText))
			{
				if (!uint.TryParse(appIdText, out appId) || appId == 0)
				{
					throw new InvalidDataException("AppID must be a positive integer.");
				}
			}

			var steamRoot = GetText("WorkshopDownloadSteamRootTextBox");
			if (string.IsNullOrWhiteSpace(steamRoot))
			{
				steamRoot = null;
			}

			var includeTitle = GetChecked("WorkshopDownloadIncludeTitleCheckBox");
			var includeId = GetChecked("WorkshopDownloadIncludeIdCheckBox");
			var appendUpdated = GetChecked("WorkshopDownloadAppendUpdatedCheckBox");
			var replaceSpaces = GetChecked("WorkshopDownloadUnderscoresCheckBox");
			var overwrite = GetChecked("WorkshopDownloadOverwriteCheckBox");
			var convert = GetChecked("WorkshopDownloadConvertCheckBox");
			var fetchDetails = GetChecked("WorkshopDownloadFetchDetailsCheckBox") || includeTitle || appendUpdated;

			var steamworksFallback = GetChecked("WorkshopDownloadSteamworksFallbackCheckBox");
			var steamCmdFallback = GetChecked("WorkshopDownloadSteamCmdFallbackCheckBox");
			var steamCmdPath = GetText("WorkshopDownloadSteamCmdTextBox");
			if (string.IsNullOrWhiteSpace(steamCmdPath))
			{
				steamCmdPath = null;
			}

			var steamCmdUser = GetText("WorkshopDownloadSteamCmdUserTextBox");
			if (string.IsNullOrWhiteSpace(steamCmdUser))
			{
				steamCmdUser = null;
			}

			var steamCmdInstall = GetText("WorkshopDownloadSteamCmdInstallTextBox");
			if (string.IsNullOrWhiteSpace(steamCmdInstall))
			{
				steamCmdInstall = null;
			}

			var result = await app.DownloadWorkshopItemAsync(
				new WorkshopDownloadRequest(
					IdOrLink: idOrLink,
					OutputDirectory: outputDirectory,
					AppId: appId,
					SteamRoot: steamRoot,
					ConvertToExpectedFileOrFolder: convert,
					FetchDetails: fetchDetails,
					OverwriteExisting: overwrite,
					NamingOptions: new WorkshopDownloadNamingOptions(
						IncludeTitle: includeTitle,
						IncludeId: includeId,
						AppendUpdatedTimestamp: appendUpdated,
						ReplaceSpacesWithUnderscores: replaceSpaces),
					Progress: progress,
					Output: new Progress<string>(AppendLog),
					UseSteamworksWhenNotCached: steamworksFallback,
					UseSteamCmdWhenNotCached: steamCmdFallback,
					SteamCmdPath: steamCmdPath,
					SteamCmdInstallDirectory: steamCmdInstall,
					SteamCmdUsername: steamCmdUser,
					SteamCmdPromptAsync: PromptSteamCmdAsync),
				cancellationToken);

			lastWorkshopDownloadOutputPath = result.OutputPath;

			if (!string.IsNullOrWhiteSpace(result.Details?.Title))
			{
				AppendLog($"Workshop: {result.Details!.Title}");
			}

			AppendLog($"Workshop: downloaded {result.PublishedFileId} -> {result.OutputPath}");

			if (GetChecked("WorkshopDownloadOpenOutputCheckBox"))
			{
				if (result.OutputType == WorkshopDownloadOutputType.File)
				{
					var folder = Path.GetDirectoryName(result.OutputPath);
					if (!string.IsNullOrWhiteSpace(folder))
					{
						TryOpenFolder(folder);
					}
				}
				else
				{
					TryOpenFolder(result.OutputPath);
				}
			}
		});
	}

	private void OnWorkshopOpenPageClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var input = GetText("WorkshopDownloadIdTextBox");
			if (!WorkshopIdParser.TryParsePublishedFileId(input, out var publishedFileId))
			{
				AppendLog("Workshop: could not parse item ID.");
				return;
			}

			TryOpenUri($"https://steamcommunity.com/sharedfiles/filedetails/?id={publishedFileId}");
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnWorkshopDownloadOutputDocumentsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var folder = Path.Combine(GetDefaultStunstickDocumentsFolder(), "Workshop");
			GetRequiredControl<TextBox>("WorkshopDownloadOutputTextBox").Text = folder;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnWorkshopDownloadOutputWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var folder = Path.Combine(GetWorkFolder(), "Workshop");
			GetRequiredControl<TextBox>("WorkshopDownloadOutputTextBox").Text = folder;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

		private void OnWorkshopUseInOtherTabClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				if (string.IsNullOrWhiteSpace(lastWorkshopDownloadOutputPath))
				{
					AppendLog("Workshop: download something first.");
					return;
				}

				if (!TryRoutePathToTab(lastWorkshopDownloadOutputPath))
				{
					AppendLog("Workshop: output path no longer exists.");
				}
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

			private async void OnBrowseWorkshopDownloadSteamRootClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				var path = await BrowseFolderAsync("Select Steam folder");
				if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopDownloadSteamRootTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopDownloadOutputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select output folder");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopDownloadOutputTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopDownloadSteamCmdClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync("Select SteamCMD");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopDownloadSteamCmdTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopDownloadSteamCmdInstallClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select SteamCMD install folder");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopDownloadSteamCmdInstallTextBox").Text = path;
			}
		}
}
