using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App.Progress;
using Stunstick.App.Toolchain;
using System.Text.RegularExpressions;

namespace Stunstick.Desktop;

// The Games tab.
public sealed partial class MainWindow
{
		private sealed class ToolchainPresetListItem
		{
			public ToolchainPreset Preset { get; }
			public string? SteamRoot { get; }

		public ToolchainPresetListItem(ToolchainPreset preset, string? steamRoot)
		{
			Preset = preset ?? throw new ArgumentNullException(nameof(preset));
			SteamRoot = steamRoot;
		}

		public override string ToString()
		{
				return $"{Preset.Name} ({Preset.AppId})";
			}
		}

		private sealed class ToolchainCustomPresetListItem
		{
			public ToolchainCustomPreset Preset { get; }

			public ToolchainCustomPresetListItem(ToolchainCustomPreset preset)
			{
				Preset = preset ?? throw new ArgumentNullException(nameof(preset));
			}

			public override string ToString()
			{
				var name = string.IsNullOrWhiteSpace(Preset.Name) ? "Custom preset" : Preset.Name!.Trim();
				return $"{name} (Custom)";
			}
		}

	private void InitializeToolchainEngineComboBox()
	{
		try
		{
			var combo = GetRequiredControl<ComboBox>("ToolchainEngineComboBox");
			combo.ItemsSource = ToolchainEngines.Select(e => e.ToString()).ToArray();
			combo.SelectedIndex = 0;
		}
		catch
		{
		}
	}

		private void OnSteamListClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
			var steamRoot = GetText("ToolchainSteamRootTextBox");
			if (!string.IsNullOrWhiteSpace(steamRoot) && !Directory.Exists(steamRoot))
			{
				throw new InvalidDataException("Steam Root folder not found.");
			}

			var steamRootToUse = string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot;
			var resolvedSteamRoot = Stunstick.Core.Steam.SteamInstallLocator.FindSteamRoot(steamRootToUse);
			if (resolvedSteamRoot is null && toolchainLibraryRoots.Count == 0)
			{
				throw new InvalidDataException("Steam install not found.");
			}

			if (steamRootToUse is null && resolvedSteamRoot is not null)
			{
				GetRequiredControl<TextBox>("ToolchainSteamRootTextBox").Text = resolvedSteamRoot;
			}

			var presets = ToolchainDiscovery.DiscoverSteamPresets(resolvedSteamRoot, toolchainLibraryRoots);

				toolchainAllPresets = presets
					.Select(preset => new ToolchainPresetListItem(preset, resolvedSteamRoot ?? steamRootToUse))
					.ToArray();

				UpdateToolchainPresetList();
				UpdateWorkshopPublishGamePresetList();

			if (resolvedSteamRoot is not null)
			{
				var libraries = Stunstick.Core.Steam.SteamLibraryScanner.GetLibraryRoots(resolvedSteamRoot);
				AppendLog($"Steam library roots: {libraries.Count}");
				foreach (var root in libraries)
				{
					AppendLog($"  {root}");
				}
			}
			if (toolchainLibraryRoots.Count > 0)
			{
				AppendLog($"Extra library roots: {toolchainLibraryRoots.Count}");
				foreach (var root in toolchainLibraryRoots)
				{
					AppendLog($"  {root}");
				}
			}

			AppendLog($"Found {presets.Count} Steam app(s).");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

	private void OnToolchainSearchTextChanged(object? sender, TextChangedEventArgs e)
	{
		UpdateToolchainPresetList();
	}

		private void UpdateToolchainPresetList()
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
			var search = GetText("ToolchainSearchTextBox");

			var items = new List<object>(capacity: toolchainCustomPresets.Count + toolchainAllPresets.Count);
			items.AddRange(toolchainCustomPresets
				.OrderBy(p => p.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
				.Select(preset => new ToolchainCustomPresetListItem(preset)));
			items.AddRange(toolchainAllPresets);

			var filtered = string.IsNullOrWhiteSpace(search)
				? items
				: items.Where(item => ToolchainItemMatchesSearch(item, search!)).ToList();

			listBox.ItemsSource = filtered;

			if (!string.IsNullOrWhiteSpace(toolchainSelectedCustomId))
			{
				var toSelect = filtered
					.OfType<ToolchainCustomPresetListItem>()
					.FirstOrDefault(i => string.Equals(i.Preset.Id, toolchainSelectedCustomId, StringComparison.Ordinal));
				if (toSelect is not null)
				{
					listBox.SelectedItem = toSelect;
					return;
				}
			}

			if (toolchainSelectedAppId is not null)
			{
				var toSelect = filtered
					.OfType<ToolchainPresetListItem>()
					.FirstOrDefault(i => i.Preset.AppId == toolchainSelectedAppId.Value);
				if (toSelect is not null)
				{
					listBox.SelectedItem = toSelect;
				}
			}
		}

		private static bool ToolchainItemMatchesSearch(object item, string search)
		{
			if (item is ToolchainPresetListItem steam)
			{
				return steam.Preset.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
					steam.Preset.AppId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
			}

			if (item is ToolchainCustomPresetListItem custom)
			{
				var name = custom.Preset.Name ?? string.Empty;
				return name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
					"custom".Contains(search, StringComparison.OrdinalIgnoreCase);
			}

			return false;
		}

		private void UpdateToolchainLibraryUi()
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainLibraryRootsListBox");
			listBox.ItemsSource = toolchainLibraryRoots
				.Select(path => path.Trim())
				.Where(p => !string.IsNullOrWhiteSpace(p))
				.OrderBy(p => p, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
				.ToList();

			var removeButton = GetRequiredControl<Button>("ToolchainLibraryRootRemoveButton");
			removeButton.IsEnabled = listBox.SelectedItem is string;
		}

		private void UpdateToolchainMacroUi()
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainMacrosListBox");
			var selectedName = (listBox.SelectedItem as ToolchainMacro)?.Name;

			listBox.ItemsSource = toolchainMacros
				.Where(m => !string.IsNullOrWhiteSpace(m.Name))
				.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
				.ToList();

			if (!string.IsNullOrWhiteSpace(selectedName))
			{
				var match = toolchainMacros.FirstOrDefault(m => string.Equals(m.Name, selectedName, StringComparison.OrdinalIgnoreCase));
				if (match is not null)
				{
					listBox.SelectedItem = match;
				}
			}

