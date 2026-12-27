using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App.Progress;
using Stunstick.App.Toolchain;
using System.Text.RegularExpressions;

namespace Stunstick.Desktop;

// The Compile tab.
public sealed partial class MainWindow
{
		private async void OnCompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				progress.Report(new StunstickProgress("Compile", 0, 0, Message: "Launching..."));

				var qcPath = GetText("CompileQcTextBox");
				RequireNonEmpty(qcPath, "QC file/folder");
				var gameDir = GetText("CompileGameDirTextBox");
				var studiomdl = GetText("CompileStudioMdlTextBox");
				var steamAppId = ParseUInt(GetText("CompileSteamAppIdTextBox"), "Steam AppID");
				var steamRoot = GetText("CompileSteamRootTextBox");
				var winePrefix = GetText("CompileWinePrefixTextBox");
				var wineCmd = GetText("CompileWineCommandTextBox");
				var noP4 = GetChecked("CompileNoP4CheckBox");
				var verbose = GetChecked("CompileVerboseCheckBox");
				var includeSubfolders = GetChecked("CompileIncludeSubfoldersCheckBox");
				var defineBones = GetChecked("CompileDefineBonesCheckBox");
				var defineBonesWriteQci = GetChecked("CompileDefineBonesWriteQciFileCheckBox");
					var defineBonesFileName = GetText("CompileDefineBonesQciFileNameTextBox");
					var defineBonesOverwrite = GetChecked("CompileDefineBonesOverwriteQciFileCheckBox");
					var defineBonesModifyQc = GetChecked("CompileDefineBonesModifyQcFileCheckBox");
					var directOptions = GetText("CompileDirectOptionsTextBox");
						var writeLogFile = GetChecked("CompileWriteLogFileCheckBox");
						var copyOutput = GetChecked("CompileCopyOutputCheckBox");
						var outputCopyFolder = GetText("CompileOutputCopyFolderTextBox");

				var resolvedGameDir = ResolveGameDirectory(gameDir, steamAppId, steamRoot);

				ValidateToolLaunchInputs(studiomdl, gameDir, steamAppId, steamRoot, "StudioMDL");

				if (copyOutput)
				{
					RequireNonEmpty(outputCopyFolder, "Output folder");
					Directory.CreateDirectory(outputCopyFolder);
				}

					var output = new Progress<string>(AppendLog);

