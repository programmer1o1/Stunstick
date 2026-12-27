using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stunstick.App.Inspect;
using Stunstick.App.Progress;
using Stunstick.App.Toolchain;
using Stunstick.App.Viewer;

namespace Stunstick.Desktop;

// The View tab.
public sealed partial class MainWindow
{
	private sealed class ViewPreviewMaterialListItem
	{
		public int Index { get; }
		public string Name { get; }

		public ViewPreviewMaterialListItem(int index, string name)
		{
			Index = index;
			Name = name ?? string.Empty;
		}

		public override string ToString()
		{
			if (Index < 0)
			{
				return string.IsNullOrWhiteSpace(Name) ? "(All)" : Name;
			}

			var name = string.IsNullOrWhiteSpace(Name) ? $"material_{Index}" : Name;
			return $"[{Index}] {name}";
		}
	}

	private void InitializeViewPreviewUi()
	{
		try
		{
			isViewPreviewUiUpdating = true;

			GetRequiredControl<TextBlock>("ViewPreviewInfoTextBlock").Text = string.Empty;
			GetRequiredControl<TextBox>("ViewPreviewSummaryTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ViewPreviewMaterialsTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ViewPreviewSequencesTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ViewPreviewPhysicsTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ViewDataViewerOutputTextBox").Text = string.Empty;

			GetRequiredControl<ComboBox>("ViewPreviewModeComboBox").SelectedIndex = 0;
			GetRequiredControl<ComboBox>("ViewPreviewLodComboBox").ItemsSource = new[] { 0 };
			GetRequiredControl<ComboBox>("ViewPreviewLodComboBox").SelectedIndex = 0;

			GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox").ItemsSource = new[]
			{
				new ViewPreviewMaterialListItem(index: -1, name: "(All)")
			};
			GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox").SelectedIndex = 0;
		}
		catch
		{
		}
		finally
		{
			isViewPreviewUiUpdating = false;
		}
	}

		private async void OnViewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
			progress.Report(new StunstickProgress("View", 0, 0, Message: "Launching..."));

			var mdlPath = GetText("ViewMdlTextBox");
			RequireFileExists(mdlPath, "MDL");
			var gameDir = GetText("ViewGameDirTextBox");
			var hlmv = GetText("ViewHlmvTextBox");
			var steamAppId = ParseUInt(GetText("ViewSteamAppIdTextBox"), "Steam AppID");
			var steamRoot = GetText("ViewSteamRootTextBox");
			var winePrefix = GetText("ViewWinePrefixTextBox");
			var wineCmd = GetText("ViewWineCommandTextBox");

			ValidateToolLaunchInputs(hlmv, gameDir, steamAppId, steamRoot, "HLMV");

			var exitCode = await app.ViewWithHlmvAsync(
				new HlmvViewRequest(
					HlmvPath: string.IsNullOrWhiteSpace(hlmv) ? null : hlmv,
					MdlPath: mdlPath,
					GameDirectory: string.IsNullOrWhiteSpace(gameDir) ? null : gameDir,
					SteamAppId: steamAppId,
					SteamRoot: string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot,
					WineOptions: new WineOptions(
						Prefix: string.IsNullOrWhiteSpace(winePrefix) ? null : winePrefix,
						WineCommand: string.IsNullOrWhiteSpace(wineCmd) ? "wine" : wineCmd)),
				cancellationToken);

