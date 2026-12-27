using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App.Pack;
using Stunstick.App.Progress;

namespace Stunstick.Desktop;

// The Pack tab.
public sealed partial class MainWindow
{
	private enum PackInputMode
	{
		SingleFolder = 0,
		ParentOfChildFolders = 1
	}

	private enum PackBatchOutputType
	{
		Vpk = 0,
		Fpx = 1,
		Gma = 2
	}

	private PackInputMode GetPackInputMode()
	{
		return GetComboBoxIndex("PackInputModeComboBox") switch
		{
			1 => PackInputMode.ParentOfChildFolders,
			_ => PackInputMode.SingleFolder
		};
	}

	private PackBatchOutputType GetPackBatchOutputType()
	{
		return GetComboBoxIndex("PackBatchOutputTypeComboBox") switch
		{
			1 => PackBatchOutputType.Fpx,
			2 => PackBatchOutputType.Gma,
			_ => PackBatchOutputType.Vpk
		};
	}

	private void OnPackInputModeChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		UpdatePackUiForMode(convertOutput: true);
	}

	private void OnPackBatchOutputTypeChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		UpdatePackUiForMode(convertOutput: false);
	}

	private void OnPackOutputTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		UpdatePackUiForMode(convertOutput: false);
	}

	private void OnPackOutputParentFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var input = GetText("PackInputTextBox");
			if (string.IsNullOrWhiteSpace(input))
			{
				AppendLog("Pack: enter an input folder first.");
				return;
			}

			var inputFullPath = Path.GetFullPath(input);
			var mode = GetPackInputMode();
			var multiFile = GetChecked("PackMultiFileCheckBox");

			if (mode == PackInputMode.ParentOfChildFolders)
			{
				GetRequiredControl<TextBox>("PackOutputTextBox").Text = inputFullPath;
				return;
			}

			var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(inputFullPath));
			if (string.IsNullOrWhiteSpace(parent))
			{
				parent = ".";
			}

			var outputPath = GetPackPresetOutputFilePath(inputFullPath, parent, multiFile);
			GetRequiredControl<TextBox>("PackOutputTextBox").Text = outputPath;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnPackOutputSameFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var input = GetText("PackInputTextBox");
			if (string.IsNullOrWhiteSpace(input))
			{
				AppendLog("Pack: enter an input folder first.");
				return;
			}

			var inputFullPath = Path.GetFullPath(input);
			var mode = GetPackInputMode();
			if (mode == PackInputMode.ParentOfChildFolders)
			{
				AppendLog("Pack: Same folder preset is only for single-folder mode.");
				return;
			}

			var multiFile = GetChecked("PackMultiFileCheckBox");
			var outputPath = GetPackPresetOutputFilePath(inputFullPath, inputFullPath, multiFile);
			GetRequiredControl<TextBox>("PackOutputTextBox").Text = outputPath;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnPackOutputWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var input = GetText("PackInputTextBox");
			if (string.IsNullOrWhiteSpace(input))
			{
				AppendLog("Pack: enter an input folder first.");
				return;
			}

			var inputFullPath = Path.GetFullPath(input);
			var mode = GetPackInputMode();
			var multiFile = GetChecked("PackMultiFileCheckBox");

			var workFolder = Path.Combine(GetWorkFolder(), "Pack");
			if (mode == PackInputMode.ParentOfChildFolders)
			{
				GetRequiredControl<TextBox>("PackOutputTextBox").Text = workFolder;
				return;
			}

			var outputPath = GetPackPresetOutputFilePath(inputFullPath, workFolder, multiFile);
			GetRequiredControl<TextBox>("PackOutputTextBox").Text = outputPath;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private string GetPackPresetOutputFilePath(string inputDirectory, string outputDirectory, bool multiFile)
	{
		var outputText = GetText("PackOutputTextBox");
		var extension = ".vpk";
		try
		{
			var ext = Path.GetExtension(outputText).Trim();
			if (string.Equals(ext, ".vpk", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(ext, ".fpx", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(ext, ".gma", StringComparison.OrdinalIgnoreCase))
			{
				extension = ext.ToLowerInvariant();
			}
		}
		catch
		{
		}

		var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(inputDirectory));
		if (string.IsNullOrWhiteSpace(name))
		{
			name = "package";
		}

		if (extension == ".gma")
		{
			return Path.Combine(outputDirectory, $"{name}.gma");
		}

		if (multiFile)
		{
			var dirSuffix = extension == ".fpx" ? "_fdr" : "_dir";
			return Path.Combine(outputDirectory, $"{name}{dirSuffix}{extension}");
		}

		return Path.Combine(outputDirectory, $"{name}{extension}");
	}

	private void OnPackSkipCurrentFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			packSkipCurrentFolderCancellation?.Cancel();
		}
		catch
		{
		}
	}

	private void UpdatePackUiForMode(bool convertOutput)
	{
		var mode = GetPackInputMode();
		var isBatch = mode == PackInputMode.ParentOfChildFolders;

		var inputBox = GetRequiredControl<TextBox>("PackInputTextBox");
		var outputLabel = GetRequiredControl<TextBlock>("PackOutputLabelTextBlock");
		var outputBox = GetRequiredControl<TextBox>("PackOutputTextBox");
		var outputBrowseButton = GetRequiredControl<Button>("PackOutputBrowseButton");
		var batchTypeLabel = GetRequiredControl<TextBlock>("PackBatchOutputTypeLabelTextBlock");
		var batchTypeComboBox = GetRequiredControl<ComboBox>("PackBatchOutputTypeComboBox");
		var skipButton = GetRequiredControl<Button>("PackSkipCurrentFolderButton");

		batchTypeLabel.IsVisible = isBatch;
		batchTypeComboBox.IsVisible = isBatch;
		skipButton.IsVisible = isBatch;
		skipButton.IsEnabled = false;

		if (isBatch)
		{
			inputBox.Watermark = "parent folder";
			outputLabel.Text = "Output folder";
			outputBox.Watermark = "output folder";
			outputBrowseButton.Content = "Browse folder";
			outputBox.Tag = "folder";

			if (convertOutput)
			{
				try
				{
					var output = outputBox.Text?.Trim();
					if (!string.IsNullOrWhiteSpace(output) && Path.HasExtension(output))
					{
						var outputDir = Path.GetDirectoryName(output);
						if (!string.IsNullOrWhiteSpace(outputDir))
						{
							outputBox.Text = outputDir;
						}
					}
				}
				catch
				{
				}
			}
		}
		else
		{
			inputBox.Watermark = "folder";
			outputLabel.Text = "Output file";
			outputBox.Watermark = "path/to/pak01_dir.vpk";
			outputBrowseButton.Content = "Browse file";
			outputBox.Tag = "file";

			if (convertOutput)
			{
				try
				{
					var output = outputBox.Text?.Trim();
					if (!string.IsNullOrWhiteSpace(output) && !Path.HasExtension(output) && (Directory.Exists(output) || output.EndsWith(Path.DirectorySeparatorChar)))
					{
						outputBox.Text = Path.Combine(output, "pak01_dir.vpk");
					}
				}
				catch
				{
				}
			}
		}

		var isGmaOutput = isBatch && GetPackBatchOutputType() == PackBatchOutputType.Gma;
		if (!isBatch)
		{
			try
			{
				isGmaOutput = string.Equals(
					Path.GetExtension(GetText("PackOutputTextBox")).Trim(),
					".gma",
					StringComparison.OrdinalIgnoreCase);
			}
			catch
			{
				isGmaOutput = false;
			}
		}

		GetRequiredControl<StackPanel>("PackVpkOptionsPanel").IsEnabled = !isGmaOutput;
		GetRequiredControl<TextBox>("PackSplitMbTextBox").IsEnabled = !isGmaOutput;
		GetRequiredControl<TextBox>("PackPreloadBytesTextBox").IsEnabled = !isGmaOutput;
		GetRequiredControl<ComboBox>("PackVpkVersionComboBox").IsEnabled = !isGmaOutput;
		GetRequiredControl<TextBlock>("PackGmaAddonJsonLabelTextBlock").IsVisible = isGmaOutput;
		GetRequiredControl<StackPanel>("PackGmaAddonJsonPanel").IsVisible = isGmaOutput;
	}

	private static string GetPackBatchExtension(PackBatchOutputType type)
	{
		return type switch
		{
			PackBatchOutputType.Fpx => ".fpx",
			PackBatchOutputType.Gma => ".gma",
			_ => ".vpk"
		};
	}

	private static string GetPackBatchOutputPath(string inputDirectory, string outputDirectory, PackBatchOutputType type, bool multiFile)
	{
		var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(inputDirectory));
		if (string.IsNullOrWhiteSpace(name))
		{
			name = "package";
		}

		if (type == PackBatchOutputType.Gma)
		{
			return Path.Combine(outputDirectory, $"{name}.gma");
		}

		var extension = GetPackBatchExtension(type);
		if (!multiFile)
		{
			return Path.Combine(outputDirectory, $"{name}{extension}");
		}

		var dirSuffix = type == PackBatchOutputType.Fpx ? "_fdr" : "_dir";
		return Path.Combine(outputDirectory, $"{name}{dirSuffix}{extension}");
	}

	private static HashSet<string> GetExistingPackOutputPaths(string outputPath, bool multiFile)
	{
		var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
		var outputs = new HashSet<string>(comparer);

		if (string.IsNullOrWhiteSpace(outputPath))
		{
			return outputs;
		}

		var fullOutputPath = Path.GetFullPath(outputPath);
		if (File.Exists(fullOutputPath))
		{
			outputs.Add(fullOutputPath);
		}

		if (!multiFile)
		{
			return outputs;
		}

		var directory = Path.GetDirectoryName(fullOutputPath);
		if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
		{
			return outputs;
		}

		var extension = Path.GetExtension(fullOutputPath);
		var baseName = Path.GetFileNameWithoutExtension(fullOutputPath);
		var prefix = baseName;
		if (baseName.EndsWith("_dir", StringComparison.OrdinalIgnoreCase))
		{
			prefix = baseName[..^"_dir".Length];
		}
		else if (baseName.EndsWith("_fdr", StringComparison.OrdinalIgnoreCase))
		{
			prefix = baseName[..^"_fdr".Length];
		}

		foreach (var file in Directory.EnumerateFiles(directory, $"{prefix}_???{extension}", SearchOption.TopDirectoryOnly))
		{
			outputs.Add(Path.GetFullPath(file));
		}

		return outputs;
	}

		private static void TryCleanupPackOutputs(string outputPath, bool multiFile, HashSet<string> preExistingOutputs)
		{
		if (string.IsNullOrWhiteSpace(outputPath))
		{
			return;
		}

		var currentOutputs = GetExistingPackOutputPaths(outputPath, multiFile);
		foreach (var file in currentOutputs)
		{
			if (preExistingOutputs.Contains(file))
			{
				continue;
			}

			try
			{
				if (File.Exists(file))
				{
					File.Delete(file);
				}
			}
			catch
			{
			}
			}
		}

		private static readonly string[] RecommendedGmaIgnorePatterns =
		{
			".git/",
			".github/",
			".vs/",
			".vscode/",
			".idea/",
			".svn/",
			".hg/",
			"bin/",
			"obj/",
			"node_modules/",
			"__pycache__/",
			".venv/",
			".pytest_cache/",
			".DS_Store",
			"Thumbs.db",
			"desktop.ini",
			".gitignore",
			".gitattributes",
			".gitmodules"
		};

		private static IReadOnlyList<string> ParseGmaIgnorePatterns(string? input)
		{
			if (string.IsNullOrWhiteSpace(input))
			{
			return Array.Empty<string>();
		}

		var parts = input
			.Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Where(p => !string.IsNullOrWhiteSpace(p))
			.Select(p => p.Trim())
			.Where(p => p.Length > 0)
			.Distinct(StringComparer.Ordinal)
			.ToArray();

		return parts.Length == 0 ? Array.Empty<string>() : parts;
	}

	private static IReadOnlyList<string> ParseGmaTags(string? input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return Array.Empty<string>();
		}

		var parts = input
			.Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Where(p => !string.IsNullOrWhiteSpace(p))
			.Select(p => p.Trim())
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();

		return parts.Length == 0 ? Array.Empty<string>() : parts;
	}

	private void EnsureGmaAddonJsonExists(string inputDirectory, bool isBatchChildFolder)
	{
		var addonJsonPath = Path.Combine(inputDirectory, "addon.json");
		if (File.Exists(addonJsonPath))
		{
			return;
		}

		if (!GetChecked("PackGmaCreateAddonJsonCheckBox"))
		{
			throw new InvalidDataException("GMA packing requires an addon.json in the input folder. Enable \"Create addon.json if missing\" in Pack → GMA addon.json, or add addon.json manually.");
		}

		var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(inputDirectory));
		if (string.IsNullOrWhiteSpace(folderName))
		{
			folderName = "addon";
		}

		var title = GetText("PackGmaTitleTextBox");
		if (isBatchChildFolder || string.IsNullOrWhiteSpace(title))
		{
			title = folderName;
		}

		var description = GetText("PackGmaDescriptionTextBox") ?? string.Empty;
		var author = GetText("PackGmaAuthorTextBox") ?? string.Empty;

		var versionText = GetText("PackGmaVersionTextBox");
		var version = 1u;
		if (!string.IsNullOrWhiteSpace(versionText))
		{
			if (!uint.TryParse(versionText.Trim(), out version) || version == 0)
			{
				throw new InvalidDataException("GMA addon.json Version must be a positive integer.");
			}
		}

			var ignore = ParseGmaIgnorePatterns(GetText("PackGmaIgnoreTextBox"));
			var mergedIgnore = new List<string>(ignore.Count + RecommendedGmaIgnorePatterns.Length);
			var ignoreSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var pattern in ignore)
			{
				if (!string.IsNullOrWhiteSpace(pattern) && ignoreSet.Add(pattern.Trim()))
				{
					mergedIgnore.Add(pattern.Trim());
				}
			}

			foreach (var pattern in RecommendedGmaIgnorePatterns)
			{
				if (!string.IsNullOrWhiteSpace(pattern) && ignoreSet.Add(pattern.Trim()))
				{
					mergedIgnore.Add(pattern.Trim());
				}
			}

			ignore = mergedIgnore;
			var tags = ParseGmaTags(GetText("PackGmaTagsTextBox"));

			var json = GmaAddonJson.Create(title, GetComboBoxText("PackGmaTypeComboBox"), description, author, version, tags, ignore);

		File.WriteAllText(addonJsonPath, json);
		AppendLog($"Pack: wrote addon.json: {addonJsonPath}");
	}

	private async void OnPackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Pack", 0, 0, Message: "Starting..."));

				var input = GetText("PackInputTextBox");
				RequireDirectoryExists(input, GetPackInputMode() == PackInputMode.ParentOfChildFolders ? "Input parent folder" : "Input folder");
				var multiFile = GetChecked("PackMultiFileCheckBox");
				var withMd5 = GetChecked("PackWithMd5CheckBox");
				var writeLogFile = GetChecked("PackWriteLogFileCheckBox");
				var vpkToolPath = GetText("PackVpkToolTextBox");
				var directOptions = GetText("PackDirectOptionsTextBox");
				var splitMbText = GetText("PackSplitMbTextBox");
				long? maxArchiveSizeBytes = null;
				if (!string.IsNullOrWhiteSpace(splitMbText))
				{
					if (!long.TryParse(splitMbText, out var mb) || mb <= 0)
				{
					throw new InvalidDataException("Invalid split size (MB).");
				}

				maxArchiveSizeBytes = mb * 1024L * 1024L;
			}

			var preloadBytesText = GetText("PackPreloadBytesTextBox");
			var preloadBytes = 0;
			if (!string.IsNullOrWhiteSpace(preloadBytesText))
			{
				if (!int.TryParse(preloadBytesText, out preloadBytes) || preloadBytes < 0 || preloadBytes > ushort.MaxValue)
				{
					throw new InvalidDataException($"Invalid preload bytes value (expected 0 to {ushort.MaxValue}).");
				}
			}

			var versionText = GetComboBoxText("PackVpkVersionComboBox") ?? "1";
			var version = uint.TryParse(versionText, out var parsed) ? parsed : 1;

			var mode = GetPackInputMode();
			if (mode == PackInputMode.SingleFolder)
			{
				var output = GetText("PackOutputTextBox");
				RequireNonEmpty(output, "Output file");

				var outputExtension = Path.GetExtension(output).Trim().ToLowerInvariant();
				if (outputExtension == ".gma")
				{
					EnsureGmaAddonJsonExists(input, isBatchChildFolder: false);
				}

				ValidatePackOptions(input, output, multiFile, withMd5, version);

				if (outputExtension == ".gma" && (multiFile || withMd5 || maxArchiveSizeBytes is not null || version != 1 || preloadBytes != 0))
				{
					AppendLog("Note: GMA output ignores VPK options (multi-file/split/version/MD5/preload).");
				}

					await app.PackAsync(
						new PackRequest(
							InputDirectory: input,
							OutputPackagePath: output,
							MultiFile: multiFile,
							MaxArchiveSizeBytes: maxArchiveSizeBytes,
							PreloadBytes: preloadBytes,
							VpkVersion: version,
							IncludeMd5Sections: withMd5,
							VpkToolPath: vpkToolPath,
							WriteLogFile: writeLogFile,
							DirectOptions: directOptions,
							IgnoreWhitelistWarnings: GetChecked("PackGmaIgnoreWhitelistCheckBox"),
							ReportWarning: warning => AppendLog($"Warning: {warning}"),
							Progress: progress),
						cancellationToken);

				AppendLog($"Packed to: {output}");

				if (GetChecked("PackOpenOutputCheckBox"))
				{
					var outputDir = Path.GetDirectoryName(Path.GetFullPath(output));
					if (!string.IsNullOrWhiteSpace(outputDir))
					{
						TryOpenFolder(outputDir);
					}
				}

				return;
			}

			var outputDirectory = GetText("PackOutputTextBox");
			RequireNonEmpty(outputDirectory, "Output folder");
			Directory.CreateDirectory(outputDirectory);

			var outputType = GetPackBatchOutputType();
			var multiFileForBatch = outputType == PackBatchOutputType.Gma ? false : multiFile;
			var outputExtensionForMode = GetPackBatchExtension(outputType);
			if (outputType == PackBatchOutputType.Gma && (multiFile || withMd5 || maxArchiveSizeBytes is not null || version != 1 || preloadBytes != 0))
			{
				AppendLog("Note: GMA output ignores VPK options (multi-file/split/version/MD5/preload).");
			}

			var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
			var childFolders = Directory.EnumerateDirectories(input, "*", SearchOption.TopDirectoryOnly)
				.OrderBy(p => p, comparer)
				.ToArray();

			if (childFolders.Length == 0)
			{
				throw new InvalidDataException("No child folders found in the selected parent folder.");
			}

			var skipButton = GetRequiredControl<Button>("PackSkipCurrentFolderButton");
			skipButton.IsEnabled = false;

			var successes = 0;
			var failures = 0;
			var skipped = 0;

			try
			{
				for (var i = 0; i < childFolders.Length; i++)
				{
					cancellationToken.ThrowIfCancellationRequested();
					var childFolder = childFolders[i];
					var childName = Path.GetFileName(Path.TrimEndingDirectorySeparator(childFolder));
					progress.Report(new StunstickProgress("Pack", i, childFolders.Length, CurrentItem: childName));

					var outputPath = GetPackBatchOutputPath(childFolder, outputDirectory, outputType, multiFileForBatch);

					HashSet<string> preExistingOutputs = GetExistingPackOutputPaths(outputPath, multiFileForBatch);
					CancellationTokenSource? itemCancellation = null;

					try
					{
						if (outputType == PackBatchOutputType.Gma)
						{
							EnsureGmaAddonJsonExists(childFolder, isBatchChildFolder: true);
						}

						ValidatePackOptions(childFolder, outputPath, multiFileForBatch, withMd5, version);

						itemCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
						packSkipCurrentFolderCancellation = itemCancellation;
						skipButton.IsEnabled = true;

							await app.PackAsync(
								new PackRequest(
									InputDirectory: childFolder,
									OutputPackagePath: outputPath,
									MultiFile: multiFileForBatch,
									MaxArchiveSizeBytes: maxArchiveSizeBytes,
									PreloadBytes: preloadBytes,
									VpkVersion: version,
									IncludeMd5Sections: withMd5,
									VpkToolPath: vpkToolPath,
									WriteLogFile: writeLogFile,
									DirectOptions: directOptions,
									IgnoreWhitelistWarnings: GetChecked("PackGmaIgnoreWhitelistCheckBox"),
									ReportWarning: warning => AppendLog($"Warning: {warning}"),
									Progress: progress),
								itemCancellation.Token);

						successes++;
						AppendLog($"Packed: {childName} → {outputPath}");
					}
					catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
					{
						skipped++;
						TryCleanupPackOutputs(outputPath, multiFileForBatch, preExistingOutputs);
						AppendLog($"Skipped: {childName}");
					}
					catch (Exception ex)
					{
						failures++;
						AppendLog($"Pack failed: {childName}: {ex.Message}");
					}
					finally
					{
						skipButton.IsEnabled = false;

						if (itemCancellation is not null)
						{
							if (ReferenceEquals(packSkipCurrentFolderCancellation, itemCancellation))
							{
								packSkipCurrentFolderCancellation = null;
							}

							itemCancellation.Dispose();
						}
					}
				}
			}
			finally
			{
				packSkipCurrentFolderCancellation = null;
				skipButton.IsEnabled = false;
				progress.Report(new StunstickProgress("Pack", childFolders.Length, childFolders.Length, Message: "Done"));
			}

			AppendLog($"Pack batch finished ({outputExtensionForMode}): {successes} succeeded, {skipped} skipped, {failures} failed.");

			if (GetChecked("PackOpenOutputCheckBox"))
			{
				TryOpenFolder(outputDirectory);
			}
			});
		}

		private void OnPackUseInPublishClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var mode = GetPackInputMode();
				if (mode != PackInputMode.SingleFolder)
				{
					AppendLog("Pack: switch to \"Single folder\" mode to use in Publish.");
					return;
				}

				var outputPath = GetText("PackOutputTextBox");
				RequireNonEmpty(outputPath, "Output file");

				var contentPath = Path.GetFullPath(outputPath);

				SetText("WorkshopPublishContentTextBox", contentPath);
				SelectMainTab("WorkshopTabItem");
				GetRequiredControl<TabControl>("WorkshopTabControl").SelectedIndex = 1;

				AppendLog($"Pack: routed to Workshop Publish: {contentPath}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

	private async void OnBrowsePackInputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var title = GetPackInputMode() == PackInputMode.ParentOfChildFolders
			? "Select parent folder"
			: "Select input folder";
		var path = await BrowseFolderAsync(title);
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("PackInputTextBox").Text = path;
		}
	}

	private async void OnBrowsePackOutputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		if (GetPackInputMode() == PackInputMode.ParentOfChildFolders)
		{
			var folder = await BrowseFolderAsync("Select output folder");
			if (!string.IsNullOrWhiteSpace(folder))
			{
				GetRequiredControl<TextBox>("PackOutputTextBox").Text = folder;
			}

			return;
		}

		var path = await BrowseSaveFileAsync(
			"Select output package",
			fileTypes: new[]
			{
				new FilePickerFileType("VPK") { Patterns = new[] { "*.vpk" } },
				new FilePickerFileType("FPX") { Patterns = new[] { "*.fpx" } },
				new FilePickerFileType("GMA") { Patterns = new[] { "*.gma" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			},
			defaultExtension: "vpk",
			suggestedFileName: "pak01_dir.vpk");

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("PackOutputTextBox").Text = path;
		}
	}

	private async void OnBrowsePackVpkToolClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select VPK tool",
			fileTypes: new[]
			{
				new FilePickerFileType("VPK tool") { Patterns = new[] { "vpk*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("PackVpkToolTextBox").Text = path;
		}
	}

	private static void ValidatePackOptions(string inputDirectory, string outputPath, bool multiFile, bool withMd5, uint vpkVersion)
	{
		var extension = Path.GetExtension(outputPath).Trim().ToLowerInvariant();
		if (extension is ".vpk" or ".fpx")
		{
			if (vpkVersion is not 1 and not 2)
			{
				throw new InvalidDataException("VPK Version must be 1 or 2.");
			}

			if (withMd5 && vpkVersion != 2)
			{
				throw new InvalidDataException("Write MD5 sections requires VPK Version 2.");
			}

			if (multiFile)
			{
				var expectedDirectorySuffix = extension == ".fpx" ? "_fdr" : "_dir";
				var baseName = Path.GetFileNameWithoutExtension(outputPath);
				if (!baseName.EndsWith(expectedDirectorySuffix, StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidDataException($"Multi-file output path must end with \"{expectedDirectorySuffix}{extension}\".");
				}
			}

			return;
		}

		if (extension == ".gma")
		{
			var addonJsonPath = Path.Combine(inputDirectory, "addon.json");
			if (!File.Exists(addonJsonPath))
			{
				throw new InvalidDataException("GMA packing requires an addon.json in the input folder.");
			}

			return;
		}

		throw new InvalidDataException($"Unsupported output type: {extension}");
	}
}
