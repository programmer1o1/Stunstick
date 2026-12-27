using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stunstick.App.Progress;
using Stunstick.App.Unpack;
using Stunstick.App.Viewer;

namespace Stunstick.Desktop;

// The Explore tab.
public sealed partial class MainWindow
{
	private sealed class PackageEntryListItem
	{
		public PackageEntry Entry { get; }
		public string RelativePath => Entry.RelativePath;
		public string SizeText { get; }

		public PackageEntryListItem(PackageEntry entry, string sizeText)
		{
			Entry = entry ?? throw new ArgumentNullException(nameof(entry));
			SizeText = sizeText ?? string.Empty;
		}
	}

	private static string MapExtractedPath(string outputRoot, string relativePath, bool keepFullPath)
	{
		var normalized = (relativePath ?? string.Empty).Replace('/', Path.DirectorySeparatorChar);
		normalized = normalized.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		var leaf = Path.GetFileName(normalized);
		var targetRelative = keepFullPath ? normalized : (leaf ?? string.Empty);
		return Path.GetFullPath(Path.Combine(outputRoot, targetRelative));
	}

	private async void OnUnpackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Starting..."));

			var input = GetText("UnpackInputTextBox");
			RequireFileExists(input, "Package");
			var outputBase = GetText("UnpackOutputTextBox");
			RequireNonEmpty(outputBase, "Output folder");
			var output = GetUnpackOutputDirectory(input, outputBase);
			var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
			var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
			var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
			var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
			if (writeLogFile)
			{
				AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
			}

			await app.UnpackAsync(
				new UnpackRequest(input, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, WriteLogFile: writeLogFile),
				cancellationToken);
			AppendLog($"Unpacked to: {output}");

