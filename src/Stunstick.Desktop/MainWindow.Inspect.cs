using Avalonia.Controls;
using Avalonia.Threading;
using Stunstick.App.Inspect;
using Stunstick.App.Progress;

namespace Stunstick.Desktop;

// The Inspect tab.
public sealed partial class MainWindow
{
	private async void OnInspectClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Inspect", 0, 0, Message: "Running..."));

			var path = GetText("InspectPathTextBox");
			RequireNonEmpty(path, "Path");

				var fullPath = Path.GetFullPath(path);
				if (Directory.Exists(fullPath))
				{
					var folderOutputLines = new List<string>(capacity: 12)
					{
						$"Path: {fullPath}",
						"Type: Directory"
					};

				long totalBytes = 0;
				var fileCount = 0;
				var dirCount = 0;

				var options = new EnumerationOptions
				{
					RecurseSubdirectories = true,
					IgnoreInaccessible = true,
					AttributesToSkip = FileAttributes.ReparsePoint
				};

				progress.Report(new StunstickProgress("Inspect", 0, 0, Message: "Scanning folder..."));

				foreach (var dir in Directory.EnumerateDirectories(fullPath, "*", options))
				{
					cancellationToken.ThrowIfCancellationRequested();
					dirCount++;
					if (dirCount % 200 == 0)
					{
						progress.Report(new StunstickProgress("Inspect", 0, 0, Message: $"Scanning… {dirCount} dirs, {fileCount} files"));
					}
				}

				foreach (var file in Directory.EnumerateFiles(fullPath, "*", options))
				{
					cancellationToken.ThrowIfCancellationRequested();
					fileCount++;
					try
					{
						totalBytes += new FileInfo(file).Length;
					}
					catch
					{
					}

					if (fileCount % 200 == 0)
					{
						progress.Report(new StunstickProgress("Inspect", 0, 0, Message: $"Scanning… {dirCount} dirs, {fileCount} files"));
					}
				}

				progress.Report(new StunstickProgress("Inspect", 0, 0, Message: "Done"));

				folderOutputLines.Add($"Dirs: {dirCount}");
				folderOutputLines.Add($"Files: {fileCount}");
				folderOutputLines.Add($"TotalBytes: {totalBytes} ({FormatBytes(totalBytes)})");

				SetInspectOutput(string.Join(Environment.NewLine, folderOutputLines));
				AppendLog($"Inspect: {fullPath} (Directory)");
				return;
			}

			RequireFileExists(fullPath, "Path");
			var computeSha256 = GetChecked("InspectSha256CheckBox");

			var outputLines = new List<string>(capacity: 24);

			var result = await app.InspectAsync(fullPath, new InspectOptions(ComputeSha256: computeSha256), cancellationToken);
			outputLines.Add($"Path: {result.Path}");
			outputLines.Add($"Type: {result.FileType}");
			outputLines.Add($"SizeBytes: {result.SizeBytes} ({FormatBytes(result.SizeBytes)})");
			if (result.Sha256Hex is not null)
			{
				outputLines.Add($"Sha256: {result.Sha256Hex}");
			}