				AppendLog($"View exit code: {exitCode}");
			});
		}

		private async void OnViewAsReplacementClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				progress.Report(new StunstickProgress("View", 0, 0, Message: "Launching (replacement)..."));

				var mdlPath = GetText("ViewMdlTextBox");
				RequireFileExists(mdlPath, "MDL");
				var gameDir = GetText("ViewGameDirTextBox");
				var hlmv = GetText("ViewHlmvTextBox");
				var steamAppId = ParseUInt(GetText("ViewSteamAppIdTextBox"), "Steam AppID");
				var steamRoot = GetText("ViewSteamRootTextBox");
				var winePrefix = GetText("ViewWinePrefixTextBox");
				var wineCmd = GetText("ViewWineCommandTextBox");

				ValidateToolLaunchInputs(hlmv, gameDir, steamAppId, steamRoot, "HLMV");

				var exitCode = await app.ViewWithHlmvAsync(
					new HlmvViewRequest(
						HlmvPath: string.IsNullOrWhiteSpace(hlmv) ? null : hlmv,
						MdlPath: mdlPath,
						GameDirectory: string.IsNullOrWhiteSpace(gameDir) ? null : gameDir,
						SteamAppId: steamAppId,
						SteamRoot: string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot,
						WineOptions: new WineOptions(
							Prefix: string.IsNullOrWhiteSpace(winePrefix) ? null : winePrefix,
							WineCommand: string.IsNullOrWhiteSpace(wineCmd) ? "wine" : wineCmd),
						ViewAsReplacement: true),
					cancellationToken);

				AppendLog($"View (replacement) exit code: {exitCode}");
			});
		}

	private void OnViewMdlTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		ScheduleViewDataViewerUpdate(delayMs: 350);
	}

	private void OnViewDataViewerAutoRunChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		try
		{
			SaveSettings();
			if (GetChecked("ViewDataViewerAutoRunCheckBox"))
			{
				ScheduleViewDataViewerUpdate(delayMs: 0);
			}
			else
			{
				CancelViewDataViewerUpdate();
			}
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnViewDataViewerMdlVersionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		try
		{
			SaveSettings();
			ScheduleViewDataViewerUpdate(delayMs: 0);
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private async void OnViewDataViewerRunClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			await RunViewDataViewerNowAsync();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private async void OnViewPreviewLoadClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			var mdlPath = GetText("ViewMdlTextBox");
			RequireFileExists(mdlPath, "MDL");

			var lodIndex = Math.Max(0, GetComboBoxIndex("ViewPreviewLodComboBox"));
			progress.Report(new StunstickProgress("Preview", 0, 0, CurrentItem: Path.GetFileName(mdlPath), Message: "Loading MDL/VTX/VVD/PHY..."));
			var preview = await MdlPreviewLoader.LoadAsync(mdlPath, lodIndex: lodIndex, includePhysics: true, cancellationToken);

			await Dispatcher.UIThread.InvokeAsync(() =>
			{
				ApplyViewPreview(preview, resetCamera: true);
			});

			var meshTriCount = preview.MeshGeometry?.Triangles.Count ?? 0;
			var phyTriCount = preview.PhysicsGeometry?.Triangles.Count ?? 0;
			AppendLog($"Preview loaded: {Path.GetFileName(mdlPath)} (model: {meshTriCount:N0} tris, physics: {phyTriCount:N0} tris)");
		});

		ScheduleViewDataViewerUpdate(delayMs: 0);
	}

	private void CancelViewDataViewerUpdate()
	{
		try
		{
			viewDataViewerCancellation?.Cancel();
			viewDataViewerCancellation?.Dispose();
		}
		catch
		{
		}
		finally
		{
			viewDataViewerCancellation = null;
		}
	}

	private void ScheduleViewDataViewerUpdate(int delayMs)
	{
		try
		{
			if (!Dispatcher.UIThread.CheckAccess())
			{
				Dispatcher.UIThread.Post(() => ScheduleViewDataViewerUpdate(delayMs));
				return;
			}

			if (!GetChecked("ViewDataViewerAutoRunCheckBox"))
			{
				return;
			}

			CancelViewDataViewerUpdate();
			viewDataViewerCancellation = new CancellationTokenSource();
			var token = viewDataViewerCancellation.Token;

			_ = Task.Run(async () =>
			{
				try
				{
					if (delayMs > 0)
					{
						await Task.Delay(delayMs, token).ConfigureAwait(false);
					}

					await RunViewDataViewerAsync(token).ConfigureAwait(false);
				}
				catch (OperationCanceledException)
				{
				}
				catch
				{
				}
			}, token);
		}
		catch
		{
		}
	}

	private async Task RunViewDataViewerNowAsync()
	{
		CancelViewDataViewerUpdate();
		viewDataViewerCancellation = new CancellationTokenSource();

		try
		{
			await RunViewDataViewerAsync(viewDataViewerCancellation.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
		}
	}

		private int? GetViewDataViewerMdlVersionOverride()
		{
			var text = GetComboBoxText("ViewDataViewerMdlVersionComboBox")?.Trim();
			if (string.IsNullOrWhiteSpace(text) || string.Equals(text, "Auto", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

			return int.TryParse(text, out var version) ? version : null;
		}

	private async Task RunViewDataViewerAsync(CancellationToken cancellationToken)
	{
		try
		{
			string? mdlPath = null;
			int? versionOverride = null;

			await Dispatcher.UIThread.InvokeAsync(() =>
			{
				mdlPath = GetText("ViewMdlTextBox");
				versionOverride = GetViewDataViewerMdlVersionOverride();
			});

			if (string.IsNullOrWhiteSpace(mdlPath) || !File.Exists(mdlPath))
			{
				await Dispatcher.UIThread.InvokeAsync(() =>
				{
					GetRequiredControl<TextBox>("ViewDataViewerOutputTextBox").Text = string.Empty;
				});
				return;
			}

			var fullPath = Path.GetFullPath(mdlPath);

			var outputLines = new List<string>(capacity: 64)
			{
				$"Path: {fullPath}"
			};

			if (versionOverride is not null)
			{
				outputLines.Add($"OverrideMdlVersion: {versionOverride.Value}");
			}

			var fileInfo = new FileInfo(fullPath);
			outputLines.Add($"SizeBytes: {fileInfo.Length} ({FormatBytes(fileInfo.Length)})");

			var mdl = await app.InspectMdlAsync(fullPath, new MdlInspectOptions(VersionOverride: versionOverride), cancellationToken);
			AppendMdlInspectLines(outputLines, mdl);

			var output = string.Join(Environment.NewLine, outputLines);
			await Dispatcher.UIThread.InvokeAsync(() =>
			{
				GetRequiredControl<TextBox>("ViewDataViewerOutputTextBox").Text = output;
			});
		}
		catch (Exception ex)
		{
			await Dispatcher.UIThread.InvokeAsync(() =>
			{
				GetRequiredControl<TextBox>("ViewDataViewerOutputTextBox").Text = $"ERROR: {ex.Message}";
			});
		}
	}

	private async void OnViewPreviewLodChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isViewPreviewUiUpdating)
		{
			return;
		}

		var mdlPath = GetText("ViewMdlTextBox");
		if (string.IsNullOrWhiteSpace(mdlPath) || !File.Exists(mdlPath))
		{
			return;
		}

		var mode = GetComboBoxIndex("ViewPreviewModeComboBox");
		if (mode != 0)
		{
			return;
		}

		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			var lodIndex = Math.Max(0, GetComboBoxIndex("ViewPreviewLodComboBox"));
			progress.Report(new StunstickProgress("Preview", 0, 0, CurrentItem: Path.GetFileName(mdlPath), Message: $"Loading LOD {lodIndex}..."));
			var preview = await MdlPreviewLoader.LoadAsync(mdlPath, lodIndex: lodIndex, includePhysics: true, cancellationToken);
			await Dispatcher.UIThread.InvokeAsync(() => ApplyViewPreview(preview, resetCamera: true));
		});
	}

	private void OnViewPreviewModeChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isViewPreviewUiUpdating)
		{
			return;
		}

		try
		{
			UpdateViewPreviewViewer(resetCamera: true);
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnViewPreviewMaterialChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isViewPreviewUiUpdating)
		{
			return;
		}

		try
		{
			UpdateViewPreviewMaterialFilter();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnViewPreviewResetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			GetRequiredControl<ModelViewerControl>("ViewPreviewControl").ResetCamera();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void ApplyViewPreview(MdlPreviewResult preview, bool resetCamera)
	{
		viewPreview = preview;

		var desiredMaterialIndex = GetViewPreviewSelectedMaterialIndex();

		isViewPreviewUiUpdating = true;
		try
		{
			PopulateViewPreviewLodComboBox(preview);
			PopulateViewPreviewMaterialComboBox(preview);
			SetViewPreviewSelectedMaterialIndex(desiredMaterialIndex);
			SetViewPreviewText(preview);
			UpdateViewPreviewViewer(resetCamera);
		}
		finally
		{
			isViewPreviewUiUpdating = false;
		}
	}

	private void PopulateViewPreviewLodComboBox(MdlPreviewResult preview)
	{
		var lodCombo = GetRequiredControl<ComboBox>("ViewPreviewLodComboBox");
		var items = new List<int>();
		var count = Math.Max(1, preview.MaxLodCount);
		for (var i = 0; i < count; i++)
		{
			items.Add(i);
		}

		lodCombo.ItemsSource = items;

			var desired = Math.Clamp(preview.LodIndex, 0, count - 1);
			lodCombo.SelectedIndex = desired;
		}

	private void PopulateViewPreviewMaterialComboBox(MdlPreviewResult preview)
	{
		var materialCombo = GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox");
		var items = new List<ViewPreviewMaterialListItem>
		{
			new(index: -1, name: "(All)")
		};

		for (var i = 0; i < preview.Model.Textures.Count; i++)
		{
			var texture = preview.Model.Textures[i];
			var name = NormalizeMaterialName(texture.PathFileName);
			if (string.IsNullOrWhiteSpace(name))
			{
				name = $"material_{i}";
			}

			items.Add(new ViewPreviewMaterialListItem(index: i, name: name));
		}

		materialCombo.ItemsSource = items;
		materialCombo.SelectedIndex = 0;
	}

	private int? GetViewPreviewSelectedMaterialIndex()
	{
		try
		{
			var combo = GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox");
			if (combo.SelectedItem is ViewPreviewMaterialListItem item && item.Index >= 0)
			{
				return item.Index;
			}
		}
		catch
		{
		}

		return null;
	}

	private void SetViewPreviewSelectedMaterialIndex(int? materialIndex)
	{
		var combo = GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox");
		if (materialIndex is not int index || index < 0)
		{
			combo.SelectedIndex = 0;
			return;
		}

		var items = combo.ItemsSource as IEnumerable<ViewPreviewMaterialListItem> ?? Array.Empty<ViewPreviewMaterialListItem>();
		var match = items.FirstOrDefault(item => item.Index == index);
		combo.SelectedItem = match ?? items.FirstOrDefault(item => item.Index < 0) ?? null;
	}

		private void SetViewPreviewText(MdlPreviewResult preview)
		{
			var header = preview.Model.Header;
			var meshTriCount = preview.MeshGeometry?.Triangles.Count ?? 0;
			var phyTriCount = preview.PhysicsGeometry?.Triangles.Count ?? 0;

			var summaryLines = new List<string>
			{
				$"Path: {preview.MdlPath}",
				$"Name: {header.Name}",
				$"Version: {header.Version}  Flags: 0x{header.Flags:X}  Checksum: {header.Checksum}  Length: {header.Length}",
				$"Bones: {preview.Model.Bones.Count}  BodyParts: {preview.Model.BodyParts.Count}  Sequences: {preview.Model.SequenceDescs.Count}",
				$"Animations: {preview.Model.AnimationDescs.Count}  FlexDescs: {preview.Model.FlexDescs.Count}  FlexControllers: {preview.Model.FlexControllers.Count}  FlexRules: {preview.Model.FlexRules.Count}",
				$"Textures: {preview.Model.Textures.Count}  TexturePaths: {preview.Model.TexturePaths.Count}  SkinFamilies: {preview.Model.SkinFamilies.Count}",
				$"Model mesh: {(preview.MeshGeometry is null ? "not loaded" : $"{meshTriCount:N0} triangles")} {(string.IsNullOrWhiteSpace(preview.MeshError) ? string.Empty : $"({preview.MeshError})")}".Trim(),
				$"Physics mesh: {(preview.PhysicsGeometry is null ? "not loaded" : $"{phyTriCount:N0} triangles")} {(string.IsNullOrWhiteSpace(preview.PhysicsError) ? string.Empty : $"({preview.PhysicsError})")}".Trim()
			};

			summaryLines.Add(string.Empty);
			summaryLines.Add($"Body parts ({preview.Model.BodyParts.Count}):");
			for (var bodyPartIndex = 0; bodyPartIndex < preview.Model.BodyParts.Count; bodyPartIndex++)
			{
				var bodyPart = preview.Model.BodyParts[bodyPartIndex];
				var bodyPartName = string.IsNullOrWhiteSpace(bodyPart.Name) ? $"bodypart_{bodyPartIndex}" : bodyPart.Name.Trim();
				summaryLines.Add($"  [{bodyPartIndex}] {bodyPartName}  Models: {bodyPart.Models.Count}");

				for (var modelIndex = 0; modelIndex < bodyPart.Models.Count; modelIndex++)
				{
					var subModel = bodyPart.Models[modelIndex];
					var subModelName = string.IsNullOrWhiteSpace(subModel.Name) ? $"model_{modelIndex}" : subModel.Name.Trim();
					summaryLines.Add($"    [{modelIndex}] {subModelName}  Meshes: {subModel.Meshes.Count}  Vertices: {subModel.VertexCount}");
				}
			}

			summaryLines.Add(string.Empty);
			summaryLines.Add($"Bones ({preview.Model.Bones.Count}):");
			for (var boneIndex = 0; boneIndex < preview.Model.Bones.Count; boneIndex++)
			{
				var bone = preview.Model.Bones[boneIndex];
				var boneName = string.IsNullOrWhiteSpace(bone.Name) ? $"bone_{boneIndex}" : bone.Name.Trim();
				summaryLines.Add($"  [{boneIndex}] {boneName}  Parent: {bone.ParentIndex}");
			}

			GetRequiredControl<TextBox>("ViewPreviewSummaryTextBox").Text = string.Join(Environment.NewLine, summaryLines.Where(s => s is not null));

		var materialsLines = new List<string>();
		materialsLines.Add($"Texture paths ({preview.Model.TexturePaths.Count}):");
		for (var i = 0; i < preview.Model.TexturePaths.Count; i++)
		{
			var path = (preview.Model.TexturePaths[i] ?? string.Empty).Replace('\\', '/').Trim();
			if (string.IsNullOrWhiteSpace(path))
			{
				continue;
			}

			materialsLines.Add($"  [{i}] {path}");
		}

		materialsLines.Add(string.Empty);
		materialsLines.Add($"Materials / textures ({preview.Model.Textures.Count}):");
		for (var i = 0; i < preview.Model.Textures.Count; i++)
		{
			var texture = preview.Model.Textures[i];
			var name = NormalizeMaterialName(texture.PathFileName);
			if (string.IsNullOrWhiteSpace(name))
			{
				name = $"material_{i}";
			}

			materialsLines.Add($"  [{i}] {name}");
		}

		materialsLines.Add(string.Empty);
		materialsLines.Add($"Skin families ({preview.Model.SkinFamilies.Count}):");
		for (var i = 0; i < preview.Model.SkinFamilies.Count; i++)
		{
			var family = preview.Model.SkinFamilies[i];
			var indexes = family.TextureIndexes.Select(index => index.ToString()).ToArray();
			var indexText = indexes.Length == 0 ? "(none)" : string.Join(", ", indexes);
			materialsLines.Add($"  [{i}] {indexText}");
		}

		GetRequiredControl<TextBox>("ViewPreviewMaterialsTextBox").Text = string.Join(Environment.NewLine, materialsLines);

		var sequenceLines = new List<string>();
		sequenceLines.Add($"Sequences ({preview.Model.SequenceDescs.Count}):");
		for (var i = 0; i < preview.Model.SequenceDescs.Count; i++)
		{
			var seq = preview.Model.SequenceDescs[i];
			var name = string.IsNullOrWhiteSpace(seq.Name) ? $"sequence_{i}" : seq.Name.Trim();
			sequenceLines.Add($"  [{i}] {name}  Flags: 0x{seq.Flags:X}  Blends: {seq.BlendCount}  Group: {seq.GroupSize0}x{seq.GroupSize1}  AnimDescs: {seq.AnimDescIndexes.Count}");
		}

		GetRequiredControl<TextBox>("ViewPreviewSequencesTextBox").Text = string.Join(Environment.NewLine, sequenceLines);

			var physicsLines = new List<string>();
			physicsLines.Add("Physics:");
			if (preview.PhysicsHeader is not null)
			{
				var phyHeader = preview.PhysicsHeader;
				physicsLines.Add($"  Header: Solids={phyHeader.SolidCount}  Checksum={phyHeader.Checksum}  Id={phyHeader.Id}  Size={phyHeader.Size}");
				physicsLines.Add($"  Read: Solids={preview.PhysicsSolidsRead}  ConvexMeshes={preview.PhysicsConvexMeshesRead}");
			}

			physicsLines.Add(preview.PhysicsGeometry is null ? $"  {preview.PhysicsError ?? "not loaded"}" : $"  Triangles: {phyTriCount:N0}");
			GetRequiredControl<TextBox>("ViewPreviewPhysicsTextBox").Text = string.Join(Environment.NewLine, physicsLines);
		}

	private void UpdateViewPreviewViewer(bool resetCamera)
	{
		var preview = viewPreview;
		var modeCombo = GetRequiredControl<ComboBox>("ViewPreviewModeComboBox");
		var lodCombo = GetRequiredControl<ComboBox>("ViewPreviewLodComboBox");
		var materialCombo = GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox");

		var modeIndex = modeCombo.SelectedIndex;

		ModelGeometry? geometry = null;
		var statusText = string.Empty;

		if (preview is null)
		{
			geometry = null;
			statusText = string.Empty;
		}
		else if (modeIndex == 1)
		{
			geometry = preview.PhysicsGeometry;
			statusText = geometry is null
				? $"Physics: {preview.PhysicsError ?? "not loaded"}"
				: $"Physics triangles: {geometry.Triangles.Count:N0}";
		}
		else
		{
			geometry = preview.MeshGeometry;
			statusText = geometry is null
				? $"Model: {preview.MeshError ?? "not loaded"}"
				: $"Model triangles: {geometry.Triangles.Count:N0} (LOD {preview.LodIndex})";
		}

		lodCombo.IsEnabled = modeIndex == 0;
		materialCombo.IsEnabled = modeIndex == 0;

		var viewer = GetRequiredControl<ModelViewerControl>("ViewPreviewControl");
		viewer.SetGeometry(geometry, resetCamera);

		GetRequiredControl<TextBlock>("ViewPreviewInfoTextBlock").Text = statusText;

		UpdateViewPreviewMaterialFilter();
	}

	private void UpdateViewPreviewMaterialFilter()
	{
		var modeIndex = GetComboBoxIndex("ViewPreviewModeComboBox");
		var viewer = GetRequiredControl<ModelViewerControl>("ViewPreviewControl");
		if (modeIndex != 0)
		{
			viewer.SetMaterialFilter(null);
			return;
		}

		var combo = GetRequiredControl<ComboBox>("ViewPreviewMaterialComboBox");
		if (combo.SelectedItem is ViewPreviewMaterialListItem item && item.Index >= 0)
		{
			viewer.SetMaterialFilter(item.Index);
		}
		else
		{
			viewer.SetMaterialFilter(null);
		}
	}

	private static string NormalizeMaterialName(string path)
	{
		path = (path ?? string.Empty).Replace('\\', '/').Trim();
		if (path.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
		{
			path = path[..^4];
		}

		return path;
	}

		private void OnViewUseInDecompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var mdlPath = GetText("ViewMdlTextBox");
				if (string.IsNullOrWhiteSpace(mdlPath))
				{
					AppendLog("View: select an MDL first.");
					return;
				}

				GetRequiredControl<TextBox>("DecompileMdlTextBox").Text = mdlPath;
				SelectMainTab("DecompileTabItem");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnViewUseInInspectClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var mdlPath = GetText("ViewMdlTextBox");
				if (string.IsNullOrWhiteSpace(mdlPath))
				{
					AppendLog("View: select an MDL first.");
					return;
				}

				GetRequiredControl<TextBox>("InspectPathTextBox").Text = mdlPath;
				SelectMainTab("InspectTabItem");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnViewRunGameClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var viewAppIdText = GetText("ViewSteamAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(viewAppIdText) && uint.TryParse(viewAppIdText, out var viewAppId) && viewAppId != 0)
				{
					TryOpenUri($"steam://rungameid/{viewAppId}");
					AppendLog($"Requested Steam launch: {viewAppId}");
					return;
				}

				var toolchainAppIdText = GetText("ToolchainSelectedAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(toolchainAppIdText) && uint.TryParse(toolchainAppIdText, out var toolchainAppId) && toolchainAppId != 0)
				{
					TryOpenUri($"steam://rungameid/{toolchainAppId}");
					AppendLog($"Requested Steam launch: {toolchainAppId}");
					return;
				}

				AppendLog("View: set a Steam AppID (or select a game in Games tab) to run.");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnViewOpenMappingToolClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			OnToolchainOpenMappingToolClicked(sender, e);
		}

	private async void OnBrowseViewMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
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
			GetRequiredControl<TextBox>("ViewMdlTextBox").Text = path;
		}
	}

	private async void OnBrowseViewGameDirClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select game folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ViewGameDirTextBox").Text = path;
		}
	}

	private async void OnBrowseViewHlmvClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select HLMV",
			fileTypes: new[]
			{
				new FilePickerFileType("HLMV") { Patterns = new[] { "hlmv*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			});

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ViewHlmvTextBox").Text = path;
		}
	}

	private async void OnBrowseViewSteamRootClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select Steam folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ViewSteamRootTextBox").Text = path;
		}
	}

	private async void OnBrowseViewWinePrefixClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select WINEPREFIX folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ViewWinePrefixTextBox").Text = path;
		}
	}
}