			if (GetChecked("UnpackOpenOutputCheckBox"))
			{
				TryOpenFolder(output);
			}
		});
	}

	private async void OnUnpackToTempClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Starting (temp)..."));

			var input = GetText("UnpackInputTextBox");
			RequireFileExists(input, "Package");

			var output = CreateTempOutputDirectoryFor(input);
			GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = output;

			var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
			var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
			var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
			var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
			if (writeLogFile)
			{
				AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
			}

			await app.UnpackAsync(
				new UnpackRequest(input, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, WriteLogFile: writeLogFile),
				cancellationToken);

			AppendLog($"Unpacked to: {output}");
			TryOpenFolder(output);
		});
	}

	private void OnUnpackOutputSameFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var packagePath = GetText("UnpackInputTextBox");
			if (string.IsNullOrWhiteSpace(packagePath))
			{
				AppendLog("Explore: enter a package path first.");
				return;
			}

			var fullPath = Path.GetFullPath(packagePath);
			var packageDirectory = Path.GetDirectoryName(fullPath);
			if (string.IsNullOrWhiteSpace(packageDirectory))
			{
				AppendLog("Explore: could not determine package folder.");
				return;
			}

			GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = packageDirectory;
			SetChecked("UnpackFolderPerPackageCheckBox", false);
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

		private void OnUnpackOutputSubfolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
			var packagePath = GetText("UnpackInputTextBox");
			if (string.IsNullOrWhiteSpace(packagePath))
			{
				AppendLog("Explore: enter a package path first.");
				return;
			}

			var fullPath = Path.GetFullPath(packagePath);
			var packageDirectory = Path.GetDirectoryName(fullPath);
			if (string.IsNullOrWhiteSpace(packageDirectory))
			{
				AppendLog("Explore: could not determine package folder.");
				return;
			}

			GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = packageDirectory;
			SetChecked("UnpackFolderPerPackageCheckBox", true);
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnUnpackOutputWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var folder = Path.Combine(GetWorkFolder(), "Unpack");
				GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = folder;
				SetChecked("UnpackFolderPerPackageCheckBox", true);
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnUnpackOutputGameAddonsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var gameDir = GetComboBoxText("ToolchainGameDirComboBox");
				if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
				{
					AppendLog("Explore: select a game and Game Dir first (Games tab).");
					return;
				}

				var folder = GetGameAddonsFolder(gameDir, toolchainSelectedAppId);
				GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = folder;
				SetChecked("UnpackFolderPerPackageCheckBox", true);
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private static string GetGameAddonsFolder(string gameDirectory, uint? appId)
		{
			var fullGameDir = Path.GetFullPath(gameDirectory);

			if (appId == 4000)
			{
				return Path.Combine(fullGameDir, "addons");
			}

			var custom = Path.Combine(fullGameDir, "custom");
			if (Directory.Exists(custom))
			{
				return custom;
			}

			var addons = Path.Combine(fullGameDir, "addons");
			if (Directory.Exists(addons))
			{
				return addons;
			}

			var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(fullGameDir));
			if (string.Equals(folderName, "garrysmod", StringComparison.OrdinalIgnoreCase))
			{
				return Path.Combine(fullGameDir, "addons");
			}

			return custom;
		}

		private string GetUnpackOutputDirectory(string packagePath, string outputBaseDirectory)
		{
			if (!GetChecked("UnpackFolderPerPackageCheckBox"))
			{
			return outputBaseDirectory;
		}

		var folderName = GetUnpackPackageFolderName(packagePath);
		return Path.Combine(outputBaseDirectory, folderName);
	}

	private static string GetUnpackPackageFolderName(string packagePath)
	{
		var baseName = Path.GetFileNameWithoutExtension(packagePath);
		if (string.IsNullOrWhiteSpace(baseName))
		{
			return "package";
		}

		if (baseName.EndsWith("_dir", StringComparison.OrdinalIgnoreCase))
		{
			baseName = baseName[..^"_dir".Length];
		}
		else if (baseName.EndsWith("_fdr", StringComparison.OrdinalIgnoreCase))
		{
			baseName = baseName[..^"_fdr".Length];
		}
		else
		{
			var lastUnderscore = baseName.LastIndexOf('_');
			if (lastUnderscore >= 0 && lastUnderscore + 4 == baseName.Length)
			{
				var suffix = baseName[(lastUnderscore + 1)..];
				if (suffix.Length == 3 && suffix.All(char.IsDigit))
				{
					baseName = baseName[..lastUnderscore];
				}
			}
		}

		return string.IsNullOrWhiteSpace(baseName) ? "package" : baseName;
	}

	private async void OnUnpackListClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("List", 0, 0, Message: "Reading package..."));

			var input = GetText("UnpackInputTextBox");
			RequireFileExists(input, "Package");

			var entries = await app.ListPackageEntriesAsync(input, cancellationToken);
			unpackEntries = entries;
			UpdateUnpackEntriesList();
			AppendLog($"Listed {entries.Count} entr{(entries.Count == 1 ? "y" : "ies")}.");
		});
	}

	private void OnUnpackClearListClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		unpackEntries = null;
		unpackFilteredEntries = null;
		GetRequiredControl<ListBox>("UnpackEntriesListBox").ItemsSource = Array.Empty<PackageEntryListItem>();
		GetRequiredControl<TextBlock>("UnpackEntriesCountTextBlock").Text = "0 entries";
		GetRequiredControl<TextBlock>("UnpackSelectedEntryTextBlock").Text = string.Empty;
		GetRequiredControl<TreeView>("UnpackTreeView").ItemsSource = Array.Empty<PackageBrowserNode>();
	}

		private void OnUnpackSavedSearchSelectionChanged(object? sender, SelectionChangedEventArgs e)
		{
			if (isLoadingSettings || isUnpackSavedSearchesSyncing)
			{
				return;
			}

			try
			{
				var combo = GetRequiredControl<ComboBox>("UnpackSavedSearchesComboBox");
				if (combo.SelectedItem is not string query || string.IsNullOrWhiteSpace(query))
				{
					return;
				}

				SetText("UnpackSearchTextBox", query);
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnUnpackSaveSearchClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var query = GetText("UnpackSearchTextBox").Trim();
				if (string.IsNullOrWhiteSpace(query))
				{
					AppendLog("Unpack: enter a search string to save.");
					return;
				}

				if (unpackSavedSearches.Any(s => string.Equals(s, query, StringComparison.OrdinalIgnoreCase)))
				{
					AppendLog("Unpack: saved search already exists.");
					return;
				}

				unpackSavedSearches.Add(query);
				UpdateUnpackSavedSearchesComboBox();
				GetRequiredControl<ComboBox>("UnpackSavedSearchesComboBox").SelectedItem = query;
				SaveSettings();
				AppendLog($"Unpack: saved search: {query}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnUnpackRemoveSearchClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var combo = GetRequiredControl<ComboBox>("UnpackSavedSearchesComboBox");
				if (combo.SelectedItem is not string query || string.IsNullOrWhiteSpace(query))
				{
					AppendLog("Unpack: select a saved search to remove.");
					return;
				}

				unpackSavedSearches.RemoveAll(s => string.Equals(s, query, StringComparison.OrdinalIgnoreCase));
				UpdateUnpackSavedSearchesComboBox();
				SaveSettings();
				AppendLog($"Unpack: removed saved search: {query}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnUnpackSearchTextChanged(object? sender, TextChangedEventArgs e)
		{
			UpdateUnpackEntriesList();
		}

		private void OnUnpackSizeUnitsChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			UpdateUnpackEntriesList();
		}

	private void OnUnpackListSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		var list = GetRequiredControl<ListBox>("UnpackEntriesListBox");
		var selectedText = GetRequiredControl<TextBlock>("UnpackSelectedEntryTextBlock");

		var selectedItems = list.SelectedItems?.OfType<PackageEntryListItem>().ToArray() ?? Array.Empty<PackageEntryListItem>();
		if (selectedItems.Length == 0)
		{
			selectedText.Text = string.Empty;
			return;
		}

			if (selectedItems.Length == 1)
			{
				var entry = selectedItems[0].Entry;
				var crcText = entry.Crc32 is null ? string.Empty : $" CRC32=0x{entry.Crc32.Value:x8}";
				selectedText.Text = $"{entry.RelativePath} ({FormatUnpackSizeText(entry.SizeBytes)}){crcText}";
				return;
			}

			var totalBytes = selectedItems.Sum(item => item.Entry.SizeBytes);
			selectedText.Text = $"{selectedItems.Length} items selected ({FormatUnpackSizeText(totalBytes)})";
		}

	private async void OnUnpackExtractSelectedClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Extracting selection..."));

			var packagePath = GetText("UnpackInputTextBox");
			RequireFileExists(packagePath, "Package");

			var outputBase = GetText("UnpackOutputTextBox");
			RequireNonEmpty(outputBase, "Output folder");
			var output = GetUnpackOutputDirectory(packagePath, outputBase);

			var selectedPaths = GetSelectedUnpackRelativePaths();
			if (selectedPaths.Count == 0)
			{
				throw new InvalidDataException("Select a file or folder to extract.");
			}

			var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
			var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
			var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
			var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
			if (writeLogFile)
			{
				AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
			}

			await app.UnpackAsync(
				new UnpackRequest(packagePath, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, OnlyPaths: selectedPaths, WriteLogFile: writeLogFile),
				cancellationToken);

			AppendLog($"Extracted {selectedPaths.Count} item(s) to: {output}");

			if (GetChecked("UnpackOpenOutputCheckBox"))
			{
				TryOpenFolder(output);
			}
		});
	}

		private async void OnUnpackExtractSelectedToTempClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
			progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Extracting selection (temp)..."));

			var packagePath = GetText("UnpackInputTextBox");
			RequireFileExists(packagePath, "Package");

			var selectedPaths = GetSelectedUnpackRelativePaths();
			if (selectedPaths.Count == 0)
			{
				throw new InvalidDataException("Select a file or folder to extract.");
			}

			var output = CreateTempOutputDirectoryFor(packagePath);
			GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = output;

			var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
			var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
			var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
			var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
			if (writeLogFile)
			{
				AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
			}

			await app.UnpackAsync(
				new UnpackRequest(packagePath, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, OnlyPaths: selectedPaths, WriteLogFile: writeLogFile),
				cancellationToken);

			AppendLog($"Extracted {selectedPaths.Count} item(s) to: {output}");

			if (selectedPaths.Count == 1)
			{
				var candidate = MapExtractedPath(output, selectedPaths[0], keepFullPath);
				if (File.Exists(candidate))
				{
					TryOpenFile(candidate);
					return;
				}

				var folderCandidate = Path.GetDirectoryName(candidate);
				if (!string.IsNullOrWhiteSpace(folderCandidate) && Directory.Exists(folderCandidate))
				{
					TryOpenFolder(folderCandidate);
					return;
				}
			}

				TryOpenFolder(output);
			});
		}

		private async void OnUnpackUseSelectedInDecompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Extracting selection (temp)..."));

				var packagePath = GetText("UnpackInputTextBox");
				RequireFileExists(packagePath, "Package");

				var selectedPaths = GetSelectedUnpackRelativePaths();
				if (selectedPaths.Count == 0)
				{
					throw new InvalidDataException("Select a file or folder to use in Decompile.");
				}

				var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
				var comparer = comparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

				var list = GetRequiredControl<ListBox>("UnpackEntriesListBox");
				var listSelected = list.SelectedItems?.OfType<PackageEntryListItem>().ToArray() ?? Array.Empty<PackageEntryListItem>();

				var tree = GetRequiredControl<TreeView>("UnpackTreeView");
				var treeNode = listSelected.Length > 0 ? null : tree.SelectedItem as PackageBrowserNode;
				var selectionIsDirectory = treeNode?.IsDirectory == true;

				var selectedNormalized = selectedPaths.Select(p => p.Replace('\\', '/')).ToArray();
				var selectedMdls = selectedNormalized
					.Where(p => p.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
					.Distinct(StringComparer.OrdinalIgnoreCase)
					.ToArray();
				if (selectedMdls.Length == 0)
				{
					throw new InvalidDataException("Selection must include at least one MDL file (.mdl).");
				}

				var onlyPaths = new HashSet<string>(comparer);
				for (var i = 0; i < selectedNormalized.Length; i++)
				{
					var path = selectedNormalized[i]?.Trim();
					if (!string.IsNullOrWhiteSpace(path))
					{
						onlyPaths.Add(path);
					}
				}

				if (!selectionIsDirectory)
				{
					var allPaths = (unpackEntries ?? unpackFilteredEntries ?? Array.Empty<PackageEntry>())
						.Select(entry => entry.RelativePath.Replace('\\', '/'))
						.ToArray();

					for (var i = 0; i < selectedMdls.Length; i++)
					{
						var mdl = selectedMdls[i];
						var basePath = mdl[..^4];

						for (var j = 0; j < allPaths.Length; j++)
						{
							var candidate = allPaths[j];
							if (candidate.StartsWith(basePath, comparison) && candidate.Length > basePath.Length && candidate[basePath.Length] == '.')
							{
								onlyPaths.Add(candidate);
							}
						}
					}
				}

				var output = CreateTempOutputDirectoryFor(packagePath);
				GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = output;

				var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
				var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
				var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
				var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
				if (writeLogFile)
				{
					AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
				}

				await app.UnpackAsync(
					new UnpackRequest(packagePath, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, OnlyPaths: onlyPaths.OrderBy(p => p, comparer).ToArray(), WriteLogFile: writeLogFile),
					cancellationToken);

				var decompileInput = output;
				if (selectionIsDirectory)
				{
					SetChecked("DecompileIncludeSubfoldersCheckBox", true);

					if (keepFullPath && treeNode is not null && !string.IsNullOrWhiteSpace(treeNode.RelativePath))
					{
						var dirCandidate = Path.GetFullPath(Path.Combine(output, treeNode.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
						if (Directory.Exists(dirCandidate))
						{
							decompileInput = dirCandidate;
						}
					}
				}
				else if (selectedMdls.Length == 1)
				{
					var extractedMdlPath = MapExtractedPath(output, selectedMdls[0], keepFullPath);
					if (!File.Exists(extractedMdlPath))
					{
						throw new FileNotFoundException("Extracted MDL file not found.", extractedMdlPath);
					}

					decompileInput = extractedMdlPath;
				}
				else
				{
					SetChecked("DecompileIncludeSubfoldersCheckBox", true);
				}

				GetRequiredControl<TextBox>("DecompileMdlTextBox").Text = decompileInput;
					if (string.IsNullOrWhiteSpace(GetText("DecompileOutputTextBox")))
					{
						GetRequiredControl<TextBox>("DecompileOutputTextBox").Text = output;
					}

					SelectMainTab("DecompileTabItem");
					AppendLog($"Unpack: routed to Decompile: {decompileInput}");
			});
		}

		private async void OnUnpackUseSelectedInViewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				progress.Report(new StunstickProgress("Unpack", 0, 0, Message: "Extracting model (temp)..."));

				var packagePath = GetText("UnpackInputTextBox");
				RequireFileExists(packagePath, "Package");

				var selectedPaths = GetSelectedUnpackRelativePaths();
				if (selectedPaths.Count != 1)
				{
					throw new InvalidDataException("Select exactly one file to use in View.");
				}

				var selected = selectedPaths[0];
				if (!selected.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidDataException("Selected item must be an MDL file (.mdl).");
				}

				var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
				var selectedNormalized = selected.Replace('\\', '/');
				var basePath = selectedNormalized[..^4];
				var companionPaths = (unpackEntries ?? unpackFilteredEntries ?? Array.Empty<PackageEntry>())
					.Select(entry => entry.RelativePath)
					.Where(path => path.StartsWith(basePath, comparison) && path.Length > basePath.Length && path[basePath.Length] == '.')
					.Distinct(comparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
					.ToArray();

				if (companionPaths.Length == 0)
				{
					companionPaths = new[] { selectedNormalized };
				}

				var output = CreateTempOutputDirectoryFor(packagePath);
				GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = output;

				var verifyCrc = GetChecked("UnpackVerifyCrcCheckBox");
				var verifyMd5 = GetChecked("UnpackVerifyMd5CheckBox");
				var keepFullPath = GetChecked("UnpackKeepFullPathCheckBox");
				var writeLogFile = GetChecked("UnpackWriteLogFileCheckBox");
				if (writeLogFile)
				{
					AppendLog($"Unpack: Writing log: {Path.Combine(Path.GetFullPath(output), "unpack.log")}");
				}

				await app.UnpackAsync(
					new UnpackRequest(packagePath, output, VerifyCrc32: verifyCrc, VerifyMd5: verifyMd5, KeepFullPath: keepFullPath, Progress: progress, OnlyPaths: companionPaths, WriteLogFile: writeLogFile),
					cancellationToken);

				var extractedMdlPath = MapExtractedPath(output, selectedNormalized, keepFullPath);
				if (!File.Exists(extractedMdlPath))
				{
					throw new FileNotFoundException("Extracted MDL file not found.", extractedMdlPath);
				}

				GetRequiredControl<TextBox>("ViewMdlTextBox").Text = extractedMdlPath;
				SelectMainTab("ViewTabItem");

				progress.Report(new StunstickProgress("Preview", 0, 0, CurrentItem: Path.GetFileName(extractedMdlPath), Message: "Loading MDL/VTX/VVD/PHY..."));
				var preview = await MdlPreviewLoader.LoadAsync(extractedMdlPath, lodIndex: 0, includePhysics: true, cancellationToken);

				await Dispatcher.UIThread.InvokeAsync(() =>
				{
					ApplyViewPreview(preview, resetCamera: true);
					ScheduleViewDataViewerUpdate(delayMs: 0);
				});

				var meshTriCount = preview.MeshGeometry?.Triangles.Count ?? 0;
				var phyTriCount = preview.PhysicsGeometry?.Triangles.Count ?? 0;
				AppendLog($"Unpack: routed to View: {extractedMdlPath} (model: {meshTriCount:N0} tris, physics: {phyTriCount:N0} tris)");
			});
		}

	private void OnUnpackTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		var tree = GetRequiredControl<TreeView>("UnpackTreeView");
		var selectedText = GetRequiredControl<TextBlock>("UnpackSelectedEntryTextBlock");

		if (tree.SelectedItem is not PackageBrowserNode node)
		{
			selectedText.Text = string.Empty;
			return;
		}

		if (node.IsDirectory)
		{
			selectedText.Text = string.IsNullOrWhiteSpace(node.RelativePath) ? node.Name : node.RelativePath;
			return;
			}

			var crcText = node.Crc32 is null ? string.Empty : $" CRC32=0x{node.Crc32.Value:x8}";
			selectedText.Text = $"{node.RelativePath} ({FormatUnpackSizeText(node.SizeBytes)}){crcText}";
		}

		private async void OnBrowseUnpackInputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync(
				"Select package",
			fileTypes: new[]
			{
				new FilePickerFileType("Supported packages") { Patterns = new[] { "*.vpk", "*.fpx", "*.gma", "*.apk", "*.hfs" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("UnpackInputTextBox").Text = path;
		}
	}

	private async void OnBrowseUnpackOutputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select output folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("UnpackOutputTextBox").Text = path;
		}
	}

		private string FormatUnpackSizeText(long bytes)
		{
			if (GetChecked("UnpackShowSizesInBytesCheckBox"))
			{
				return $"{bytes:N0} B";
			}

			return FormatBytes(bytes);
		}

	private void UpdateUnpackSavedSearchesComboBox()
	{
		isUnpackSavedSearchesSyncing = true;
		try
		{
			var combo = GetRequiredControl<ComboBox>("UnpackSavedSearchesComboBox");
			var selected = combo.SelectedItem as string;

			var items = unpackSavedSearches
				.Where(s => !string.IsNullOrWhiteSpace(s))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
				.ToArray();

			combo.ItemsSource = items;

			if (!string.IsNullOrWhiteSpace(selected))
			{
				combo.SelectedItem = items.FirstOrDefault(s => string.Equals(s, selected, StringComparison.OrdinalIgnoreCase));
			}
			else
			{
				combo.SelectedItem = null;
			}
		}
		finally
		{
			isUnpackSavedSearchesSyncing = false;
		}
	}

	private void UpdateUnpackEntriesList()
	{
		var listBox = GetRequiredControl<ListBox>("UnpackEntriesListBox");
		var countText = GetRequiredControl<TextBlock>("UnpackEntriesCountTextBlock");
		var tree = GetRequiredControl<TreeView>("UnpackTreeView");
		var selectedText = GetRequiredControl<TextBlock>("UnpackSelectedEntryTextBlock");

		if (unpackEntries is null || unpackEntries.Count == 0)
		{
			listBox.ItemsSource = Array.Empty<PackageEntryListItem>();
			countText.Text = "0 entries";
			selectedText.Text = string.Empty;
			unpackFilteredEntries = null;
			tree.ItemsSource = Array.Empty<PackageBrowserNode>();
			return;
		}

		var query = GetRequiredControl<TextBox>("UnpackSearchTextBox").Text?.Trim();
		unpackFilteredEntries = string.IsNullOrWhiteSpace(query)
			? unpackEntries
			: unpackEntries.Where(entry => entry.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

			listBox.ItemsSource = unpackFilteredEntries
				.Select(entry => new PackageEntryListItem(entry, FormatUnpackSizeText(entry.SizeBytes)))
				.ToArray();

		countText.Text = $"{unpackFilteredEntries.Count} entr{(unpackFilteredEntries.Count == 1 ? "y" : "ies")}";
		selectedText.Text = string.Empty;
		tree.ItemsSource = BuildPackageTree(unpackFilteredEntries);
	}

	private IReadOnlyList<string> GetSelectedUnpackRelativePaths()
	{
		var selected = new List<string>();

		var list = GetRequiredControl<ListBox>("UnpackEntriesListBox");
		var listSelected = list.SelectedItems?.OfType<PackageEntryListItem>().ToArray() ?? Array.Empty<PackageEntryListItem>();
		if (listSelected.Length > 0)
		{
			selected.AddRange(listSelected.Select(item => item.Entry.RelativePath));
			return selected;
		}

		var tree = GetRequiredControl<TreeView>("UnpackTreeView");
		if (tree.SelectedItem is not PackageBrowserNode node)
		{
			return selected;
		}

		if (!node.IsDirectory)
		{
			selected.Add(node.RelativePath);
			return selected;
		}

		if (unpackEntries is null || unpackEntries.Count == 0)
		{
			return selected;
		}

		var prefix = node.RelativePath.Replace('\\', '/').Trim('/');
		var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

		if (string.IsNullOrWhiteSpace(prefix))
		{
			selected.AddRange(unpackEntries.Select(entry => entry.RelativePath));
			return selected;
		}

		var prefixWithSlash = prefix + "/";
		selected.AddRange(unpackEntries
			.Where(entry => entry.RelativePath.StartsWith(prefixWithSlash, comparison))
			.Select(entry => entry.RelativePath));

		return selected;
	}

	private static IReadOnlyList<PackageBrowserNode> BuildPackageTree(IReadOnlyList<PackageEntry> entries)
	{
		var root = new PackageBrowserNode(name: string.Empty, relativePath: string.Empty, isDirectory: true);
		var directoryIndex = new Dictionary<string, PackageBrowserNode>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

		foreach (var entry in entries)
		{
			var path = entry.RelativePath.Replace('\\', '/').TrimStart('/');
			if (string.IsNullOrWhiteSpace(path))
			{
				continue;
			}

			var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
			var current = root;
			var currentPath = string.Empty;

			for (var i = 0; i < parts.Length; i++)
			{
				var part = parts[i];
				var isLeaf = i == parts.Length - 1;

				currentPath = string.IsNullOrEmpty(currentPath) ? part : currentPath + "/" + part;

				if (isLeaf)
				{
					current.Children.Add(new PackageBrowserNode(
						name: part,
						relativePath: currentPath,
						isDirectory: false,
						sizeBytes: entry.SizeBytes,
						crc32: entry.Crc32));
					continue;
				}

				if (!directoryIndex.TryGetValue(currentPath, out var dirNode))
				{
					dirNode = new PackageBrowserNode(name: part, relativePath: currentPath, isDirectory: true);
					directoryIndex[currentPath] = dirNode;
					current.Children.Add(dirNode);
				}

				current = dirNode;
			}
		}

		SortTree(root);
		return root.Children;
	}

	private static void SortTree(PackageBrowserNode node)
	{
		if (node.Children.Count == 0)
		{
			return;
		}

		var ordered = node.Children
			.OrderByDescending(child => child.IsDirectory)
			.ThenBy(child => child.Name, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
			.ToList();

		node.Children.Clear();
		foreach (var child in ordered)
		{
			node.Children.Add(child);
			SortTree(child);
		}
	}

			private static string CreateTempOutputDirectoryFor(string packagePath)
			{
				var baseName = Path.GetFileNameWithoutExtension(packagePath);
				if (string.IsNullOrWhiteSpace(baseName))
				{
				baseName = "package";
			}

			var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
			var root = Path.Combine(Path.GetTempPath(), "Stunstick", "Unpack", $"{baseName}_{stamp}");

		var candidate = root;
		var suffix = 1;
		while (Directory.Exists(candidate))
		{
			candidate = root + $"_{suffix}";
			suffix++;
		}

			Directory.CreateDirectory(candidate);
			return candidate;
		}
}