			var deleteButton = GetRequiredControl<Button>("ToolchainMacroDeleteButton");
			deleteButton.IsEnabled = listBox.SelectedItem is ToolchainMacro;
		}

		private void ReloadToolchainSelection()
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
			if (listBox.SelectedItem is ToolchainPresetListItem item)
			{
				PopulateToolchainDetails(item);
				return;
			}

			if (listBox.SelectedItem is ToolchainCustomPresetListItem customItem)
			{
				PopulateToolchainDetails(customItem);
				return;
			}
		}

		private void OnToolchainSelectionChanged(object? sender, SelectionChangedEventArgs e)
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
			if (listBox.SelectedItem is ToolchainPresetListItem item)
			{
				toolchainSelectedAppId = item.Preset.AppId;
				toolchainSelectedCustomId = null;
				PopulateToolchainDetails(item);
				return;
			}

			if (listBox.SelectedItem is ToolchainCustomPresetListItem customItem)
			{
				toolchainSelectedCustomId = customItem.Preset.Id;
				toolchainSelectedAppId = null;
				PopulateToolchainDetails(customItem);
				return;
			}

			toolchainSelectedAppId = null;
			toolchainSelectedCustomId = null;
			ClearToolchainDetails();
		}

		private void OnToolchainLibraryRootSelectionChanged(object? sender, SelectionChangedEventArgs e)
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainLibraryRootsListBox");
			var removeButton = GetRequiredControl<Button>("ToolchainLibraryRootRemoveButton");
			removeButton.IsEnabled = listBox.SelectedItem is string;
		}

		private async void OnToolchainLibraryRootAddClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var path = await BrowseFolderAsync("Select Steam library folder").ConfigureAwait(true);
				if (string.IsNullOrWhiteSpace(path))
				{
					return;
				}

				var fullPath = Path.GetFullPath(path);
				if (!Directory.Exists(fullPath))
				{
					throw new DirectoryNotFoundException($"Folder not found: \"{fullPath}\".");
				}

				var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
				if (toolchainLibraryRoots.Contains(fullPath, comparer))
				{
					AppendLog("Library root already added.");
					return;
				}

				toolchainLibraryRoots.Add(fullPath);
				UpdateToolchainLibraryUi();
				SaveSettings();
				AppendLog($"Added library root: {fullPath}. Click List to rescan Steam games.");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnToolchainLibraryRootRemoveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainLibraryRootsListBox");
				if (listBox.SelectedItem is not string selected || string.IsNullOrWhiteSpace(selected))
				{
					return;
				}

				var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
				toolchainLibraryRoots.RemoveAll(p => comparer.Equals(p, selected));
				UpdateToolchainLibraryUi();
				SaveSettings();
				AppendLog($"Removed library root: {selected}. Click List to rescan Steam games.");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnToolchainMacroSelectionChanged(object? sender, SelectionChangedEventArgs e)
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainMacrosListBox");
			var macro = listBox.SelectedItem as ToolchainMacro;

			GetRequiredControl<TextBox>("ToolchainMacroNameTextBox").Text = macro?.Name ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainMacroPathTextBox").Text = macro?.Path ?? string.Empty;

			var deleteButton = GetRequiredControl<Button>("ToolchainMacroDeleteButton");
			deleteButton.IsEnabled = macro is not null;
		}

		private async void OnToolchainMacroBrowseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select folder for macro").ConfigureAwait(true);
			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}

			GetRequiredControl<TextBox>("ToolchainMacroPathTextBox").Text = path;
		}

		private void OnToolchainMacroNewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var listBox = GetRequiredControl<ListBox>("ToolchainMacrosListBox");
			listBox.SelectedItem = null;
			GetRequiredControl<TextBox>("ToolchainMacroNameTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ToolchainMacroPathTextBox").Text = string.Empty;
			GetRequiredControl<Button>("ToolchainMacroDeleteButton").IsEnabled = false;
		}

		private void OnToolchainMacroDeleteClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainMacrosListBox");
				if (listBox.SelectedItem is not ToolchainMacro macro)
				{
					return;
				}

				toolchainMacros.Remove(macro);
				UpdateToolchainMacroUi();
				OnToolchainMacroNewClicked(sender, e);
				SaveSettings();
				ReloadToolchainSelection();
				AppendLog($"Deleted macro: {macro.Name}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnToolchainMacroSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var name = GetText("ToolchainMacroNameTextBox").Trim();
				if (string.IsNullOrWhiteSpace(name))
				{
					throw new InvalidDataException("Enter a macro name.");
				}

				if (!Regex.IsMatch(name, "^[A-Za-z0-9_]+$"))
				{
					throw new InvalidDataException("Macro name can only contain letters, numbers, and underscores.");
				}

				var path = GetText("ToolchainMacroPathTextBox").Trim();
				if (string.IsNullOrWhiteSpace(path))
				{
					throw new InvalidDataException("Enter a macro path.");
				}

				var fullPath = Path.GetFullPath(path);
				if (!Directory.Exists(fullPath))
				{
					throw new DirectoryNotFoundException($"Folder not found: \"{fullPath}\".");
				}

				var existing = toolchainMacros.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
				if (existing is null)
				{
					toolchainMacros.Add(new ToolchainMacro { Name = name, Path = fullPath });
				}
				else
				{
					existing.Name = name;
					existing.Path = fullPath;
				}

				UpdateToolchainMacroUi();
				SaveSettings();
				ReloadToolchainSelection();
				AppendLog($"Saved macro: $({name}) -> {fullPath}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}
		private void PopulateToolchainDetails(ToolchainPresetListItem item)
		{
			SetToolchainDetailsEditMode(isCustom: false);

			var preset = item.Preset;
			var steamRoot = item.SteamRoot;
			var installDir = preset.GameDirectory;

		GetRequiredControl<TextBox>("ToolchainSelectedNameTextBox").Text = preset.Name;
		GetRequiredControl<TextBox>("ToolchainSelectedAppIdTextBox").Text = preset.AppId.ToString();
		GetRequiredControl<TextBox>("ToolchainSelectedInstallDirTextBox").Text = installDir;

		var overrides = toolchainOverrides.FirstOrDefault(o => o.AppId == preset.AppId);
		var overrideGameDir = ExpandToolchainPathTemplate(overrides?.GameDirectory, steamRoot, installDir, toolchainMacros);
		var engine = overrides?.GameEngine ?? preset.GameEngine;

		var candidates = ToolchainDiscovery.FindGameDirectoryCandidates(installDir);
		var selectedGameDir = !string.IsNullOrWhiteSpace(overrideGameDir)
			? overrideGameDir
			: candidates.FirstOrDefault();

		SetToolchainEngine(engine);
		SetToolchainGameDirCandidates(candidates, selectedGameDir);

		var studioMdl = ExpandToolchainPathTemplate(overrides?.StudioMdlPath, steamRoot, installDir, toolchainMacros) ?? preset.StudioMdlPath;
		var goldSrcStudioMdl = ExpandToolchainPathTemplate(overrides?.GoldSrcStudioMdlPath, steamRoot, installDir, toolchainMacros) ?? preset.GoldSrcStudioMdlPath;
		var source2StudioMdl = ExpandToolchainPathTemplate(overrides?.Source2StudioMdlPath, steamRoot, installDir, toolchainMacros) ?? preset.Source2StudioMdlPath;
		var hlmv = ExpandToolchainPathTemplate(overrides?.HlmvPath, steamRoot, installDir, toolchainMacros) ?? preset.HlmvPath;
		var hammer = ExpandToolchainPathTemplate(overrides?.HammerPath, steamRoot, installDir, toolchainMacros) ?? preset.HammerPath ?? ToolchainDiscovery.FindHammerPath(installDir);
		var vpkTool = ExpandToolchainPathTemplate(overrides?.VpkToolPath, steamRoot, installDir, toolchainMacros) ?? preset.VpkToolPath ?? ToolchainDiscovery.FindVpkPath(installDir);
		var gmad = ExpandToolchainPathTemplate(overrides?.GmadPath, steamRoot, installDir, toolchainMacros) ?? preset.GmadPath ?? ToolchainDiscovery.FindGmadPath(installDir);
		var packerTool = ExpandToolchainPathTemplate(overrides?.PackerToolPath, steamRoot, installDir, toolchainMacros)
			?? preset.PackerToolPath
			?? vpkTool
			?? gmad;

		if (string.IsNullOrWhiteSpace(studioMdl) && engine == ToolchainGameEngine.Source)
		{
			studioMdl = ToolchainDiscovery.FindBundledStudioMdlPath();
		}

		GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = studioMdl ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainGoldSrcStudioMdlTextBox").Text = goldSrcStudioMdl ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainSource2StudioMdlTextBox").Text = source2StudioMdl ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainHlmvTextBox").Text = hlmv ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainHammerTextBox").Text = hammer ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainPackerToolTextBox").Text = packerTool ?? string.Empty;
		GetRequiredControl<TextBox>("ToolchainVpkToolTextBox").Text = vpkTool ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainGmadTextBox").Text = gmad ?? string.Empty;

			AppendLog($"Selected game: {preset.AppId} — {preset.Name}");
			if (candidates.Count == 0)
			{
				if (engine == ToolchainGameEngine.Unknown)
				{
					AppendLog("Note: No Source game folders found (no gameinfo.txt/gameinfo.gi/liblist.gam). This may not be a Source engine game.");
				}
				else
				{
					AppendLog("Note: No game folders found (no gameinfo.txt). Pick a Game Dir manually if you want to use -game.");
				}
			}
			else
			{
				var anyGameInfoTxt = candidates.Any(p => File.Exists(Path.Combine(p, "gameinfo.txt")));
				var anyGameInfoGi = candidates.Any(p => File.Exists(Path.Combine(p, "gameinfo.gi")));
				if (!anyGameInfoTxt && anyGameInfoGi)
			{
				AppendLog("Note: This looks like a Source 2 install (gameinfo.gi). Source 2 workflows are not supported yet.");
			}
		}
		if (string.IsNullOrWhiteSpace(studioMdl))
		{
			AppendLog("Note: StudioMDL not found for this install; set it manually or verify the install.");
		}
		if (string.IsNullOrWhiteSpace(hlmv))
		{
			AppendLog("Note: HLMV not found for this install; set it manually or verify the install.");
		}
		if (string.IsNullOrWhiteSpace(hammer))
		{
			AppendLog("Note: Hammer not found for this install; set it manually or verify the install.");
			}
		}

		private void PopulateToolchainDetails(ToolchainCustomPresetListItem item)
		{
			SetToolchainDetailsEditMode(isCustom: true);

			var preset = item.Preset;
			var steamRoot = GetText("ToolchainSteamRootTextBox");

			var name = string.IsNullOrWhiteSpace(preset.Name) ? "Custom preset" : preset.Name!.Trim();

			var installDir = ExpandToolchainPathTemplate(preset.InstallDirectory, steamRoot, installDir: null, toolchainMacros) ?? string.Empty;
			string? installDirFull = null;
			if (!string.IsNullOrWhiteSpace(installDir))
			{
				try
				{
					installDirFull = Path.GetFullPath(installDir);
				}
				catch
				{
					installDirFull = installDir;
				}
			}

			GetRequiredControl<TextBox>("ToolchainSelectedNameTextBox").Text = name;
			GetRequiredControl<TextBox>("ToolchainSelectedAppIdTextBox").Text = string.Empty;
			GetRequiredControl<TextBox>("ToolchainSelectedInstallDirTextBox").Text = installDir;

			var engine = preset.GameEngine;

			var candidates = !string.IsNullOrWhiteSpace(installDirFull) && Directory.Exists(installDirFull)
				? ToolchainDiscovery.FindGameDirectoryCandidates(installDirFull)
				: Array.Empty<string>();

			var selectedGameDir = ExpandToolchainPathTemplate(preset.GameDirectory, steamRoot, installDirFull, toolchainMacros);
			if (string.IsNullOrWhiteSpace(selectedGameDir))
			{
				selectedGameDir = candidates.FirstOrDefault();
			}

			SetToolchainEngine(engine);
			SetToolchainGameDirCandidates(candidates, selectedGameDir);

			var studioMdl = ExpandToolchainPathTemplate(preset.StudioMdlPath, steamRoot, installDirFull, toolchainMacros);
			var hlmv = ExpandToolchainPathTemplate(preset.HlmvPath, steamRoot, installDirFull, toolchainMacros);
			var hammer = ExpandToolchainPathTemplate(preset.HammerPath, steamRoot, installDirFull, toolchainMacros);
			var packerTool = ExpandToolchainPathTemplate(preset.PackerToolPath, steamRoot, installDirFull, toolchainMacros);
			var vpkTool = ExpandToolchainPathTemplate(preset.VpkToolPath, steamRoot, installDirFull, toolchainMacros);
			var gmad = ExpandToolchainPathTemplate(preset.GmadPath, steamRoot, installDirFull, toolchainMacros);

			if (string.IsNullOrWhiteSpace(studioMdl) && !string.IsNullOrWhiteSpace(installDirFull))
			{
				studioMdl = ToolchainDiscovery.FindStudioMdlPath(installDirFull);
			}
			if (string.IsNullOrWhiteSpace(studioMdl) && engine == ToolchainGameEngine.Source)
			{
				studioMdl = ToolchainDiscovery.FindBundledStudioMdlPath();
			}
			if (string.IsNullOrWhiteSpace(hlmv) && !string.IsNullOrWhiteSpace(installDirFull))
			{
				hlmv = ToolchainDiscovery.FindHlmvPath(installDirFull);
			}
			if (string.IsNullOrWhiteSpace(hammer) && !string.IsNullOrWhiteSpace(installDirFull))
			{
				hammer = ToolchainDiscovery.FindHammerPath(installDirFull);
			}
			if (string.IsNullOrWhiteSpace(packerTool))
			{
				packerTool = vpkTool ?? gmad;
			}
			if (string.IsNullOrWhiteSpace(vpkTool) && !string.IsNullOrWhiteSpace(installDirFull))
			{
				vpkTool = ToolchainDiscovery.FindVpkPath(installDirFull);
			}
			if (string.IsNullOrWhiteSpace(gmad) && !string.IsNullOrWhiteSpace(installDirFull))
			{
				gmad = ToolchainDiscovery.FindGmadPath(installDirFull);
			}

			GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = studioMdl ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainHlmvTextBox").Text = hlmv ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainHammerTextBox").Text = hammer ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainPackerToolTextBox").Text = packerTool ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainVpkToolTextBox").Text = vpkTool ?? string.Empty;
			GetRequiredControl<TextBox>("ToolchainGmadTextBox").Text = gmad ?? string.Empty;

			AppendLog($"Selected custom preset: {name}");
			if (string.IsNullOrWhiteSpace(installDir))
			{
				AppendLog("Note: Set an Install Dir to enable game folder discovery.");
			}
		}

		private void ClearToolchainDetails()
		{
		GetRequiredControl<TextBox>("ToolchainSelectedNameTextBox").Text = string.Empty;
		GetRequiredControl<TextBox>("ToolchainSelectedAppIdTextBox").Text = string.Empty;
		GetRequiredControl<TextBox>("ToolchainSelectedInstallDirTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainGoldSrcStudioMdlTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainSource2StudioMdlTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainHlmvTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainHammerTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainPackerToolTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainVpkToolTextBox").Text = string.Empty;
	GetRequiredControl<TextBox>("ToolchainGmadTextBox").Text = string.Empty;
		var engineCombo = GetRequiredControl<ComboBox>("ToolchainEngineComboBox");
		engineCombo.SelectedItem = null;
		var combo = GetRequiredControl<ComboBox>("ToolchainGameDirComboBox");
			combo.ItemsSource = Array.Empty<string>();
			combo.SelectedItem = null;

			SetToolchainDetailsEditMode(isCustom: false);
		}

		private void SetToolchainDetailsEditMode(bool isCustom)
		{
			GetRequiredControl<TextBox>("ToolchainSelectedNameTextBox").IsReadOnly = !isCustom;
			GetRequiredControl<TextBox>("ToolchainSelectedInstallDirTextBox").IsReadOnly = !isCustom;

			var installBrowse = GetRequiredControl<Button>("ToolchainInstallDirBrowseButton");
			installBrowse.IsVisible = isCustom;

			var deleteCustom = GetRequiredControl<Button>("ToolchainDeleteCustomPresetButton");
			deleteCustom.IsEnabled = isCustom;
		}

		private async void OnBrowseToolchainInstallDirClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is not ToolchainCustomPresetListItem)
				{
					throw new InvalidDataException("Select a custom preset first.");
				}

				var path = await BrowseFolderAsync("Select install folder").ConfigureAwait(true);
				if (string.IsNullOrWhiteSpace(path))
				{
					return;
				}

				GetRequiredControl<TextBox>("ToolchainSelectedInstallDirTextBox").Text = path;

				string? installDirFull = null;
				try
				{
					installDirFull = Path.GetFullPath(path);
				}
				catch
				{
					installDirFull = path;
				}

				if (!string.IsNullOrWhiteSpace(installDirFull) && Directory.Exists(installDirFull))
				{
					var detectedEngine = ToolchainDiscovery.DetectEngine(installDirFull);
					SetToolchainEngine(detectedEngine);
				}

				var candidates = !string.IsNullOrWhiteSpace(installDirFull) && Directory.Exists(installDirFull)
					? ToolchainDiscovery.FindGameDirectoryCandidates(installDirFull)
					: Array.Empty<string>();

				var selectedGameDir = GetComboBoxText("ToolchainGameDirComboBox");
				if (string.IsNullOrWhiteSpace(selectedGameDir))
				{
					selectedGameDir = candidates.FirstOrDefault();
				}

				SetToolchainGameDirCandidates(candidates, selectedGameDir);

				var studiomdl = GetText("ToolchainStudioMdlTextBox");
				if (!string.IsNullOrWhiteSpace(studiomdl) && !studiomdl.Contains("$(", StringComparison.Ordinal) && !File.Exists(studiomdl))
				{
					studiomdl = string.Empty;
				}

				var hlmv = GetText("ToolchainHlmvTextBox");
				if (!string.IsNullOrWhiteSpace(hlmv) && !hlmv.Contains("$(", StringComparison.Ordinal) && !File.Exists(hlmv))
				{
					hlmv = string.Empty;
				}

				var hammer = GetText("ToolchainHammerTextBox");
				if (!string.IsNullOrWhiteSpace(hammer) && !hammer.Contains("$(", StringComparison.Ordinal) && !File.Exists(hammer))
				{
					hammer = string.Empty;
				}
				var vpkTool = GetText("ToolchainVpkToolTextBox");
				if (!string.IsNullOrWhiteSpace(vpkTool) && !vpkTool.Contains("$(", StringComparison.Ordinal) && !File.Exists(vpkTool))
				{
					vpkTool = string.Empty;
				}
				var gmad = GetText("ToolchainGmadTextBox");
				if (!string.IsNullOrWhiteSpace(gmad) && !gmad.Contains("$(", StringComparison.Ordinal) && !File.Exists(gmad))
				{
					gmad = string.Empty;
				}
				var packerTool = GetText("ToolchainPackerToolTextBox");
				if (!string.IsNullOrWhiteSpace(packerTool) && !packerTool.Contains("$(", StringComparison.Ordinal) && !File.Exists(packerTool))
				{
					packerTool = string.Empty;
				}

				if (!string.IsNullOrWhiteSpace(installDirFull) && Directory.Exists(installDirFull))
				{
					if (string.IsNullOrWhiteSpace(studiomdl))
					{
						studiomdl = ToolchainDiscovery.FindStudioMdlPath(installDirFull) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = studiomdl;
					}
					if (string.IsNullOrWhiteSpace(hlmv))
					{
						hlmv = ToolchainDiscovery.FindHlmvPath(installDirFull) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainHlmvTextBox").Text = hlmv;
					}
					if (string.IsNullOrWhiteSpace(hammer))
					{
						hammer = ToolchainDiscovery.FindHammerPath(installDirFull) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainHammerTextBox").Text = hammer;
					}
					if (string.IsNullOrWhiteSpace(vpkTool))
					{
						vpkTool = ToolchainDiscovery.FindVpkPath(installDirFull) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainVpkToolTextBox").Text = vpkTool;
					}
					if (string.IsNullOrWhiteSpace(gmad))
					{
						gmad = ToolchainDiscovery.FindGmadPath(installDirFull) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainGmadTextBox").Text = gmad;
					}
					if (string.IsNullOrWhiteSpace(packerTool))
					{
						packerTool = FirstNonEmpty(vpkTool, gmad) ?? string.Empty;
						GetRequiredControl<TextBox>("ToolchainPackerToolTextBox").Text = packerTool;
					}
				}
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnToolchainNewCustomPresetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var preset = new ToolchainCustomPreset
				{
					Name = GetUniqueToolchainCustomPresetName($"Custom preset {toolchainCustomPresets.Count + 1}")
				};

				toolchainCustomPresets.Add(preset);
				toolchainSelectedCustomId = preset.Id;
				toolchainSelectedAppId = null;

				SaveSettings();
				UpdateToolchainPresetList();
				AppendLog($"Created custom preset: {preset.Name}");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnToolchainCloneAsCustomPresetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is null)
				{
					throw new InvalidDataException("Select a game first.");
				}

				var baseName = GetText("ToolchainSelectedNameTextBox");
				baseName = string.IsNullOrWhiteSpace(baseName) ? "Custom preset" : baseName.Trim();

				var cloneName = GetUniqueToolchainCustomPresetName($"{baseName} (copy)");
				GetRequiredControl<TextBox>("ToolchainSelectedNameTextBox").Text = cloneName;

				var preset = new ToolchainCustomPreset();
				toolchainCustomPresets.Add(preset);
				toolchainSelectedCustomId = preset.Id;
				toolchainSelectedAppId = null;

				try
				{
					SaveToolchainCustomPreset(preset);
				}
				catch
				{
					toolchainCustomPresets.RemoveAll(p => p.Id == preset.Id);
					toolchainSelectedCustomId = null;
					throw;
				}
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private async void OnToolchainDeleteCustomPresetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is not ToolchainCustomPresetListItem item)
				{
					AppendLog("Select a custom preset first.");
					return;
				}

				var name = string.IsNullOrWhiteSpace(item.Preset.Name) ? "Custom preset" : item.Preset.Name!.Trim();
				var confirm = new ConfirmWindow($"Delete custom preset \"{name}\"?");
				var ok = await confirm.ShowDialog<bool>(this);
				if (!ok)
				{
					return;
				}

				var removed = toolchainCustomPresets.RemoveAll(p => p.Id == item.Preset.Id);
				toolchainSelectedCustomId = null;
				toolchainSelectedAppId = null;

				SaveSettings();
				UpdateToolchainPresetList();
				ClearToolchainDetails();

				AppendLog(removed > 0 ? $"Deleted custom preset: {name}" : "Custom preset not found.");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private string GetUniqueToolchainCustomPresetName(string desiredName)
		{
			var baseName = string.IsNullOrWhiteSpace(desiredName) ? "Custom preset" : desiredName.Trim();

			var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
			var existingNames = toolchainCustomPresets
				.Select(p => p.Name)
				.Where(name => !string.IsNullOrWhiteSpace(name))
				.Select(name => name!.Trim())
				.ToHashSet(comparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

			if (!existingNames.Contains(baseName))
			{
				return baseName;
			}

			var suffix = 2;
			while (true)
			{
				var candidate = $"{baseName} {suffix}";
				if (!existingNames.Contains(candidate))
				{
					return candidate;
				}

				suffix++;
			}
		}

	private void SetToolchainGameDirCandidates(IReadOnlyList<string> candidates, string? selected)
	{
		var combo = GetRequiredControl<ComboBox>("ToolchainGameDirComboBox");

	var items = new List<string>();
	if (candidates.Count > 0)
	{
		items.AddRange(candidates);
	}

	if (!string.IsNullOrWhiteSpace(selected) &&
		!items.Contains(selected, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
	{
		items.Insert(0, selected);
	}

	combo.ItemsSource = items;
	combo.SelectedItem = string.IsNullOrWhiteSpace(selected) ? null : selected;
}

	private void SetToolchainEngine(ToolchainGameEngine? engine)
	{
		var combo = GetRequiredControl<ComboBox>("ToolchainEngineComboBox");
		if (engine is null)
		{
			combo.SelectedItem = null;
			return;
		}

		var value = engine.Value.ToString();
		var match = combo.Items?.Cast<object?>()
			.FirstOrDefault(i => string.Equals(i?.ToString(), value, StringComparison.OrdinalIgnoreCase));

		combo.SelectedItem = match ?? value;
	}

	private ToolchainGameEngine GetSelectedToolchainEngineOrDefault()
	{
		var combo = GetRequiredControl<ComboBox>("ToolchainEngineComboBox");
		var selected = combo.SelectedItem?.ToString();
		if (Enum.TryParse<ToolchainGameEngine>(selected, out var engine))
		{
			return engine;
		}

		return ToolchainGameEngine.Source;
	}

	private static string? ExpandToolchainPathTemplate(
		string? value,
		string? steamRoot,
		string? installDir,
		IReadOnlyList<ToolchainMacro>? macros = null)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return null;
		}

		var result = value.Trim();
		if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
		{
			result = result.Replace("$(AppDir)", AppContext.BaseDirectory, StringComparison.Ordinal);
		}
		if (!string.IsNullOrWhiteSpace(steamRoot))
		{
			result = result.Replace("$(SteamRoot)", steamRoot, StringComparison.Ordinal);
		}
		if (!string.IsNullOrWhiteSpace(installDir))
		{
			result = result.Replace("$(InstallDir)", installDir, StringComparison.Ordinal);
		}

		if (macros is not null)
		{
			foreach (var macro in macros)
			{
				if (string.IsNullOrWhiteSpace(macro?.Name) || string.IsNullOrWhiteSpace(macro.Path))
				{
					continue;
				}

				result = result.Replace($"$({macro.Name})", macro.Path, StringComparison.Ordinal);
			}
		}

		return result;
	}

	private static string? CollapseToolchainPathTemplate(
		string? value,
		string? steamRoot,
		string? installDir,
		IReadOnlyList<ToolchainMacro>? macros = null)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return null;
		}

		string fullPath;
		try
		{
			fullPath = Path.GetFullPath(value.Trim());
		}
		catch
		{
			return value.Trim();
		}

		var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

		if (macros is not null)
		{
			foreach (var macro in macros)
			{
				if (string.IsNullOrWhiteSpace(macro?.Name) || string.IsNullOrWhiteSpace(macro.Path))
				{
					continue;
				}

				try
				{
					var macroFull = Path.GetFullPath(macro.Path);
					if (IsSubPathOf(fullPath, macroFull, comparison))
					{
						return "$(" + macro.Name + ")" + fullPath[macroFull.Length..];
					}
				}
				catch
				{
				}
			}
		}

		try
		{
			var appDirFull = Path.GetFullPath(AppContext.BaseDirectory);
			if (IsSubPathOf(fullPath, appDirFull, comparison))
			{
				return "$(AppDir)" + fullPath[appDirFull.Length..];
			}
		}
		catch
		{
		}

		if (!string.IsNullOrWhiteSpace(installDir))
		{
			try
			{
				var installFull = Path.GetFullPath(installDir);
				if (IsSubPathOf(fullPath, installFull, comparison))
				{
					return "$(InstallDir)" + fullPath[installFull.Length..];
				}
			}
			catch
			{
			}
		}

		if (!string.IsNullOrWhiteSpace(steamRoot))
		{
			try
			{
				var steamFull = Path.GetFullPath(steamRoot);
				if (IsSubPathOf(fullPath, steamFull, comparison))
				{
					return "$(SteamRoot)" + fullPath[steamFull.Length..];
				}
			}
			catch
			{
			}
		}

		return fullPath;
	}

	private static string? FirstNonEmpty(params string?[] values)
	{
		foreach (var value in values)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				return value;
			}
		}

		return null;
	}

	private static bool IsSubPathOf(string path, string root, StringComparison comparison)
	{
		var normalizedRoot = root;
		if (!normalizedRoot.EndsWith(Path.DirectorySeparatorChar))
		{
			normalizedRoot += Path.DirectorySeparatorChar;
		}

		return path.StartsWith(normalizedRoot, comparison);
	}

	private void OnToolchainGameDirSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		// Intentionally no-op for now. User applies via the buttons below.
	}

	private async void OnBrowseToolchainGameDirClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select game folder (contains gameinfo.txt)").ConfigureAwait(true);
		if (string.IsNullOrWhiteSpace(path))
		{
			return;
		}

		var combo = GetRequiredControl<ComboBox>("ToolchainGameDirComboBox");
		var existing = combo.ItemsSource as IEnumerable<string> ?? Array.Empty<string>();
		var items = existing.ToList();
		if (!items.Contains(path, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
		{
			items.Insert(0, path);
			combo.ItemsSource = items;
		}

		combo.SelectedItem = path;
	}

	private async void OnBrowseToolchainStudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select StudioMDL",
			fileTypes: new[]
			{
				new FilePickerFileType("StudioMDL") { Patterns = new[] { "studiomdl*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = path;
		}
	}

	private void OnToolchainUseBundledStudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var engine = GetSelectedToolchainEngineOrDefault();
			if (engine != ToolchainGameEngine.Source)
			{
				AppendLog("Bundled StudioMDL (MDLForge) targets Source 1. Set Engine=Source to use it.");
				return;
			}

			var bundled = ToolchainDiscovery.FindBundledStudioMdlPath();
			if (string.IsNullOrWhiteSpace(bundled))
			{
				AppendLog("Bundled StudioMDL not found. Build it via scripts/toolchain/build_studiomdl.sh (or build_studiomdl.ps1 on Windows).");
				return;
			}

			GetRequiredControl<TextBox>("ToolchainStudioMdlTextBox").Text = bundled;
			AppendLog($"Toolchain: using bundled StudioMDL: {bundled}");
		}
		catch (Exception ex)
		{
			AppendLog($"Toolchain: failed to set bundled StudioMDL: {ex.Message}");
		}
	}

	private async void OnBrowseToolchainHlmvClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select HLMV",
			fileTypes: new[]
			{
				new FilePickerFileType("HLMV") { Patterns = new[] { "hlmv*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainHlmvTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainHammerClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select Hammer",
			fileTypes: new[]
			{
				new FilePickerFileType("Hammer") { Patterns = new[] { "hammer*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainHammerTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainGoldSrcStudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select GoldSrc StudioMDL",
			fileTypes: new[]
			{
				new FilePickerFileType("StudioMDL") { Patterns = new[] { "studiomdl*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainGoldSrcStudioMdlTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainSource2StudioMdlClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select Source 2 resourcecompiler",
			fileTypes: new[]
			{
				new FilePickerFileType("resourcecompiler") { Patterns = new[] { "resourcecompiler*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainSource2StudioMdlTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainPackerToolClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select packer tool (VPK/GMAD)",
			fileTypes: new[]
			{
				new FilePickerFileType("VPK/GMAD") { Patterns = new[] { "vpk*", "gmad*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainPackerToolTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainVpkToolClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select VPK tool",
			fileTypes: new[]
			{
				new FilePickerFileType("VPK tool") { Patterns = new[] { "vpk*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainVpkToolTextBox").Text = path;
		}
	}

	private async void OnBrowseToolchainGmadClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseOpenFileAsync(
			"Select GMAD",
			fileTypes: new[]
			{
				new FilePickerFileType("GMAD") { Patterns = new[] { "gmad*", "*.exe" } },
				new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
			}).ConfigureAwait(true);

		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainGmadTextBox").Text = path;
		}
	}

	private async void OnToolchainOpenMappingToolClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			progress.Report(new StunstickProgress("Mapping", 0, 0, Message: "Launching..."));

			var hammerPath = GetText("ToolchainHammerTextBox");
			RequireFileExists(hammerPath, "Hammer");

			var gameDir = GetComboBoxText("ToolchainGameDirComboBox") ?? string.Empty;
			if (!string.IsNullOrWhiteSpace(gameDir) && !Directory.Exists(gameDir))
			{
				throw new DirectoryNotFoundException($"Game Dir not found: \"{gameDir}\".");
			}

			var args = new List<string>();
			if (!string.IsNullOrWhiteSpace(gameDir))
			{
				args.Add("-game");
				args.Add(gameDir);
			}

			var winePrefix = GetText("CompileWinePrefixTextBox");
			var wineCmd = GetText("CompileWineCommandTextBox");

			var launcher = new ToolchainLauncher(new SystemProcessLauncher());
			_ = await launcher.LaunchExternalToolAsync(
				toolPath: hammerPath,
				toolArguments: args,
				wineOptions: new WineOptions(
					Prefix: string.IsNullOrWhiteSpace(winePrefix) ? null : winePrefix,
					WineCommand: string.IsNullOrWhiteSpace(wineCmd) ? "wine" : wineCmd),
				steamRootOverride: null,
				waitForExit: false,
				cancellationToken: cancellationToken).ConfigureAwait(false);

			AppendLog("Mapping tool launched.");
		});
	}

			private void OnToolchainUseForCompileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				try
				{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is not ToolchainPresetListItem && listBox.SelectedItem is not ToolchainCustomPresetListItem)
				{
					throw new InvalidDataException("Select a game first.");
				}

				var appIdText = GetText("ToolchainSelectedAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(appIdText))
				{
					SetText("CompileSteamAppIdTextBox", appIdText);
				}
				else
				{
					SetText("CompileSteamAppIdTextBox", string.Empty);
				}

				var steamRoot = GetText("ToolchainSteamRootTextBox");
				if (!string.IsNullOrWhiteSpace(steamRoot))
				{
					SetText("CompileSteamRootTextBox", steamRoot);
				}

				var engine = GetSelectedToolchainEngineOrDefault();
				var gameDir = GetComboBoxText("ToolchainGameDirComboBox");
				if (!string.IsNullOrWhiteSpace(gameDir))
				{
				SetText("CompileGameDirTextBox", gameDir);
			}

			var studiomdl = GetText("ToolchainStudioMdlTextBox");
			var goldSrc = GetText("ToolchainGoldSrcStudioMdlTextBox");
			var source2 = GetText("ToolchainSource2StudioMdlTextBox");

			var compileTool = engine switch
			{
				ToolchainGameEngine.GoldSrc when !string.IsNullOrWhiteSpace(goldSrc) => goldSrc,
				ToolchainGameEngine.Source2 when !string.IsNullOrWhiteSpace(source2) => source2,
				_ => studiomdl
			};

				if (string.IsNullOrWhiteSpace(compileTool))
				{
					compileTool = !string.IsNullOrWhiteSpace(studiomdl) ? studiomdl : (!string.IsNullOrWhiteSpace(goldSrc) ? goldSrc : source2);
				}

				if (!string.IsNullOrWhiteSpace(compileTool))
				{
					SetText("CompileStudioMdlTextBox", compileTool);
				}

				SelectMainTab("CompileTabItem");
				AppendLog($"Applied selected game to Compile tab (Engine: {engine}).");
			}
			catch (Exception ex)
			{
			AppendError(ex);
		}
	}

			private void OnToolchainUseForViewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				try
				{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is not ToolchainPresetListItem && listBox.SelectedItem is not ToolchainCustomPresetListItem)
				{
					throw new InvalidDataException("Select a game first.");
				}

				var appIdText = GetText("ToolchainSelectedAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(appIdText))
				{
					SetText("ViewSteamAppIdTextBox", appIdText);
				}
				else
				{
					SetText("ViewSteamAppIdTextBox", string.Empty);
				}

				var steamRoot = GetText("ToolchainSteamRootTextBox");
				if (!string.IsNullOrWhiteSpace(steamRoot))
				{
					SetText("ViewSteamRootTextBox", steamRoot);
				}

				var gameDir = GetComboBoxText("ToolchainGameDirComboBox");
				if (!string.IsNullOrWhiteSpace(gameDir))
				{
				SetText("ViewGameDirTextBox", gameDir);
			}

			var hlmv = GetText("ToolchainHlmvTextBox");
				if (!string.IsNullOrWhiteSpace(hlmv))
				{
					SetText("ViewHlmvTextBox", hlmv);
				}

				SelectMainTab("ViewTabItem");
				AppendLog("Applied selected game to View tab.");
			}
			catch (Exception ex)
			{
			AppendError(ex);
		}
	}

			private void OnToolchainUseForPackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
			{
				try
				{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is not ToolchainPresetListItem && listBox.SelectedItem is not ToolchainCustomPresetListItem)
				{
					throw new InvalidDataException("Select a game first.");
				}

				var engine = GetSelectedToolchainEngineOrDefault();
				var packer = GetText("ToolchainPackerToolTextBox");
				var vpk = GetText("ToolchainVpkToolTextBox");
				var gmad = GetText("ToolchainGmadTextBox");

				string? chosen = engine switch
				{
					ToolchainGameEngine.GoldSrc => FirstNonEmpty(gmad, packer, vpk),
					ToolchainGameEngine.Source2 => FirstNonEmpty(vpk, packer, gmad),
					_ => FirstNonEmpty(vpk, packer, gmad)
				};

				if (!string.IsNullOrWhiteSpace(chosen))
				{
					SetText("PackVpkToolTextBox", chosen);
					AppendLog($"Applied packer tool to Pack tab (Engine: {engine}).");
				}
				else
				{
					AppendLog("No packer tool path set; add one in Games tab first.");
				}
			}
			catch (Exception ex)
			{
			AppendError(ex);
		}
	}

	private void OnToolchainRunGameClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var appIdText = GetText("ToolchainSelectedAppIdTextBox");
			if (string.IsNullOrWhiteSpace(appIdText) || !uint.TryParse(appIdText, out var appId))
			{
				throw new InvalidDataException("Select a Steam game first.");
			}

			TryOpenUri($"steam://rungameid/{appId}");
			AppendLog($"Requested Steam launch: {appId}");
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

		private void OnToolchainSaveOverridesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is ToolchainCustomPresetListItem customItem)
				{
					SaveToolchainCustomPreset(customItem.Preset);
					return;
				}

				if (listBox.SelectedItem is not ToolchainPresetListItem item)
				{
					throw new InvalidDataException("Select a game first.");
				}

			var preset = item.Preset;
			var steamRoot = item.SteamRoot;
			var installDir = preset.GameDirectory;

			var gameDir = GetComboBoxText("ToolchainGameDirComboBox");
			var studiomdl = GetText("ToolchainStudioMdlTextBox");
			var goldSrcStudioMdl = GetText("ToolchainGoldSrcStudioMdlTextBox");
			var source2StudioMdl = GetText("ToolchainSource2StudioMdlTextBox");
			var hlmv = GetText("ToolchainHlmvTextBox");
			var hammer = GetText("ToolchainHammerTextBox");
			var packerTool = GetText("ToolchainPackerToolTextBox");
			var vpkTool = GetText("ToolchainVpkToolTextBox");
			var gmad = GetText("ToolchainGmadTextBox");
			var engine = GetSelectedToolchainEngineOrDefault();

			if (!string.IsNullOrWhiteSpace(gameDir) && !Directory.Exists(gameDir))
			{
				throw new DirectoryNotFoundException($"Game Dir not found: \"{gameDir}\".");
			}

			if (!string.IsNullOrWhiteSpace(studiomdl) && !File.Exists(studiomdl))
			{
				throw new FileNotFoundException("StudioMDL not found.", studiomdl);
			}
			if (!string.IsNullOrWhiteSpace(goldSrcStudioMdl) && !File.Exists(goldSrcStudioMdl))
			{
				throw new FileNotFoundException("GoldSrc StudioMDL not found.", goldSrcStudioMdl);
			}
			if (!string.IsNullOrWhiteSpace(source2StudioMdl) && !File.Exists(source2StudioMdl))
			{
				throw new FileNotFoundException("Source2 resourcecompiler not found.", source2StudioMdl);
			}

			if (!string.IsNullOrWhiteSpace(hlmv) && !File.Exists(hlmv))
			{
				throw new FileNotFoundException("HLMV not found.", hlmv);
			}

			if (!string.IsNullOrWhiteSpace(hammer) && !File.Exists(hammer))
			{
				throw new FileNotFoundException("Hammer not found.", hammer);
			}
			if (!string.IsNullOrWhiteSpace(packerTool) && !File.Exists(packerTool))
			{
				throw new FileNotFoundException("Packer tool not found.", packerTool);
			}
			if (!string.IsNullOrWhiteSpace(vpkTool) && !File.Exists(vpkTool))
			{
				throw new FileNotFoundException("VPK tool not found.", vpkTool);
			}
			if (!string.IsNullOrWhiteSpace(gmad) && !File.Exists(gmad))
			{
				throw new FileNotFoundException("GMAD not found.", gmad);
			}

			var overrideEntry = toolchainOverrides.FirstOrDefault(o => o.AppId == preset.AppId);
			if (overrideEntry is null)
			{
				overrideEntry = new ToolchainPresetOverrides { AppId = preset.AppId };
				toolchainOverrides.Add(overrideEntry);
			}

			overrideEntry.GameDirectory = CollapseToolchainPathTemplate(gameDir, steamRoot, installDir, toolchainMacros);
			overrideEntry.StudioMdlPath = CollapseToolchainPathTemplate(studiomdl, steamRoot, installDir, toolchainMacros);
			overrideEntry.GoldSrcStudioMdlPath = CollapseToolchainPathTemplate(goldSrcStudioMdl, steamRoot, installDir, toolchainMacros);
			overrideEntry.Source2StudioMdlPath = CollapseToolchainPathTemplate(source2StudioMdl, steamRoot, installDir, toolchainMacros);
			overrideEntry.HlmvPath = CollapseToolchainPathTemplate(hlmv, steamRoot, installDir, toolchainMacros);
			overrideEntry.HammerPath = CollapseToolchainPathTemplate(hammer, steamRoot, installDir, toolchainMacros);
			overrideEntry.PackerToolPath = CollapseToolchainPathTemplate(packerTool, steamRoot, installDir, toolchainMacros);
			overrideEntry.VpkToolPath = CollapseToolchainPathTemplate(vpkTool, steamRoot, installDir, toolchainMacros);
			overrideEntry.GmadPath = CollapseToolchainPathTemplate(gmad, steamRoot, installDir, toolchainMacros);
			overrideEntry.GameEngine = engine;

				SaveSettings();
				AppendLog($"Saved overrides for: {preset.AppId} — {preset.Name}");
			}
			catch (Exception ex)
			{
			AppendError(ex);
			}
		}

		private void SaveToolchainCustomPreset(ToolchainCustomPreset preset)
		{
			if (preset is null)
			{
				throw new ArgumentNullException(nameof(preset));
			}

			var steamRoot = GetText("ToolchainSteamRootTextBox");

			var name = GetText("ToolchainSelectedNameTextBox");
			name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
			if (string.IsNullOrWhiteSpace(name))
			{
				throw new InvalidDataException("Enter a preset name.");
			}

			var installDirText = GetText("ToolchainSelectedInstallDirTextBox");
			installDirText = string.IsNullOrWhiteSpace(installDirText) ? null : installDirText.Trim();

			string? installDirFull = null;
			if (!string.IsNullOrWhiteSpace(installDirText))
			{
				if (!installDirText.Contains("$(", StringComparison.Ordinal))
				{
					installDirFull = Path.GetFullPath(installDirText);
					if (!Directory.Exists(installDirFull))
					{
						throw new DirectoryNotFoundException($"Install Dir not found: \"{installDirFull}\".");
					}
				}
			}

			var gameDir = GetComboBoxText("ToolchainGameDirComboBox");
			if (!string.IsNullOrWhiteSpace(gameDir))
			{
				gameDir = gameDir.Trim();
				if (!gameDir.Contains("$(", StringComparison.Ordinal) && !Directory.Exists(gameDir))
				{
					throw new DirectoryNotFoundException($"Game Dir not found: \"{gameDir}\".");
				}
			}

			var studiomdl = GetText("ToolchainStudioMdlTextBox");
			var goldSrcStudioMdl = GetText("ToolchainGoldSrcStudioMdlTextBox");
			var source2StudioMdl = GetText("ToolchainSource2StudioMdlTextBox");
			var hlmv = GetText("ToolchainHlmvTextBox");
			var hammer = GetText("ToolchainHammerTextBox");
			var packerTool = GetText("ToolchainPackerToolTextBox");
			var vpkTool = GetText("ToolchainVpkToolTextBox");
			var gmad = GetText("ToolchainGmadTextBox");
			var engine = GetSelectedToolchainEngineOrDefault();

			if (!string.IsNullOrWhiteSpace(studiomdl) && !studiomdl.Contains("$(", StringComparison.Ordinal) && !File.Exists(studiomdl))
			{
				throw new FileNotFoundException("StudioMDL not found.", studiomdl);
			}
			if (!string.IsNullOrWhiteSpace(goldSrcStudioMdl) && !goldSrcStudioMdl.Contains("$(", StringComparison.Ordinal) && !File.Exists(goldSrcStudioMdl))
			{
				throw new FileNotFoundException("GoldSrc StudioMDL not found.", goldSrcStudioMdl);
			}
			if (!string.IsNullOrWhiteSpace(source2StudioMdl) && !source2StudioMdl.Contains("$(", StringComparison.Ordinal) && !File.Exists(source2StudioMdl))
			{
				throw new FileNotFoundException("Source2 resourcecompiler not found.", source2StudioMdl);
			}

			if (!string.IsNullOrWhiteSpace(hlmv) && !hlmv.Contains("$(", StringComparison.Ordinal) && !File.Exists(hlmv))
			{
				throw new FileNotFoundException("HLMV not found.", hlmv);
			}

			if (!string.IsNullOrWhiteSpace(hammer) && !hammer.Contains("$(", StringComparison.Ordinal) && !File.Exists(hammer))
			{
				throw new FileNotFoundException("Hammer not found.", hammer);
			}
			if (!string.IsNullOrWhiteSpace(packerTool) && !packerTool.Contains("$(", StringComparison.Ordinal) && !File.Exists(packerTool))
			{
				throw new FileNotFoundException("Packer tool not found.", packerTool);
			}
			if (!string.IsNullOrWhiteSpace(vpkTool) && !vpkTool.Contains("$(", StringComparison.Ordinal) && !File.Exists(vpkTool))
			{
				throw new FileNotFoundException("VPK tool not found.", vpkTool);
			}
			if (!string.IsNullOrWhiteSpace(gmad) && !gmad.Contains("$(", StringComparison.Ordinal) && !File.Exists(gmad))
			{
				throw new FileNotFoundException("GMAD not found.", gmad);
			}

			preset.Name = name;
			preset.InstallDirectory = CollapseToolchainPathTemplate(installDirText, steamRoot, installDir: null, toolchainMacros);
			preset.GameDirectory = CollapseToolchainPathTemplate(gameDir, steamRoot, installDirFull, toolchainMacros);
			preset.StudioMdlPath = CollapseToolchainPathTemplate(studiomdl, steamRoot, installDirFull, toolchainMacros);
			preset.GoldSrcStudioMdlPath = CollapseToolchainPathTemplate(goldSrcStudioMdl, steamRoot, installDirFull, toolchainMacros);
			preset.Source2StudioMdlPath = CollapseToolchainPathTemplate(source2StudioMdl, steamRoot, installDirFull, toolchainMacros);
			preset.HlmvPath = CollapseToolchainPathTemplate(hlmv, steamRoot, installDirFull, toolchainMacros);
			preset.HammerPath = CollapseToolchainPathTemplate(hammer, steamRoot, installDirFull, toolchainMacros);
			preset.PackerToolPath = CollapseToolchainPathTemplate(packerTool, steamRoot, installDirFull, toolchainMacros);
			preset.VpkToolPath = CollapseToolchainPathTemplate(vpkTool, steamRoot, installDirFull, toolchainMacros);
			preset.GmadPath = CollapseToolchainPathTemplate(gmad, steamRoot, installDirFull, toolchainMacros);
			preset.GameEngine = engine;

			SaveSettings();
			UpdateToolchainPresetList();
			AppendLog($"Saved custom preset: {preset.Name}");
		}

		private void OnToolchainClearOverridesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var listBox = GetRequiredControl<ListBox>("ToolchainListBox");
				if (listBox.SelectedItem is ToolchainCustomPresetListItem customItem)
				{
					PopulateToolchainDetails(customItem);
					AppendLog("Reverted custom preset changes (reloaded from saved settings).");
					return;
				}

				if (listBox.SelectedItem is not ToolchainPresetListItem item)
				{
					throw new InvalidDataException("Select a game first.");
				}

			var removed = toolchainOverrides.RemoveAll(o => o.AppId == item.Preset.AppId);
			SaveSettings();
			PopulateToolchainDetails(item);

			AppendLog(removed > 0
				? $"Cleared overrides for: {item.Preset.AppId} — {item.Preset.Name}"
				: "No overrides were set for this game.");
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private async void OnBrowseToolchainSteamRootClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var path = await BrowseFolderAsync("Select Steam folder");
		if (!string.IsNullOrWhiteSpace(path))
		{
			GetRequiredControl<TextBox>("ToolchainSteamRootTextBox").Text = path;
		}
	}

			private static string? ResolveGameDirectory(string? gameDir, uint? steamAppId, string? steamRoot)
			{
				if (!string.IsNullOrWhiteSpace(gameDir))
				{
					return gameDir;
				}

				if (steamAppId is null)
				{
					return null;
				}

				var preset = ToolchainDiscovery.FindSteamPreset(steamAppId.Value, string.IsNullOrWhiteSpace(steamRoot) ? null : steamRoot);
				if (preset is null)
				{
					return null;
				}

				return ToolchainDiscovery.FindPreferredGameDirectory(preset.GameDirectory, preset.AppId) ?? preset.GameDirectory;
			}
}
