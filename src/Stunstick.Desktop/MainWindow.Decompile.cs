using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App.Decompile;
using Stunstick.App.Progress;

namespace Stunstick.Desktop;

// The Decompile tab.
public sealed partial class MainWindow
{
		private void OnDecompileMdlVersionChanged(object? sender, SelectionChangedEventArgs e)
		{
			if (isLoadingSettings)
			{
				return;
			}

			try
			{
				SaveSettings();
			}
			catch
			{
			}
		}

		private async void OnDecompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				progress.Report(new StunstickProgress("Decompile", 0, 0, Message: "Running..."));

				var mdlPath = GetText("DecompileMdlTextBox");
				var output = GetText("DecompileOutputTextBox");
					RequireNonEmpty(mdlPath, "MDL file/folder");
					RequireNonEmpty(output, "Output folder");
					var includeSubfolders = GetChecked("DecompileIncludeSubfoldersCheckBox");
					var writeLogFile = GetChecked("DecompileWriteLogFileCheckBox");
					var versionOverride = GetDecompileMdlVersionOverride();

				StreamWriter? logWriter = null;
				string? logPathFileName = null;
				try
				{
					if (writeLogFile)
					{
						Directory.CreateDirectory(output);
						logPathFileName = Path.Combine(output, "decompile.log");
						var logStream = new FileStream(logPathFileName, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
						logWriter = new StreamWriter(logStream) { AutoFlush = true };

						logWriter.WriteLine("Stunstick decompile log");
						logWriter.WriteLine($"Started: {DateTimeOffset.Now:O}");
						logWriter.WriteLine($"Input: {Path.GetFullPath(mdlPath)}");
						logWriter.WriteLine($"Output: {Path.GetFullPath(output)}");
						logWriter.WriteLine();

						AppendLog($"Decompile: Writing log: {logPathFileName}");
					}

				var options = new DecompileOptions(
					WriteQcFile: GetChecked("DecompileWriteQcCheckBox"),
				QcGroupIntoQciFiles: GetChecked("DecompileQcGroupIntoQciFilesCheckBox"),
				QcSkinFamilyOnSingleLine: GetChecked("DecompileQcSkinFamilyOnSingleLineCheckBox"),
				QcOnlyChangedMaterialsInTextureGroupLines: GetChecked("DecompileQcOnlyChangedMaterialsInTextureGroupLinesCheckBox"),
				QcIncludeDefineBoneLines: GetChecked("DecompileQcIncludeDefineBoneLinesCheckBox"),
				WriteReferenceMeshSmdFiles: GetChecked("DecompileWriteRefSmdCheckBox"),
					WriteBoneAnimationSmdFiles: GetChecked("DecompileWriteAnimsCheckBox"),
					BoneAnimationPlaceInSubfolder: !GetChecked("DecompileAnimsSameFolderCheckBox"),
					WriteVertexAnimationVtaFile: GetChecked("DecompileWriteVtaCheckBox"),
					WritePhysicsMeshSmdFile: GetChecked("DecompileWritePhysicsSmdCheckBox"),
						WriteTextureBmpFiles: GetChecked("DecompileWriteTextureBmpsCheckBox"),
						WriteProceduralBonesVrdFile: GetChecked("DecompileWriteProceduralBonesVrdCheckBox"),
						WriteDeclareSequenceQciFile: GetChecked("DecompileWriteDeclareSequenceQciCheckBox"),
						WriteDebugInfoFiles: GetChecked("DecompileWriteDebugInfoFilesCheckBox"),
						WriteLodMeshSmdFiles: GetChecked("DecompileWriteLodSmdCheckBox"),
							RemovePathFromSmdMaterialFileNames: GetChecked("DecompileStripMaterialPathsCheckBox"),
							UseNonValveUvConversion: GetChecked("DecompileNonValveUvCheckBox"),
							FolderForEachModel: !GetChecked("DecompileFlatOutputCheckBox"),
						PrefixFileNamesWithModelName: GetChecked("DecompilePrefixFileNamesWithModelNameCheckBox"),
							StricterFormat: GetChecked("DecompileStricterFormatCheckBox"),
							QcUseMixedCaseForKeywords: GetChecked("DecompileMixedCaseQcCheckBox"),
							VersionOverride: versionOverride);

				if (File.Exists(mdlPath))
				{
					try
					{
						await app.DecompileAsync(new DecompileRequest(mdlPath, output, options), cancellationToken);
					}
					catch (Exception ex)
					{
						logWriter?.WriteLine($"ERROR: {ex.Message}");
						throw;
					}
					lastDecompileQcPath = options.WriteQcFile
						? Path.GetFullPath(GetDecompileOutputQcPath(mdlPath, output, options.FolderForEachModel))
						: null;
					if (!string.IsNullOrWhiteSpace(lastDecompileQcPath) && !File.Exists(lastDecompileQcPath))
					{
						lastDecompileQcPath = null;
					}
					AppendLog($"Decompiled to: {output}");

					if (GetChecked("DecompileOpenOutputCheckBox"))
					{
						var openPath = output;
						if (!GetChecked("DecompileFlatOutputCheckBox"))
						{
							var modelName = Path.GetFileNameWithoutExtension(mdlPath);
							if (!string.IsNullOrWhiteSpace(modelName))
							{
								openPath = Path.Combine(output, modelName);
							}
						}

						TryOpenFolder(openPath);
					}
				}
				else if (Directory.Exists(mdlPath))
				{
					lastDecompileQcPath = null;

					var search = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
					var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
					var mdlFiles = Directory.EnumerateFiles(mdlPath, "*.mdl", search)
						.OrderBy(p => p, comparer)
						.ToArray();

					if (mdlFiles.Length == 0)
					{
						throw new InvalidDataException("No .mdl files found in the selected folder.");
					}

					var failures = 0;
					for (var i = 0; i < mdlFiles.Length; i++)
					{
						cancellationToken.ThrowIfCancellationRequested();
						var file = mdlFiles[i];
						progress.Report(new StunstickProgress("Decompile", i, mdlFiles.Length, CurrentItem: Path.GetFileName(file)));

						try
						{
							await app.DecompileAsync(new DecompileRequest(file, output, options), cancellationToken);
						}
						catch (OperationCanceledException)
						{
							throw;
						}
						catch (Exception ex)
						{
							failures++;
							var msg = $"Decompile failed: {file}: {ex.Message}";
							AppendLog(msg);
							logWriter?.WriteLine(msg);
						}
					}

					progress.Report(new StunstickProgress("Decompile", mdlFiles.Length, mdlFiles.Length, Message: "Done"));
					var succeeded = mdlFiles.Length - failures;
					var summary = failures == 0
						? $"Decompiled {succeeded} model(s) to: {output}"
						: $"Decompile finished: {succeeded} succeeded, {failures} failed. Output: {output}";
					AppendLog(summary);
					logWriter?.WriteLine(summary);

					if (GetChecked("DecompileOpenOutputCheckBox"))
					{
						TryOpenFolder(output);
					}
				}
				else
				{
					throw new FileNotFoundException("MDL file/folder not found.", mdlPath);
				}

					if (logWriter is not null)
					{
						logWriter.WriteLine();
						logWriter.WriteLine($"Ended: {DateTimeOffset.Now:O}");
					}
				}
				finally
				{
					if (logWriter is not null)
					{
						logWriter.Flush();
						logWriter.Dispose();
					}
				}
					});
				}

		private void OnDecompileUseInCompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var qcPath = string.IsNullOrWhiteSpace(lastDecompileQcPath) ? null : lastDecompileQcPath;
					if (string.IsNullOrWhiteSpace(qcPath) || !File.Exists(qcPath))
					{
						var mdlPath = GetText("DecompileMdlTextBox");
						if (Directory.Exists(mdlPath))
						{
							AppendLog("Decompile: folder input used. Pick a specific model.qc to compile.");
							return;
						}

						var output = GetText("DecompileOutputTextBox");
						var folderForEachModel = !GetChecked("DecompileFlatOutputCheckBox");
						if (!string.IsNullOrWhiteSpace(mdlPath) && !string.IsNullOrWhiteSpace(output))
						{
						var candidate = GetDecompileOutputQcPath(mdlPath, output, folderForEachModel);
						if (File.Exists(candidate))
						{
							qcPath = Path.GetFullPath(candidate);
						}
					}
				}

				if (string.IsNullOrWhiteSpace(qcPath))
				{
					AppendLog("Decompile: no QC found. Run Decompile with \"Write QC\" enabled first.");
					return;
				}

				GetRequiredControl<TextBox>("CompileQcTextBox").Text = qcPath;
				SelectMainTab("CompileTabItem");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private int? GetDecompileMdlVersionOverride()
		{
			var text = GetComboBoxText("DecompileMdlVersionComboBox")?.Trim();
			if (string.IsNullOrWhiteSpace(text) || string.Equals(text, "Auto", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			return int.TryParse(text, out var version) ? version : null;
		}

		private async void OnBrowseDecompileMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync(
				"Select MDL",
				fileTypes: new[]
			{
				new FilePickerFileType("MDL") { Patterns = new[] { "*.mdl" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("DecompileMdlTextBox").Text = path;
			}
		}

		private async void OnBrowseDecompileMdlFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select folder containing .mdl files");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("DecompileMdlTextBox").Text = path;
			}
		}

		private async void OnBrowseDecompileOutputClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select output folder");
			if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("DecompileOutputTextBox").Text = path;
		}
	}

		private void OnDecompileOutputWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var folder = Path.Combine(GetWorkFolder(), "Decompile");
				GetRequiredControl<TextBox>("DecompileOutputTextBox").Text = folder;
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnDecompileOutputSubfolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var input = GetText("DecompileMdlTextBox");
				if (string.IsNullOrWhiteSpace(input))
				{
					AppendLog("Decompile: enter an MDL path first.");
					return;
				}

				var fullPath = Path.GetFullPath(input);
				string output;
				if (Directory.Exists(fullPath))
				{
					output = Path.Combine(fullPath, "decompiled");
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
					output = Path.Combine(folder, $"{baseName}_decompiled");
				}

				GetRequiredControl<TextBox>("DecompileOutputTextBox").Text = output;
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

			private static string GetDecompileOutputQcPath(string mdlPath, string outputDirectory, bool folderForEachModel)
			{
				if (!folderForEachModel)
				{
					return Path.Combine(outputDirectory, "model.qc");
				}

			var modelName = Path.GetFileNameWithoutExtension(mdlPath);
			if (string.IsNullOrWhiteSpace(modelName))
			{
				return Path.Combine(outputDirectory, "model.qc");
			}

				return Path.Combine(outputDirectory, modelName, "model.qc");
			}
}