					if (File.Exists(qcPath))
					{
					var exitCode = await app.CompileWithStudioMdlAsync(
						new StudioMdlCompileRequest(
							StudioMdlPath: string.IsNullOrWhiteSpace(studiomdl) ? null : studiomdl,
							QcPath: qcPath,
							GameDirectory: string.IsNullOrWhiteSpace(gameDir) ? null : gameDir,
							SteamAppId: steamAppId,
							SteamRoot: string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot,
							WineOptions: new WineOptions(
								Prefix: string.IsNullOrWhiteSpace(winePrefix) ? null : winePrefix,
								WineCommand: string.IsNullOrWhiteSpace(wineCmd) ? "wine" : wineCmd),
							NoP4: noP4,
							Verbose: verbose,
							DefineBones: defineBones,
							DefineBonesCreateQciFile: defineBonesWriteQci,
							DefineBonesQciFileName: string.IsNullOrWhiteSpace(defineBonesFileName) ? "DefineBones" : defineBonesFileName,
									DefineBonesOverwriteQciFile: defineBonesOverwrite,
									DefineBonesModifyQcFile: defineBonesModifyQc,
									DirectOptions: string.IsNullOrWhiteSpace(directOptions) ? null : directOptions,
									WriteLogFile: writeLogFile,
									Output: output),
								cancellationToken);

						lastCompileOutputMdlPath = null;
						if (exitCode == 0)
						{
							var lookupGameDir = resolvedGameDir;
							if (string.IsNullOrWhiteSpace(lookupGameDir))
							{
								try
								{
									lookupGameDir = Path.GetDirectoryName(Path.GetFullPath(qcPath));
								}
								catch
								{
									lookupGameDir = null;
								}

								if (!string.IsNullOrWhiteSpace(lookupGameDir))
								{
									AppendLog($"Compile: Game Dir not set; using QC folder for output discovery: {lookupGameDir}");
								}
							}

							var compiledModelPath = TryGetCompiledModelPath(qcPath, lookupGameDir, copyOutput ? outputCopyFolder : null);
							if (!string.IsNullOrWhiteSpace(compiledModelPath) && File.Exists(compiledModelPath))
							{
								lastCompileOutputMdlPath = Path.GetFullPath(compiledModelPath);
								AppendLog($"Compile output model: {lastCompileOutputMdlPath}");
							}

							if (copyOutput)
							{
								var copied = TryCopyCompileOutputs(qcPath, lookupGameDir, outputCopyFolder, cancellationToken);
								if (!string.IsNullOrWhiteSpace(copied) && File.Exists(copied))
								{
									lastCompileOutputMdlPath = copied;
									AppendLog($"Compile copied model: {copied}");
								}
							}
						}

						AppendLog($"Compile exit code: {exitCode}");
					}
				else if (Directory.Exists(qcPath))
				{
					lastCompileOutputMdlPath = null;

					var search = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
					var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
					var qcFiles = Directory.EnumerateFiles(qcPath, "*.qc", search)
						.OrderBy(p => p, comparer)
						.ToArray();

					if (qcFiles.Length == 0)
					{
						throw new InvalidDataException("No .qc files found in the selected folder.");
					}

					var failures = 0;
					for (var i = 0; i < qcFiles.Length; i++)
					{
						cancellationToken.ThrowIfCancellationRequested();

						var qcFile = qcFiles[i];
						progress.Report(new StunstickProgress("Compile", i, qcFiles.Length, CurrentItem: Path.GetFileName(qcFile)));

						var qciName = string.IsNullOrWhiteSpace(defineBonesFileName) ? "DefineBones" : defineBonesFileName;
						if (defineBonesWriteQci)
						{
							qciName = $"{Path.GetFileNameWithoutExtension(qcFile)}_{qciName}";
						}

						try
						{
							var exitCode = await app.CompileWithStudioMdlAsync(
								new StudioMdlCompileRequest(
									StudioMdlPath: string.IsNullOrWhiteSpace(studiomdl) ? null : studiomdl,
									QcPath: qcFile,
									GameDirectory: string.IsNullOrWhiteSpace(gameDir) ? null : gameDir,
									SteamAppId: steamAppId,
									SteamRoot: string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot,
									WineOptions: new WineOptions(
										Prefix: string.IsNullOrWhiteSpace(winePrefix) ? null : winePrefix,
										WineCommand: string.IsNullOrWhiteSpace(wineCmd) ? "wine" : wineCmd),
									NoP4: noP4,
									Verbose: verbose,
									DefineBones: defineBones,
									DefineBonesCreateQciFile: defineBonesWriteQci,
									DefineBonesQciFileName: qciName,
											DefineBonesOverwriteQciFile: defineBonesOverwrite,
											DefineBonesModifyQcFile: defineBonesModifyQc,
											DirectOptions: string.IsNullOrWhiteSpace(directOptions) ? null : directOptions,
											WriteLogFile: writeLogFile,
											Output: output),
										cancellationToken);

						if (exitCode != 0)
						{
							failures++;
							AppendLog($"Compile failed (exit {exitCode}): {qcFile}");
						}
						else if (copyOutput)
						{
							var lookupGameDir = resolvedGameDir;
							if (string.IsNullOrWhiteSpace(lookupGameDir))
							{
								try
								{
									lookupGameDir = Path.GetDirectoryName(Path.GetFullPath(qcFile));
								}
								catch
								{
									lookupGameDir = null;
								}
							}

							var copied = TryCopyCompileOutputs(qcFile, lookupGameDir, outputCopyFolder, cancellationToken);
							if (!string.IsNullOrWhiteSpace(copied) && File.Exists(copied))
							{
								lastCompileOutputMdlPath = copied;
								AppendLog($"Compile copied model: {copied}");
							}
						}
							}
							catch (Exception ex)
							{
								failures++;
								AppendLog($"Compile failed: {qcFile}: {ex.Message}");
						}
					}

					progress.Report(new StunstickProgress("Compile", qcFiles.Length, qcFiles.Length, Message: "Done"));
					AppendLog($"Compile finished: {qcFiles.Length - failures} succeeded, {failures} failed.");
				}
				else
				{
					throw new FileNotFoundException("QC file/folder not found.", qcPath);
				}
				});
			}

		private void OnCompileUseInViewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var qcPath = GetText("CompileQcTextBox");
				if (Directory.Exists(qcPath))
				{
					AppendLog("Compile: folder input selected. Select a single QC file to use in View.");
					return;
				}

			var gameDir = GetText("CompileGameDirTextBox");
			var steamAppId = ParseUInt(GetText("CompileSteamAppIdTextBox"), "Steam AppID");
			var steamRoot = GetText("CompileSteamRootTextBox");
			var copyOutput = GetChecked("CompileCopyOutputCheckBox");
			var copyOutputFolder = GetText("CompileOutputCopyFolderTextBox");

			var mdlPath = string.IsNullOrWhiteSpace(lastCompileOutputMdlPath) ? null : lastCompileOutputMdlPath;
			if (string.IsNullOrWhiteSpace(mdlPath) || !File.Exists(mdlPath))
			{
				var resolvedGameDir = ResolveGameDirectory(gameDir, steamAppId, steamRoot);
				var lookupGameDir = resolvedGameDir;
				if (string.IsNullOrWhiteSpace(lookupGameDir))
				{
					try
					{
						lookupGameDir = Path.GetDirectoryName(Path.GetFullPath(qcPath));
					}
					catch
					{
						lookupGameDir = null;
					}
				}

				var candidate = TryGetCompiledModelPath(qcPath, lookupGameDir, copyOutput ? copyOutputFolder : null);
				if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
				{
					mdlPath = Path.GetFullPath(candidate);
					lastCompileOutputMdlPath = mdlPath;
				}
				}

				if (string.IsNullOrWhiteSpace(mdlPath))
				{
					AppendLog("Compile: could not locate compiled MDL. Ensure QC has $modelname and a valid Game Dir (or Steam AppID).");
					return;
				}

				var view = GetRequiredControl<TextBox>("ViewMdlTextBox");
				view.Text = mdlPath;

				var compileGameDir = GetText("CompileGameDirTextBox");
				if (!string.IsNullOrWhiteSpace(compileGameDir))
				{
					SetText("ViewGameDirTextBox", compileGameDir);
				}

				SetText("ViewSteamAppIdTextBox", GetText("CompileSteamAppIdTextBox"));
				SetText("ViewSteamRootTextBox", GetText("CompileSteamRootTextBox"));
				SetText("ViewWinePrefixTextBox", GetText("CompileWinePrefixTextBox"));
				SetText("ViewWineCommandTextBox", GetText("CompileWineCommandTextBox"));

				SelectMainTab("ViewTabItem");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private async void OnBrowseCompileQcClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync(
				"Select QC",
				fileTypes: new[]
			{
				new FilePickerFileType("QC") { Patterns = new[] { "*.qc" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("CompileQcTextBox").Text = path;
			}
		}

		private async void OnBrowseCompileQcFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select folder containing .qc files");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("CompileQcTextBox").Text = path;
			}
		}

		private async void OnBrowseCompileGameDirClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select game folder");
			if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("CompileGameDirTextBox").Text = path;
		}
	}

	private async void OnBrowseCompileStudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select StudioMDL",
			fileTypes: new[]
			{
				new FilePickerFileType("StudioMDL") { Patterns = new[] { "studiomdl*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("CompileStudioMdlTextBox").Text = path;
		}
	}

	private void OnCompileUseBundledStudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var bundled = ToolchainDiscovery.FindBundledStudioMdlPath();
			if (string.IsNullOrWhiteSpace(bundled))
			{
				AppendLog("Bundled StudioMDL not found. Build it via scripts/toolchain/build_studiomdl.sh (or build_studiomdl.ps1 on Windows).");
				return;
			}

			GetRequiredControl<TextBox>("CompileStudioMdlTextBox").Text = bundled;
			AppendLog($"Compile: using bundled StudioMDL: {bundled}");
			if (!OperatingSystem.IsWindows() && !bundled.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				AppendLog("Compile: NOTE: On Linux/macOS, the bundled (internal) StudioMDL does not generate .phy files. Use studiomdl.exe via Wine/Proton if you need collision output.");
			}
		}
		catch (Exception ex)
		{
			AppendLog($"Compile: failed to set bundled StudioMDL: {ex.Message}");
		}
	}

	private async void OnCompileStudioMdlPhyInfoClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var message = OperatingSystem.IsWindows()
				? "On Windows, StudioMDL generates .phy when your QC uses $collisionmodel/$collisionjoints."
				: "On Linux/macOS, the bundled (internal) StudioMDL does not generate .phy files. If your QC uses $collisionmodel/$collisionjoints and you need .phy output, use a Windows studiomdl.exe via Wine/Proton (e.g. Source SDK Base 2013).";

			var dialog = new InfoWindow("About .phy generation", message);
			await dialog.ShowDialog(this);
		}
		catch (Exception ex)
		{
			AppendLog($"Compile: failed to show .phy info: {ex.Message}");
		}
	}

	private async void OnBrowseCompileSteamRootClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select Steam folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("CompileSteamRootTextBox").Text = path;
		}
	}

	private async void OnBrowseCompileWinePrefixClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select WINEPREFIX folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("CompileWinePrefixTextBox").Text = path;
		}
	}

	private async void OnBrowseCompileOutputCopyFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select output folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("CompileOutputCopyFolderTextBox").Text = path;
		}
	}

	private void OnCompileOutputCopyGameModelsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var gameDir = GetText("CompileGameDirTextBox");
			var steamAppId = ParseUInt(GetText("CompileSteamAppIdTextBox"), "Steam AppID");
			var steamRoot = GetText("CompileSteamRootTextBox");

			var resolvedGameDir = ResolveGameDirectory(gameDir, steamAppId, steamRoot);
			if (string.IsNullOrWhiteSpace(resolvedGameDir))
			{
				AppendLog("Compile: set Game Dir or Steam AppID first.");
				return;
			}

			var modelsFolder = Path.Combine(resolvedGameDir, "models");
			GetRequiredControl<TextBox>("CompileOutputCopyFolderTextBox").Text = modelsFolder;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnCompileOutputCopyWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var outputFolder = Path.Combine(GetWorkFolder(), "Compile");
			GetRequiredControl<TextBox>("CompileOutputCopyFolderTextBox").Text = outputFolder;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnCompileOutputCopySubfolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var qcPath = GetText("CompileQcTextBox");
			if (string.IsNullOrWhiteSpace(qcPath))
			{
				AppendLog("Compile: enter a QC path first.");
				return;
			}

			var fullPath = Path.GetFullPath(qcPath);
			string output;
			if (Directory.Exists(fullPath))
			{
				output = Path.Combine(fullPath, "compiled");
			}
			else
			{
				var folder = Path.GetDirectoryName(fullPath);
				if (string.IsNullOrWhiteSpace(folder))
				{
					folder = ".";
				}

				var baseName = Path.GetFileNameWithoutExtension(fullPath);
				baseName = string.IsNullOrWhiteSpace(baseName) ? "model" : baseName;
				output = Path.Combine(folder, $"{baseName}_compiled");
			}

			GetRequiredControl<TextBox>("CompileOutputCopyFolderTextBox").Text = output;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private static string? TryGetCompiledModelPath(string qcPathFileName, string? gameDirectory, string? copyOutputRoot = null)
	{
		if (string.IsNullOrWhiteSpace(qcPathFileName) || !File.Exists(qcPathFileName))
		{
			return null;
				}

				var modelNamePath = TryReadQcModelNamePath(qcPathFileName);
				if (string.IsNullOrWhiteSpace(modelNamePath))
				{
					return null;
				}

				var normalized = modelNamePath.Replace('\\', '/').Trim();

				if (Path.IsPathRooted(normalized))
				{
					var rootedCandidates = new List<string> { normalized };
					if (string.IsNullOrWhiteSpace(Path.GetExtension(normalized)))
					{
						rootedCandidates.Add(normalized + ".mdl");
					}

					return rootedCandidates.FirstOrDefault(File.Exists);
				}

			var relative = normalized.Replace('/', Path.DirectorySeparatorChar);
			var relativeCandidates = new List<string> { relative };
			if (string.IsNullOrWhiteSpace(Path.GetExtension(relative)))
			{
				relativeCandidates.Add(relative + ".mdl");
			}

			if (!string.IsNullOrWhiteSpace(copyOutputRoot))
			{
				var copyBase = GetCompileCopyModelsRoot(copyOutputRoot);
				foreach (var relativeCandidate in relativeCandidates)
				{
					var copyPath = Path.Combine(copyBase, relativeCandidate);
					if (File.Exists(copyPath))
					{
						return copyPath;
					}
				}
			}

			if (!string.IsNullOrWhiteSpace(gameDirectory))
			{
				foreach (var relativeCandidate in relativeCandidates)
				{
					var direct = Path.Combine(gameDirectory, relativeCandidate);
					if (File.Exists(direct))
					{
						return direct;
					}

					var inModels = Path.Combine(gameDirectory, "models", relativeCandidate);
					if (File.Exists(inModels))
					{
						return inModels;
					}
				}
			}

			try
			{
				var qcDir = Path.GetDirectoryName(Path.GetFullPath(qcPathFileName));
				if (!string.IsNullOrWhiteSpace(qcDir))
				{
					foreach (var relativeCandidate in relativeCandidates)
					{
						var direct = Path.Combine(qcDir, relativeCandidate);
						if (File.Exists(direct))
						{
							return direct;
						}

						var inModels = Path.Combine(qcDir, "models", relativeCandidate);
						if (File.Exists(inModels))
						{
							return inModels;
						}
					}
				}
			}
			catch
			{
			}

			return null;
				}

				private static string? TryReadQcModelNamePath(string qcPathFileName)
				{
				try
				{
					var text = File.ReadAllText(qcPathFileName);

					var match = Regex.Match(
						text,
						pattern: @"(?im)^\s*\$modelname\s+(?:""([^""]+)""|(\S+))",
						options: RegexOptions.CultureInvariant);

					if (!match.Success)
					{
						return null;
					}

					return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
				}
				catch
				{
					return null;
					}
				}

				private string? TryCopyCompileOutputs(string qcPathFileName, string? gameDirectory, string outputRoot, CancellationToken cancellationToken)
				{
					try
					{
						if (string.IsNullOrWhiteSpace(outputRoot))
						{
							return null;
						}

						var modelNamePath = TryReadQcModelNamePath(qcPathFileName);
						if (string.IsNullOrWhiteSpace(modelNamePath))
						{
							AppendLog($"Compile: no $modelname found; could not copy outputs for: {qcPathFileName}");
							return null;
						}

						var compiledMdlPath = TryGetCompiledModelPath(qcPathFileName, gameDirectory, copyOutputRoot: null);
						if (string.IsNullOrWhiteSpace(compiledMdlPath) || !File.Exists(compiledMdlPath))
						{
							AppendLog($"Compile: could not locate compiled MDL to copy outputs for: {qcPathFileName}");
							return null;
						}

						var outputModelsRoot = GetCompileCopyModelsRoot(outputRoot);
						var modelsSubpath = GetModelsSubpath(modelNamePath);
						var targetFolder = string.IsNullOrWhiteSpace(modelsSubpath) ? outputModelsRoot : Path.Combine(outputModelsRoot, modelsSubpath);

						Directory.CreateDirectory(targetFolder);

						var sourceFolder = Path.GetDirectoryName(compiledMdlPath);
						if (string.IsNullOrWhiteSpace(sourceFolder) || !Directory.Exists(sourceFolder))
						{
							AppendLog($"Compile: could not locate source folder for compiled MDL: {compiledMdlPath}");
							return null;
						}

						var baseName = Path.GetFileNameWithoutExtension(compiledMdlPath);
						if (string.IsNullOrWhiteSpace(baseName))
						{
							AppendLog($"Compile: could not determine compiled model base name: {compiledMdlPath}");
							return null;
						}

						var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
						{
							".ani",
							".mdl",
							".phy",
							".vtx",
							".vvd"
						};

						var copied = 0;
						foreach (var sourceFile in Directory.EnumerateFiles(sourceFolder, $"{baseName}.*", SearchOption.TopDirectoryOnly))
						{
							cancellationToken.ThrowIfCancellationRequested();

							var ext = Path.GetExtension(sourceFile);
							if (!allowedExtensions.Contains(ext))
							{
								continue;
							}

							var destFile = Path.Combine(targetFolder, Path.GetFileName(sourceFile));
							File.Copy(sourceFile, destFile, overwrite: true);
							copied++;
						}

						AppendLog($"Compile: copied {copied} file(s) to: {targetFolder}");

						var copiedMdl = Path.Combine(targetFolder, baseName + ".mdl");
						return File.Exists(copiedMdl) ? copiedMdl : null;
					}
					catch (OperationCanceledException)
					{
						throw;
					}
					catch (Exception ex)
					{
						AppendLog($"Compile copy failed: {ex.Message}");
						return null;
					}
				}

				private static string GetCompileCopyModelsRoot(string outputRoot)
				{
					var trimmed = Path.TrimEndingDirectorySeparator(outputRoot);
					var lastSegment = Path.GetFileName(trimmed);
					if (string.Equals(lastSegment, "models", StringComparison.OrdinalIgnoreCase))
					{
						return outputRoot;
					}

					return Path.Combine(outputRoot, "models");
				}

				private static string GetModelsSubpath(string modelNamePath)
				{
					if (string.IsNullOrWhiteSpace(modelNamePath))
					{
						return string.Empty;
					}

					var normalized = modelNamePath.Replace('\\', '/').Trim();
					var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
					if (parts.Length <= 1)
					{
						return string.Empty;
					}

					var directoryCount = parts.Length - 1;
					var modelsIndex = -1;
					for (var i = 0; i < directoryCount; i++)
					{
						if (string.Equals(parts[i], "models", StringComparison.OrdinalIgnoreCase))
						{
							modelsIndex = i;
						}
					}

					var start = modelsIndex >= 0 ? modelsIndex + 1 : 0;
					if (start >= directoryCount)
					{
						return string.Empty;
					}

					return Path.Combine(parts[start..directoryCount]);
				}

		private static void ValidateToolLaunchInputs(string? toolPath, string? gameDir, uint? steamAppId, string? steamRoot, string toolDisplayName)
		{
			if (!string.IsNullOrWhiteSpace(toolPath) && !File.Exists(toolPath))
			{
				throw new FileNotFoundException($"{toolDisplayName} not found.", toolPath);
		}

		if (!string.IsNullOrWhiteSpace(gameDir) && !Directory.Exists(gameDir))
		{
			throw new DirectoryNotFoundException($"Game Dir not found: \"{gameDir}\".");
		}

		if (!string.IsNullOrWhiteSpace(steamRoot) && !Directory.Exists(steamRoot))
		{
			throw new DirectoryNotFoundException($"Steam Root not found: \"{steamRoot}\".");
		}

			if (string.IsNullOrWhiteSpace(toolPath) && string.IsNullOrWhiteSpace(gameDir) && steamAppId is null)
			{
				throw new InvalidDataException($"{toolDisplayName} path is required unless Game Dir or Steam AppID is provided.");
			}
		}
}