			if (result.FileType == Stunstick.Core.StunstickFileType.Vpk)
			{
				var vpk = await app.InspectVpkAsync(path, cancellationToken);

				outputLines.Add(string.Empty);
				outputLines.Add("VPK/FPX:");
				if (!string.Equals(Path.GetFullPath(path), vpk.DirectoryFilePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
				{
					outputLines.Add($"  Input: {vpk.InputPath}");
				}
				outputLines.Add($"  DirectoryFile: {vpk.DirectoryFilePath}");
				outputLines.Add($"  Signature: 0x{vpk.Signature:x8}");
				outputLines.Add($"  Version: {vpk.Version}");
				outputLines.Add($"  Entries: {vpk.EntryCount}");
				outputLines.Add($"  TotalEntryBytes: {vpk.TotalEntryBytes} ({FormatBytes(vpk.TotalEntryBytes)})");
				outputLines.Add($"  Archives: {vpk.ArchiveCount}");
				outputLines.Add($"  DirectoryTreeSize: {vpk.DirectoryTreeSize} ({FormatBytes(vpk.DirectoryTreeSize)})");
				if (vpk.Version == 2)
				{
					outputLines.Add($"  FileDataSectionSize: {vpk.FileDataSectionSize} ({FormatBytes(vpk.FileDataSectionSize)})");
					outputLines.Add($"  ArchiveMd5SectionSize: {vpk.ArchiveMd5SectionSize} ({FormatBytes(vpk.ArchiveMd5SectionSize)})");
					outputLines.Add($"  OtherMd5SectionSize: {vpk.OtherMd5SectionSize} ({FormatBytes(vpk.OtherMd5SectionSize)})");
					outputLines.Add($"  SignatureSectionSize: {vpk.SignatureSectionSize} ({FormatBytes(vpk.SignatureSectionSize)})");
					outputLines.Add($"  HasSignatureSection: {vpk.HasSignatureSection}");
				}
			}

			if (result.FileType == Stunstick.Core.StunstickFileType.Mdl)
			{
				var versionOverride = GetInspectMdlVersionOverride();
				if (versionOverride is not null)
				{
					outputLines.Add($"OverrideMdlVersion: {versionOverride.Value}");
				}

				var mdl = await app.InspectMdlAsync(fullPath, new MdlInspectOptions(VersionOverride: versionOverride), cancellationToken);
				AppendMdlInspectLines(outputLines, mdl);
			}

			SetInspectOutput(string.Join(Environment.NewLine, outputLines));
			AppendLog($"Inspect: {result.Path} ({result.FileType})");
		});
	}

		private void OnInspectMdlVersionChanged(object? sender, SelectionChangedEventArgs e)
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

			private void OnExploreFromInspectClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				try
				{
			var path = GetText("InspectPathTextBox");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("UnpackInputTextBox").Text = path;
			}

				SelectMainTab("ExploreTabItem");
			}
			catch (Exception ex)
			{
				AppendError(ex);
		}
	}

		private int? GetInspectMdlVersionOverride()
		{
			var text = GetComboBoxText("InspectMdlVersionComboBox")?.Trim();
			if (string.IsNullOrWhiteSpace(text) || string.Equals(text, "Auto", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		return int.TryParse(text, out var version) ? version : null;
	}

			private async void OnBrowseInspectPathClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				var path = await BrowseOpenFileAsync("Select file");
				if (!string.IsNullOrWhiteSpace(path))
				{
					GetRequiredControl<TextBox>("InspectPathTextBox").Text = path;
				}
			}

			private async void OnBrowseInspectPathFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				var path = await BrowseFolderAsync("Select folder");
				if (!string.IsNullOrWhiteSpace(path))
				{
					GetRequiredControl<TextBox>("InspectPathTextBox").Text = path;
				}
			}

	private static void AppendMdlInspectLines(List<string> outputLines, MdlInspectResult mdl)
	{
		outputLines.Add(string.Empty);
		outputLines.Add("MDL:");
		outputLines.Add($"  Name: {mdl.Name}");
		outputLines.Add($"  Version: {mdl.Version}");
		outputLines.Add($"  Checksum: {mdl.Checksum}");
		outputLines.Add($"  Length: {mdl.Length}");
		outputLines.Add($"  Flags: 0x{mdl.Flags:x8}");
		outputLines.Add($"  Bones: {mdl.BoneCount}");
		outputLines.Add($"  Sequences: {mdl.LocalSequenceCount}");
		outputLines.Add($"  Animations: {mdl.LocalAnimationCount}");
		outputLines.Add($"  TexturePaths: {mdl.TexturePathCount}");
		outputLines.Add($"  Textures: {mdl.TextureCount}");
		outputLines.Add($"  SkinFamilies: {mdl.SkinFamilyCount}");
		outputLines.Add($"  SkinReferences: {mdl.SkinReferenceCount}");
		outputLines.Add($"  BodyParts: {mdl.BodyPartCount}");
		outputLines.Add($"  FlexDescs: {mdl.FlexDescCount}");
		outputLines.Add($"  FlexControllers: {mdl.FlexControllerCount}");
		outputLines.Add($"  FlexRules: {mdl.FlexRuleCount}");
		outputLines.Add($"  AnimBlocks: {mdl.AnimBlockCount}");

		outputLines.Add(string.Empty);
		AppendLimitedList(outputLines, "TexturePaths", mdl.TexturePaths, maxItems: 12);
		outputLines.Add(string.Empty);
		AppendLimitedList(outputLines, "Textures", mdl.Textures, maxItems: 24);
		outputLines.Add(string.Empty);
		AppendLimitedList(outputLines, "BodyParts", mdl.BodyParts, maxItems: 16);
		outputLines.Add(string.Empty);
		AppendLimitedList(outputLines, "Bones", mdl.Bones, maxItems: 24);
		outputLines.Add(string.Empty);
		AppendLimitedList(outputLines, "Sequences", mdl.Sequences, maxItems: 24);
		outputLines.Add(string.Empty);
			AppendLimitedList(outputLines, "Animations", mdl.Animations, maxItems: 24);
		}

	private void SetInspectOutput(string text)
	{
		if (!Dispatcher.UIThread.CheckAccess())
		{
			Dispatcher.UIThread.Post(() => SetInspectOutput(text));
			return;
		}

		GetRequiredControl<TextBox>("InspectOutputTextBox").Text = text ?? string.Empty;
	}
}
