using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Stunstick.App.Progress;
using Stunstick.App.Toolchain;
using Stunstick.App.Workshop;

namespace Stunstick.Desktop;

// The Publish section of the Workshop tab.
public sealed partial class MainWindow
{
		private sealed class WorkshopPublishDraftListItem
		{
			public WorkshopPublishDraft Draft { get; }
			public bool IsDirty { get; }

		public WorkshopPublishDraftListItem(WorkshopPublishDraft draft, bool isDirty)
		{
			Draft = draft ?? throw new ArgumentNullException(nameof(draft));
			IsDirty = isDirty;
		}

		public override string ToString()
		{
			var name = !string.IsNullOrWhiteSpace(Draft.Name)
				? Draft.Name!.Trim()
				: !string.IsNullOrWhiteSpace(Draft.Title)
					? Draft.Title!.Trim()
					: Draft.PublishedFileId;

			name = string.IsNullOrWhiteSpace(name) ? "Draft" : name;
			var prefix = IsDirty ? "* " : string.Empty;
			var idText = string.IsNullOrWhiteSpace(Draft.PublishedFileId) || Draft.PublishedFileId == "0" ? string.Empty : $" ({Draft.PublishedFileId})";
			return prefix + name + idText;
		}
	}

	private sealed class WorkshopPublishedItemListItem
	{
		public WorkshopPublishedItem Item { get; }
		public string TitleWithId { get; }
		public string Details { get; }
		public bool HasDetails => Details.Length > 0;

		public WorkshopPublishedItemListItem(WorkshopPublishedItem item)
		{
			Item = item;
			var title = string.IsNullOrWhiteSpace(item.Title) ? "(untitled)" : item.Title.Trim();
			TitleWithId = $"{item.PublishedFileId}: {title}";
			var owner = string.IsNullOrWhiteSpace(item.OwnerName) ? item.OwnerSteamId?.ToString() : item.OwnerName;
			Details = string.Join(" · ", new[]
			{
				item.CreatedAtUtc is { } posted ? $"Posted {posted:yyyy-MM-dd}" : null,
				item.UpdatedAtUtc is { } updated ? $"Updated {updated:yyyy-MM-dd}" : null,
				item.Visibility == WorkshopPublishVisibility.FriendsOnly ? "Friends only" : item.Visibility?.ToString(),
				owner is null ? null : $"Owner {owner}"
			}.OfType<string>());
		}
	}

	private enum WorkshopPublishSearchField
	{
		All,
		Id,
		Title,
		Description,
		Owner
	}

	private void EnableWorkshopPublishDraftTracking()
	{
		GetRequiredControl<TextBox>("WorkshopPublishAppIdTextBox").TextChanged += (_, _) =>
		{
				UpdateWorkshopPublishGmodUiVisibility();
				UpdateWorkshopPublishTagPresetsUiVisibility();
				SyncWorkshopPublishGameSelectionFromAppIdText();
				OnWorkshopPublishDraftFieldChanged();
			};
		HookTextChanged("WorkshopPublishSteamCmdTextBox");
		HookTextChanged("WorkshopPublishSteamCmdUserTextBox");
		HookTextChanged("WorkshopPublishPublishedIdTextBox");
		HookTextChanged("WorkshopPublishContentTextBox");
		HookTextChanged("WorkshopPublishPreviewTextBox");
		HookTextChanged("WorkshopPublishTitleTextBox");
			HookTextChanged("WorkshopPublishDescriptionTextBox");
			HookTextChanged("WorkshopPublishChangeNoteTextBox");
			GetRequiredControl<TextBox>("WorkshopPublishTagsTextBox").TextChanged += (_, _) =>
			{
				SyncWorkshopPublishTagPresetCheckboxesFromText();
				OnWorkshopPublishDraftFieldChanged();
			};
			HookTextChanged("WorkshopPublishVdfTextBox");

		GetRequiredControl<ComboBox>("WorkshopPublishVisibilityComboBox").SelectionChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
		GetRequiredControl<ComboBox>("WorkshopPublishGmodTypeComboBox").SelectionChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
		GetRequiredControl<CheckBox>("WorkshopPublishStageCleanCheckBox").IsCheckedChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
		GetRequiredControl<CheckBox>("WorkshopPublishPackVpkCheckBox").IsCheckedChanged += (_, _) =>
		{
			UpdateWorkshopPublishVpkOptionsUiVisibility();
			OnWorkshopPublishDraftFieldChanged();
		};
		GetRequiredControl<ComboBox>("WorkshopPublishVpkVersionComboBox").SelectionChanged += (_, _) =>
		{
			UpdateWorkshopPublishVpkOptionsUiVisibility();
			OnWorkshopPublishDraftFieldChanged();
		};
		GetRequiredControl<CheckBox>("WorkshopPublishVpkMd5CheckBox").IsCheckedChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
		GetRequiredControl<CheckBox>("WorkshopPublishVpkMultiFileCheckBox").IsCheckedChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
	}

	private void HookTextChanged(string textBoxName)
	{
		GetRequiredControl<TextBox>(textBoxName).TextChanged += (_, _) => OnWorkshopPublishDraftFieldChanged();
	}

	private void OnWorkshopPublishDraftFieldChanged()
	{
		if (isWorkshopPublishDraftFormLoading)
		{
			return;
		}

		UpdateWorkshopPublishDraftStatus();
	}

	private WorkshopPublishDraft? GetSelectedWorkshopPublishDraft()
	{
		if (string.IsNullOrWhiteSpace(workshopPublishSelectedDraftId))
		{
			return null;
		}

		return workshopPublishDrafts.FirstOrDefault(d => d.Id == workshopPublishSelectedDraftId);
	}

	private void RefreshWorkshopPublishDraftsList()
	{
		var listBox = GetRequiredControl<ListBox>("WorkshopPublishDraftsListBox");

		var selectedDraft = GetSelectedWorkshopPublishDraft();
		var isDirty = selectedDraft is not null && IsWorkshopPublishFormDirtyComparedToDraft(selectedDraft);

		var items = workshopPublishDrafts
			.OrderByDescending(d => d.UpdatedAtUtc)
			.Select(d => new WorkshopPublishDraftListItem(d, isDirty: selectedDraft is not null && d.Id == selectedDraft.Id && isDirty))
			.ToArray();

		listBox.ItemsSource = items;

		if (selectedDraft is null)
		{
			listBox.SelectedItem = null;
			return;
		}

		listBox.SelectedItem = items.FirstOrDefault(i => i.Draft.Id == selectedDraft.Id);
	}

		private void UpdateWorkshopPublishDraftStatus()
		{
			var status = GetRequiredControl<TextBlock>("WorkshopPublishDraftStatusTextBlock");
			var selected = GetSelectedWorkshopPublishDraft();

			if (selected is null)
			{
				status.Text = "No draft selected.";
				RefreshWorkshopPublishDraftsList();
				UpdateWorkshopPublishPayloadPreview();
				return;
			}

		var dirty = IsWorkshopPublishFormDirtyComparedToDraft(selected);
		var name = !string.IsNullOrWhiteSpace(selected.Name) ? selected.Name!.Trim() : (!string.IsNullOrWhiteSpace(selected.Title) ? selected.Title!.Trim() : "Draft");

			status.Text = dirty ? $"Draft: {name} (unsaved changes)" : $"Draft: {name}";
			RefreshWorkshopPublishDraftsList();
			UpdateWorkshopPublishPayloadPreview();
		}

	private void UpdateWorkshopPublishPayloadPreview()
	{
		try
		{
			var previewTextBox = GetRequiredControl<TextBox>("WorkshopPublishPayloadPreviewTextBox");
			var noteTextBlock = GetRequiredControl<TextBlock>("WorkshopPublishPayloadPreviewNoteTextBlock");

			var rawContentPath = GetText("WorkshopPublishContentTextBox");
			if (string.IsNullOrWhiteSpace(rawContentPath))
			{
				previewTextBox.Text = string.Empty;
				noteTextBlock.Text = string.Empty;
				return;
			}

			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			var appId = 4000u;
			if (!string.IsNullOrWhiteSpace(appIdText) && (!uint.TryParse(appIdText.Trim(), out appId) || appId == 0))
			{
				previewTextBox.Text = string.Empty;
				noteTextBlock.Text = "Invalid AppID.";
				return;
			}

			var contentPath = Path.GetFullPath(rawContentPath);
			var inputIsFile = File.Exists(contentPath);
			var inputIsDirectory = !inputIsFile && Directory.Exists(contentPath);
			if (!inputIsFile && !inputIsDirectory)
			{
				previewTextBox.Text = contentPath;
				noteTextBlock.Text = "Content path not found.";
				return;
			}

			var isGmod = appId == 4000;
			var stageClean = GetChecked("WorkshopPublishStageCleanCheckBox");
			var packToVpk = GetChecked("WorkshopPublishPackVpkCheckBox");
			var vpkMultiFile = GetChecked("WorkshopPublishVpkMultiFileCheckBox");
			var vpkVersion = GetWorkshopPublishVpkVersionFromForm();
			var includeMd5 = GetWorkshopPublishVpkIncludeMd5SectionsFromForm();

			var title = GetText("WorkshopPublishTitleTextBox");
			var baseName = BuildWorkshopPayloadBaseName(title, contentPath);

			var steps = new List<string>();
			var notes = new List<string>();

			if (inputIsFile)
			{
				steps.Add("Single-file payload");
				steps.Add("Upload");

				var ext = Path.GetExtension(contentPath);
				if (isGmod && !string.Equals(ext, ".gma", StringComparison.OrdinalIgnoreCase))
				{
					notes.Add("Garry's Mod content must be a folder or a .gma file.");
				}
				else if (string.Equals(ext, ".vpk", StringComparison.OrdinalIgnoreCase) || string.Equals(ext, ".fpx", StringComparison.OrdinalIgnoreCase))
				{
					notes.Add("Multi-file VPK sets are auto-included when selecting a _dir.vpk/_fdr.fpx or numbered archive.");
				}
			}
			else
			{
				var looksLikeGmaPayload = LooksLikeGarrysModPayloadFolder(contentPath);
				var looksLikeVpkPayload = LooksLikeVpkPayloadFolder(contentPath);

				if (isGmod)
				{
					if (looksLikeGmaPayload)
					{
						steps.Add("Upload .gma payload folder");
					}
					else
					{
						if (stageClean)
						{
							steps.Add("Stage clean payload");
						}

						steps.Add($"Pack → {baseName}.gma");
						steps.Add("Upload");
						notes.Add("Garry's Mod folders are packed to .gma automatically.");
					}
				}
				else
				{
					if (looksLikeVpkPayload)
					{
						steps.Add("Upload VPK payload folder");
					}
					else if (packToVpk)
					{
						if (stageClean)
						{
							steps.Add("Stage clean payload");
						}

						var vpkName = vpkMultiFile ? $"{baseName}_dir.vpk (+ archives)" : $"{baseName}.vpk";
						var meta = $"v{vpkVersion}" + (includeMd5 ? " + MD5" : string.Empty);

						steps.Add($"Pack → {vpkName} ({meta})");
						steps.Add("Upload");
					}
					else
					{
						if (stageClean)
						{
							steps.Add("Stage clean payload");
						}

						steps.Add("Upload folder");
					}
				}
			}

			previewTextBox.Text = string.Join(" → ", steps);
			noteTextBlock.Text = notes.Count == 0 ? string.Empty : string.Join(" ", notes);
		}
		catch
		{
		}
	}

	private static bool LooksLikeGarrysModPayloadFolder(string folder)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
			{
				return false;
			}

			var hasTopDir = Directory.EnumerateDirectories(folder, "*", SearchOption.TopDirectoryOnly).Any();
			if (hasTopDir)
			{
				return false;
			}

			var files = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).ToArray();
			return files.Length == 1 && string.Equals(Path.GetExtension(files[0]), ".gma", StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static bool LooksLikeVpkPayloadFolder(string folder)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
			{
				return false;
			}

			var hasTopDir = Directory.EnumerateDirectories(folder, "*", SearchOption.TopDirectoryOnly).Any();
			if (hasTopDir)
			{
				return false;
			}

			var files = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).ToArray();
			if (files.Length == 0)
			{
				return false;
			}

			return files.All(file =>
			{
				var ext = Path.GetExtension(file);
				return string.Equals(ext, ".vpk", StringComparison.OrdinalIgnoreCase) ||
					string.Equals(ext, ".fpx", StringComparison.OrdinalIgnoreCase);
			});
		}
		catch
		{
			return false;
		}
	}

	private static string BuildWorkshopPayloadBaseName(string? title, string contentPath)
	{
		var input = !string.IsNullOrWhiteSpace(title)
			? title.Trim()
			: Path.GetFileName(Path.TrimEndingDirectorySeparator(contentPath.Trim()));

		var name = SanitizeFileName(input);
		if (string.IsNullOrWhiteSpace(name))
		{
			name = "addon";
		}

		return name.Length > 80 ? name[..80] : name;
	}

	private sealed record WorkshopPublishDraftSnapshot(
		string AppId,
		string SteamCmdPath,
		string SteamCmdUser,
		string PublishedFileId,
		int VisibilityIndex,
		string ContentFolder,
		bool StageCleanPayload,
		bool PackToVpkBeforeUpload,
		uint VpkVersion,
		bool VpkIncludeMd5Sections,
		bool VpkMultiFile,
		string PreviewFile,
		string Title,
		string Description,
		string ChangeNote,
		string Tags,
		string ContentType,
		string ContentTags,
		string VdfPath);

	private WorkshopPublishDraftSnapshot GetWorkshopPublishDraftSnapshotFromForm()
	{
		return new WorkshopPublishDraftSnapshot(
			AppId: GetText("WorkshopPublishAppIdTextBox"),
			SteamCmdPath: GetText("WorkshopPublishSteamCmdTextBox"),
			SteamCmdUser: GetText("WorkshopPublishSteamCmdUserTextBox"),
			PublishedFileId: GetText("WorkshopPublishPublishedIdTextBox"),
			VisibilityIndex: GetComboBoxIndex("WorkshopPublishVisibilityComboBox"),
			ContentFolder: GetText("WorkshopPublishContentTextBox"),
			StageCleanPayload: GetChecked("WorkshopPublishStageCleanCheckBox"),
			PackToVpkBeforeUpload: GetChecked("WorkshopPublishPackVpkCheckBox"),
			VpkVersion: GetWorkshopPublishVpkVersionFromForm(),
			VpkIncludeMd5Sections: GetWorkshopPublishVpkIncludeMd5SectionsFromForm(),
			VpkMultiFile: GetChecked("WorkshopPublishVpkMultiFileCheckBox"),
			PreviewFile: GetText("WorkshopPublishPreviewTextBox"),
			Title: GetText("WorkshopPublishTitleTextBox"),
			Description: GetRequiredControl<TextBox>("WorkshopPublishDescriptionTextBox").Text ?? string.Empty,
			ChangeNote: GetRequiredControl<TextBox>("WorkshopPublishChangeNoteTextBox").Text ?? string.Empty,
			Tags: GetText("WorkshopPublishTagsTextBox"),
			ContentType: GetComboBoxText("WorkshopPublishGmodTypeComboBox") ?? string.Empty,
			ContentTags: NormalizeTagList(GetWorkshopPublishGmodSelectedTags()),
			VdfPath: GetText("WorkshopPublishVdfTextBox"));
	}

	private static string Normalize(string? value)
	{
		return value?.Trim() ?? string.Empty;
	}

	private static string NormalizeTagList(IEnumerable<string>? tags)
	{
		if (tags is null)
		{
			return string.Empty;
		}

		return string.Join(
			",",
			tags
				.Select(t => t?.Trim())
				.Where(t => !string.IsNullOrWhiteSpace(t))
				.Select(t => t!.ToLowerInvariant())
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
	}

	private bool IsWorkshopPublishFormDirtyComparedToDraft(WorkshopPublishDraft draft)
	{
		var snapshot = GetWorkshopPublishDraftSnapshotFromForm();

		return Normalize(draft.AppId) != Normalize(snapshot.AppId) ||
			Normalize(draft.SteamCmdPath) != Normalize(snapshot.SteamCmdPath) ||
			Normalize(draft.SteamCmdUser) != Normalize(snapshot.SteamCmdUser) ||
			Normalize(draft.PublishedFileId) != Normalize(snapshot.PublishedFileId) ||
			draft.VisibilityIndex != snapshot.VisibilityIndex ||
			Normalize(draft.ContentFolder) != Normalize(snapshot.ContentFolder) ||
			draft.StageCleanPayload != snapshot.StageCleanPayload ||
			draft.PackToVpkBeforeUpload != snapshot.PackToVpkBeforeUpload ||
			draft.VpkVersion != snapshot.VpkVersion ||
			draft.VpkIncludeMd5Sections != snapshot.VpkIncludeMd5Sections ||
			draft.VpkMultiFile != snapshot.VpkMultiFile ||
			Normalize(draft.PreviewFile) != Normalize(snapshot.PreviewFile) ||
			Normalize(draft.Title) != Normalize(snapshot.Title) ||
			Normalize(draft.Description) != Normalize(snapshot.Description) ||
			Normalize(draft.ChangeNote) != Normalize(snapshot.ChangeNote) ||
			Normalize(draft.Tags) != Normalize(snapshot.Tags) ||
			Normalize(draft.ContentType) != Normalize(snapshot.ContentType) ||
			NormalizeTagList(draft.ContentTags) != Normalize(snapshot.ContentTags) ||
			Normalize(draft.VdfPath) != Normalize(snapshot.VdfPath);
	}

	private void UpdateWorkshopPublishGmodUiVisibility()
	{
		var show = IsWorkshopPublishGarrysMod();

		GetRequiredControl<TextBlock>("WorkshopPublishGmodTypeLabelTextBlock").IsVisible = show;
		GetRequiredControl<ComboBox>("WorkshopPublishGmodTypeComboBox").IsVisible = show;
		GetRequiredControl<TextBlock>("WorkshopPublishGmodTagsLabelTextBlock").IsVisible = show;
		GetRequiredControl<StackPanel>("WorkshopPublishGmodTagsPanel").IsVisible = show;
		GetRequiredControl<CheckBox>("WorkshopPublishPackVpkCheckBox").IsVisible = !show;
		UpdateWorkshopPublishVpkOptionsUiVisibility();

		if (!show)
		{
			GetRequiredControl<TextBlock>("WorkshopPublishGmodTagsStatusTextBlock").Text = string.Empty;
			return;
		}

		UpdateWorkshopPublishGmodTagsStatusText();
	}

	private void UpdateWorkshopPublishVpkOptionsUiVisibility()
	{
		var isGmod = IsWorkshopPublishGarrysMod();

		var packVpkCheckBox = GetRequiredControl<CheckBox>("WorkshopPublishPackVpkCheckBox");
		var optionsPanel = GetRequiredControl<StackPanel>("WorkshopPublishVpkOptionsPanel");
		optionsPanel.IsVisible = !isGmod && packVpkCheckBox.IsVisible && packVpkCheckBox.IsChecked == true;

		var md5CheckBox = GetRequiredControl<CheckBox>("WorkshopPublishVpkMd5CheckBox");
		var vpkVersion = GetWorkshopPublishVpkVersionFromForm();
		var isV2 = vpkVersion == 2;

		md5CheckBox.IsEnabled = isV2;
		if (!isV2)
		{
			md5CheckBox.IsChecked = false;
		}
	}

	private uint GetWorkshopPublishVpkVersionFromForm()
	{
		return GetComboBoxIndex("WorkshopPublishVpkVersionComboBox") switch
		{
			1 => 2u,
			_ => 1u
		};
	}

	private bool GetWorkshopPublishVpkIncludeMd5SectionsFromForm()
	{
		return GetWorkshopPublishVpkVersionFromForm() == 2 && GetChecked("WorkshopPublishVpkMd5CheckBox");
	}

	private void SetWorkshopPublishVpkVersionInForm(uint vpkVersion)
	{
		SetComboBoxIndex("WorkshopPublishVpkVersionComboBox", vpkVersion == 2 ? 1 : 0);
	}

	private bool IsWorkshopPublishGarrysMod()
	{
		var appIdText = GetText("WorkshopPublishAppIdTextBox");
		if (string.IsNullOrWhiteSpace(appIdText))
		{
			return true; // Default AppID watermark is 4000.
		}

		return uint.TryParse(appIdText.Trim(), out var appId) && appId == 4000;
	}

	private IReadOnlyList<CheckBox> GetWorkshopPublishGmodTagCheckBoxes()
	{
		var panel = GetRequiredControl<WrapPanel>("WorkshopPublishGmodTagsWrapPanel");
		return panel.Children.OfType<CheckBox>().ToArray();
	}

	private IReadOnlyList<string> GetWorkshopPublishGmodSelectedTags()
	{
		return GetWorkshopPublishGmodTagCheckBoxes()
			.Where(cb => cb.IsChecked == true)
			.Select(cb => cb.Tag?.ToString())
			.Where(tag => !string.IsNullOrWhiteSpace(tag))
			.Select(tag => tag!)
			.ToArray();
	}

	private void SetWorkshopPublishGmodSelectedTags(IEnumerable<string>? tags)
	{
		var selected = new HashSet<string>(tags ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

		isWorkshopPublishGmodTagEnforcingLimit = true;
		try
		{
			foreach (var checkbox in GetWorkshopPublishGmodTagCheckBoxes())
			{
				var tag = checkbox.Tag?.ToString() ?? string.Empty;
				checkbox.IsChecked = selected.Contains(tag);
			}
		}
		finally
		{
			isWorkshopPublishGmodTagEnforcingLimit = false;
		}

		UpdateWorkshopPublishGmodTagsStatusText();
	}

	private void UpdateWorkshopPublishGmodTagsStatusText()
	{
		var status = GetRequiredControl<TextBlock>("WorkshopPublishGmodTagsStatusTextBlock");
		var tags = GetWorkshopPublishGmodSelectedTags();

		status.Text = tags.Count switch
		{
			0 => "Selected: 0/2",
			_ => $"Selected: {tags.Count}/2 ({string.Join(", ", tags)})"
		};
	}

		private void OnWorkshopPublishGmodTagToggled(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
		if (isWorkshopPublishDraftFormLoading || isWorkshopPublishGmodTagEnforcingLimit)
		{
			return;
		}

		try
		{
			isWorkshopPublishGmodTagEnforcingLimit = true;

			var selectedTags = GetWorkshopPublishGmodSelectedTags();
			if (sender is CheckBox changed && changed.IsChecked == true && selectedTags.Count > 2)
			{
				changed.IsChecked = false;
				GetRequiredControl<TextBlock>("WorkshopPublishGmodTagsStatusTextBlock").Text = "Pick up to 2 tags.";
			}
		}
		finally
		{
			isWorkshopPublishGmodTagEnforcingLimit = false;
		}

			UpdateWorkshopPublishGmodTagsStatusText();
			OnWorkshopPublishDraftFieldChanged();
		}

		private void UpdateWorkshopPublishTagPresetsUiVisibility()
		{
			var panel = GetRequiredControl<StackPanel>("WorkshopPublishTagPresetsPanel");
			var label = GetRequiredControl<TextBlock>("WorkshopPublishTagPresetsLabelTextBlock");
			var wrap = GetRequiredControl<WrapPanel>("WorkshopPublishTagPresetsWrapPanel");

			uint appId = 4000;
			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			if (!string.IsNullOrWhiteSpace(appIdText) && (!uint.TryParse(appIdText.Trim(), out appId) || appId == 0))
			{
				panel.IsVisible = false;
				wrap.Children.Clear();
				workshopPublishTagPresetsForAppId = null;
				return;
			}

			if (appId == 4000 || !WorkshopPublishTagPresets.TryGetValue(appId, out var presets) || presets.Count == 0)
			{
				panel.IsVisible = false;
				wrap.Children.Clear();
				workshopPublishTagPresetsForAppId = null;
				return;
			}

			panel.IsVisible = true;
			label.Text = $"Tag presets (AppID {appId})";

			if (workshopPublishTagPresetsForAppId != appId)
			{
				wrap.Children.Clear();
				foreach (var preset in presets.Distinct(StringComparer.OrdinalIgnoreCase))
				{
					var tag = preset.Trim();
					if (string.IsNullOrWhiteSpace(tag))
					{
						continue;
					}

					var checkBox = new CheckBox
					{
						Content = tag,
						Tag = tag,
						Margin = new Thickness(0, 0, 12, 6)
					};

					checkBox.IsCheckedChanged += OnWorkshopPublishTagPresetToggled;
					wrap.Children.Add(checkBox);
				}

				workshopPublishTagPresetsForAppId = appId;
			}

			SyncWorkshopPublishTagPresetCheckboxesFromText();
		}

		private void OnWorkshopPublishTagPresetToggled(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			if (isWorkshopPublishDraftFormLoading || isWorkshopPublishTagPresetsSyncing)
			{
				return;
			}

			try
			{
				isWorkshopPublishTagPresetsSyncing = true;

				uint appId = 4000;
				var appIdText = GetText("WorkshopPublishAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(appIdText) && (!uint.TryParse(appIdText.Trim(), out appId) || appId == 0))
				{
					return;
				}

				if (appId == 4000 || !WorkshopPublishTagPresets.TryGetValue(appId, out var presets) || presets.Count == 0)
				{
					return;
				}

				var presetSet = new HashSet<string>(presets.Select(t => t.Trim()).Where(t => !string.IsNullOrWhiteSpace(t)), StringComparer.OrdinalIgnoreCase);
				var existingTags = ParseCsvTags(GetText("WorkshopPublishTagsTextBox"));
				var merged = existingTags.Where(t => !presetSet.Contains(t)).ToList();

				var wrap = GetRequiredControl<WrapPanel>("WorkshopPublishTagPresetsWrapPanel");
				foreach (var checkbox in wrap.Children.OfType<CheckBox>())
				{
					if (checkbox.IsChecked == true && checkbox.Tag is string tag && !string.IsNullOrWhiteSpace(tag))
					{
						merged.Add(tag.Trim());
					}
				}

				var combined = merged
					.Distinct(StringComparer.OrdinalIgnoreCase)
					.ToArray();

				GetRequiredControl<TextBox>("WorkshopPublishTagsTextBox").Text = combined.Length == 0 ? string.Empty : string.Join(",", combined);
			}
			finally
			{
				isWorkshopPublishTagPresetsSyncing = false;
			}
		}

		private void SyncWorkshopPublishTagPresetCheckboxesFromText()
		{
			if (isWorkshopPublishDraftFormLoading || isWorkshopPublishTagPresetsSyncing)
			{
				return;
			}

			var panel = GetRequiredControl<StackPanel>("WorkshopPublishTagPresetsPanel");
			if (!panel.IsVisible)
			{
				return;
			}

			try
			{
				isWorkshopPublishTagPresetsSyncing = true;

				var set = new HashSet<string>(ParseCsvTags(GetText("WorkshopPublishTagsTextBox")), StringComparer.OrdinalIgnoreCase);
				var wrap = GetRequiredControl<WrapPanel>("WorkshopPublishTagPresetsWrapPanel");
				foreach (var checkbox in wrap.Children.OfType<CheckBox>())
				{
					var tag = checkbox.Tag?.ToString() ?? string.Empty;
					if (string.IsNullOrWhiteSpace(tag))
					{
						continue;
					}

					checkbox.IsChecked = set.Contains(tag.Trim());
				}
			}
			finally
			{
				isWorkshopPublishTagPresetsSyncing = false;
			}
		}

			private static IReadOnlyList<string> ParseCsvTags(string? value)
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					return Array.Empty<string>();
				}

				return value
					.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
					.Where(t => !string.IsNullOrWhiteSpace(t))
					.ToArray();
			}

		private void OnWorkshopPublishGameSelectionChanged(object? sender, SelectionChangedEventArgs e)
		{
			if (isWorkshopPublishDraftFormLoading || isWorkshopPublishGamePresetSyncing)
			{
				return;
			}

			try
			{
				isWorkshopPublishGamePresetSyncing = true;

				var combo = GetRequiredControl<ComboBox>("WorkshopPublishGameComboBox");
				if (combo.SelectedItem is not ToolchainPresetListItem item)
				{
					workshopPublishSelectedAppId = null;
					return;
				}

				workshopPublishSelectedAppId = item.Preset.AppId;
				GetRequiredControl<TextBox>("WorkshopPublishAppIdTextBox").Text = item.Preset.AppId.ToString();
			}
			finally
			{
				isWorkshopPublishGamePresetSyncing = false;
			}
		}

		private void UpdateWorkshopPublishGamePresetList()
		{
			var combo = GetRequiredControl<ComboBox>("WorkshopPublishGameComboBox");
			combo.ItemsSource = toolchainAllPresets;

			uint? desiredAppId = workshopPublishSelectedAppId;
			if (desiredAppId is null)
			{
				var appIdText = GetText("WorkshopPublishAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(appIdText) && uint.TryParse(appIdText.Trim(), out var parsed) && parsed != 0)
				{
					desiredAppId = parsed;
				}
			}

			if (desiredAppId is null)
			{
				combo.SelectedItem = null;
				return;
			}

			var match = toolchainAllPresets.FirstOrDefault(p => p.Preset.AppId == desiredAppId.Value);
			combo.SelectedItem = match;
		}

		private void SyncWorkshopPublishGameSelectionFromAppIdText()
		{
			if (isWorkshopPublishDraftFormLoading || isWorkshopPublishGamePresetSyncing)
			{
				return;
			}

			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			if (string.IsNullOrWhiteSpace(appIdText))
			{
				workshopPublishSelectedAppId = null;
				return;
			}

			if (!uint.TryParse(appIdText.Trim(), out var parsed) || parsed == 0)
			{
				return;
			}

			workshopPublishSelectedAppId = parsed;

			if (toolchainAllPresets.Count == 0)
			{
				return;
			}

			try
			{
				isWorkshopPublishGamePresetSyncing = true;
				var combo = GetRequiredControl<ComboBox>("WorkshopPublishGameComboBox");
				var match = toolchainAllPresets.FirstOrDefault(p => p.Preset.AppId == parsed);
				combo.SelectedItem = match;
			}
			finally
			{
				isWorkshopPublishGamePresetSyncing = false;
			}
		}

		private uint? GetWorkshopPublishSelectedGameAppId()
		{
			var combo = GetRequiredControl<ComboBox>("WorkshopPublishGameComboBox");
			if (combo.SelectedItem is ToolchainPresetListItem item)
			{
				return item.Preset.AppId;
			}

			if (workshopPublishSelectedAppId is not null)
			{
				return workshopPublishSelectedAppId.Value;
			}

			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			return !string.IsNullOrWhiteSpace(appIdText) && uint.TryParse(appIdText.Trim(), out var parsed) && parsed != 0 ? parsed : null;
		}

	private void OnWorkshopPublishDraftSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (sender is not ListBox listBox)
		{
			return;
		}

		if (listBox.SelectedItem is not WorkshopPublishDraftListItem item)
		{
			workshopPublishSelectedDraftId = null;
			UpdateWorkshopPublishDraftStatus();
			SaveSettings();
			return;
		}

		workshopPublishSelectedDraftId = item.Draft.Id;
		LoadWorkshopPublishDraftIntoForm(item.Draft);
		UpdateWorkshopPublishDraftStatus();
		SaveSettings();
	}

	private void OnWorkshopPublishDraftNewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var draft = CreateWorkshopPublishDraftFromForm();
			draft.Name ??= !string.IsNullOrWhiteSpace(draft.Title) ? draft.Title : $"Draft {workshopPublishDrafts.Count + 1}";

			workshopPublishDrafts.Add(draft);
			workshopPublishSelectedDraftId = draft.Id;

			RefreshWorkshopPublishDraftsList();
			UpdateWorkshopPublishDraftStatus();
			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnWorkshopPublishDraftSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var existing = GetSelectedWorkshopPublishDraft();
			if (existing is null)
			{
				AppendLog("Workshop: select a draft first.");
				return;
			}

			var updated = CreateWorkshopPublishDraftFromForm(existing.Id, existing.CreatedAtUtc);
			updated.Name = existing.Name;

			var index = workshopPublishDrafts.FindIndex(d => d.Id == existing.Id);
			if (index >= 0)
			{
				workshopPublishDrafts[index] = updated;
			}

			workshopPublishSelectedDraftId = updated.Id;
			RefreshWorkshopPublishDraftsList();
			UpdateWorkshopPublishDraftStatus();
			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnWorkshopPublishDraftRevertClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var existing = GetSelectedWorkshopPublishDraft();
			if (existing is null)
			{
				AppendLog("Workshop: select a draft first.");
				return;
			}

			LoadWorkshopPublishDraftIntoForm(existing);
			UpdateWorkshopPublishDraftStatus();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnWorkshopPublishDraftDeleteClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var existing = GetSelectedWorkshopPublishDraft();
			if (existing is null)
			{
				AppendLog("Workshop: select a draft first.");
				return;
			}

			workshopPublishDrafts.RemoveAll(d => d.Id == existing.Id);
			workshopPublishSelectedDraftId = null;
			RefreshWorkshopPublishDraftsList();
			UpdateWorkshopPublishDraftStatus();
			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private WorkshopPublishDraft CreateWorkshopPublishDraftFromForm(string? draftId = null, DateTimeOffset? createdAtUtc = null)
	{
		var now = DateTimeOffset.UtcNow;
		return new WorkshopPublishDraft
		{
			Id = draftId ?? Guid.NewGuid().ToString("N"),
			CreatedAtUtc = createdAtUtc ?? now,
			UpdatedAtUtc = now,

			AppId = GetText("WorkshopPublishAppIdTextBox"),
			SteamCmdPath = GetText("WorkshopPublishSteamCmdTextBox"),
			SteamCmdUser = GetText("WorkshopPublishSteamCmdUserTextBox"),
			PublishedFileId = GetText("WorkshopPublishPublishedIdTextBox"),
			VisibilityIndex = GetComboBoxIndex("WorkshopPublishVisibilityComboBox"),
			ContentFolder = GetText("WorkshopPublishContentTextBox"),
			StageCleanPayload = GetChecked("WorkshopPublishStageCleanCheckBox"),
			PackToVpkBeforeUpload = GetChecked("WorkshopPublishPackVpkCheckBox"),
			VpkVersion = GetWorkshopPublishVpkVersionFromForm(),
			VpkIncludeMd5Sections = GetWorkshopPublishVpkIncludeMd5SectionsFromForm(),
			VpkMultiFile = GetChecked("WorkshopPublishVpkMultiFileCheckBox"),
			PreviewFile = GetText("WorkshopPublishPreviewTextBox"),
			Title = GetText("WorkshopPublishTitleTextBox"),
			Description = GetRequiredControl<TextBox>("WorkshopPublishDescriptionTextBox").Text ?? string.Empty,
			ChangeNote = GetRequiredControl<TextBox>("WorkshopPublishChangeNoteTextBox").Text ?? string.Empty,
			Tags = GetText("WorkshopPublishTagsTextBox"),
			ContentType = GetComboBoxText("WorkshopPublishGmodTypeComboBox"),
			ContentTags = GetWorkshopPublishGmodSelectedTags().ToList(),
			VdfPath = GetText("WorkshopPublishVdfTextBox")
		};
	}

	private void LoadWorkshopPublishDraftIntoForm(WorkshopPublishDraft draft)
	{
		if (draft is null)
		{
			return;
		}

		try
		{
			isWorkshopPublishDraftFormLoading = true;

			GetRequiredControl<TextBox>("WorkshopPublishAppIdTextBox").Text = draft.AppId ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishSteamCmdTextBox").Text = draft.SteamCmdPath ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishSteamCmdUserTextBox").Text = draft.SteamCmdUser ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishPublishedIdTextBox").Text = draft.PublishedFileId ?? string.Empty;
			SetComboBoxIndex("WorkshopPublishVisibilityComboBox", draft.VisibilityIndex);
			GetRequiredControl<TextBox>("WorkshopPublishContentTextBox").Text = draft.ContentFolder ?? string.Empty;
			SetChecked("WorkshopPublishStageCleanCheckBox", draft.StageCleanPayload);
			SetChecked("WorkshopPublishPackVpkCheckBox", draft.PackToVpkBeforeUpload);
			SetWorkshopPublishVpkVersionInForm(draft.VpkVersion);
			SetChecked("WorkshopPublishVpkMd5CheckBox", draft.VpkIncludeMd5Sections);
			SetChecked("WorkshopPublishVpkMultiFileCheckBox", draft.VpkMultiFile);
			GetRequiredControl<TextBox>("WorkshopPublishPreviewTextBox").Text = draft.PreviewFile ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishTitleTextBox").Text = draft.Title ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishDescriptionTextBox").Text = draft.Description ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishChangeNoteTextBox").Text = draft.ChangeNote ?? string.Empty;
			GetRequiredControl<TextBox>("WorkshopPublishTagsTextBox").Text = draft.Tags ?? string.Empty;
			SetComboBoxSelectionByText("WorkshopPublishGmodTypeComboBox", draft.ContentType, defaultIndex: 0);
			SetWorkshopPublishGmodSelectedTags(draft.ContentTags);
			GetRequiredControl<TextBox>("WorkshopPublishVdfTextBox").Text = draft.VdfPath ?? string.Empty;
		}
			finally
			{
				isWorkshopPublishDraftFormLoading = false;
			}

			UpdateWorkshopPublishTagPresetsUiVisibility();
			UpdateWorkshopPublishVpkOptionsUiVisibility();
		}

	private async void OnWorkshopPublishClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync((progress, cancellationToken) => RunWorkshopPublishAsync(useSteamworks: false, progress, cancellationToken));
	}

	private async void OnWorkshopPublishViaSteamworksClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync((progress, cancellationToken) => RunWorkshopPublishAsync(useSteamworks: true, progress, cancellationToken));
	}

	private async Task RunWorkshopPublishAsync(bool useSteamworks, IProgress<StunstickProgress> progress, CancellationToken cancellationToken)
	{
		progress.Report(new StunstickProgress("Workshop Publish", 0, 0, Message: "Starting..."));

		var appIdText = GetText("WorkshopPublishAppIdTextBox");
		if (string.IsNullOrWhiteSpace(appIdText) || !uint.TryParse(appIdText, out var appId) || appId == 0)
		{
			throw new InvalidDataException("AppID must be a positive integer.");
		}

		var steamCmdUser = GetText("WorkshopPublishSteamCmdUserTextBox");
		if (!useSteamworks)
		{
			RequireNonEmpty(steamCmdUser, "Steam user");
		}
		else if (string.IsNullOrWhiteSpace(steamCmdUser))
		{
			steamCmdUser = null;
		}

		var publishedIdText = GetText("WorkshopPublishPublishedIdTextBox");
		ulong publishedFileId = 0;
		if (!string.IsNullOrWhiteSpace(publishedIdText) && !ulong.TryParse(publishedIdText, out publishedFileId))
		{
			throw new InvalidDataException("Published ID must be a positive integer (or blank for new).");
		}

		var visibility = GetComboBoxIndex("WorkshopPublishVisibilityComboBox") switch
		{
			0 => WorkshopPublishVisibility.Public,
			1 => WorkshopPublishVisibility.FriendsOnly,
			2 => WorkshopPublishVisibility.Private,
			3 => WorkshopPublishVisibility.Unlisted,
			_ => WorkshopPublishVisibility.Public
		};

		var contentFolder = GetText("WorkshopPublishContentTextBox");
		RequireFileOrDirectoryExists(contentFolder, "Content");

		var previewFile = GetText("WorkshopPublishPreviewTextBox");
		RequireFileExists(previewFile, "Preview file");

		var title = GetText("WorkshopPublishTitleTextBox");
		RequireNonEmpty(title, "Title");

		var description = GetText("WorkshopPublishDescriptionTextBox");
		RequireNonEmpty(description, "Description");

		var changeNote = GetText("WorkshopPublishChangeNoteTextBox");
		RequireNonEmpty(changeNote, "Change note");

		IReadOnlyList<string>? tags = null;
		var tagsText = GetText("WorkshopPublishTagsTextBox");
		if (!string.IsNullOrWhiteSpace(tagsText))
		{
			tags = tagsText
				.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
				.Where(tag => !string.IsNullOrWhiteSpace(tag))
				.ToArray();
		}

		string? contentType = null;
		IReadOnlyList<string>? contentTags = null;
		if (appId == 4000)
		{
			contentType = GetComboBoxText("WorkshopPublishGmodTypeComboBox");

			var selected = GetWorkshopPublishGmodSelectedTags();
			contentTags = selected.Count == 0 ? null : selected;

			if ((tags is null || tags.Count == 0) && !string.IsNullOrWhiteSpace(contentType))
			{
				var derived = new List<string>(capacity: 3) { contentType! };
				if (contentTags is not null)
				{
					derived.AddRange(contentTags);
				}

				tags = derived
					.Distinct(StringComparer.OrdinalIgnoreCase)
					.ToArray();
			}
		}

		var steamCmdPath = GetText("WorkshopPublishSteamCmdTextBox");
		if (string.IsNullOrWhiteSpace(steamCmdPath))
		{
			steamCmdPath = null;
		}

		var vdfPath = GetText("WorkshopPublishVdfTextBox");
		if (string.IsNullOrWhiteSpace(vdfPath))
		{
			vdfPath = null;
		}

		var result = await app.PublishWorkshopItemAsync(
			new WorkshopPublishRequest(
				AppId: appId,
				ContentFolder: contentFolder,
				PreviewFile: previewFile,
				Title: title,
				Description: description,
				ChangeNote: changeNote,
				PublishedFileId: publishedFileId,
				Visibility: visibility,
				VdfPath: vdfPath,
				SteamCmdPath: steamCmdPath,
				SteamCmdUsername: steamCmdUser,
				Tags: tags,
				ContentType: contentType,
				ContentTags: contentTags,
				Progress: progress,
				Output: new Progress<string>(AppendLog),
				SteamCmdPromptAsync: PromptSteamCmdAsync,
				UseSteamworks: useSteamworks,
				PackToVpkBeforeUpload: GetChecked("WorkshopPublishPackVpkCheckBox"),
				StageCleanPayload: GetChecked("WorkshopPublishStageCleanCheckBox"),
				VpkVersion: GetWorkshopPublishVpkVersionFromForm(),
				VpkIncludeMd5Sections: GetWorkshopPublishVpkIncludeMd5SectionsFromForm(),
				VpkMultiFile: GetChecked("WorkshopPublishVpkMultiFileCheckBox")),
			cancellationToken);

		lastWorkshopPublishPublishedFileId = result.PublishedFileId;
		GetRequiredControl<TextBox>("WorkshopPublishPublishedIdTextBox").Text = result.PublishedFileId.ToString();

		var methodText = useSteamworks ? "Steamworks" : "SteamCMD";
		AppendLog($"Workshop: published {result.PublishedFileId} (AppID {result.AppId}) via {methodText}");
		if (!string.IsNullOrWhiteSpace(result.VdfPath))
		{
			AppendLog($"Workshop: VDF {result.VdfPath}");
		}

		if (GetChecked("WorkshopPublishOpenPageCheckBox") && result.PublishedFileId != 0)
		{
			TryOpenUri($"https://steamcommunity.com/sharedfiles/filedetails/?id={result.PublishedFileId}");
		}
	}

	private async void OnWorkshopPublishDeleteViaSteamworksClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			if (string.IsNullOrWhiteSpace(appIdText) || !uint.TryParse(appIdText, out var appId) || appId == 0)
			{
				AppendLog("Workshop: AppID must be a positive integer.");
				return;
			}

			ulong publishedFileId = 0;
			var text = GetText("WorkshopPublishPublishedIdTextBox");
			if (!string.IsNullOrWhiteSpace(text) && ulong.TryParse(text, out var parsed) && parsed != 0)
			{
				publishedFileId = parsed;
			}
			else if (lastWorkshopPublishPublishedFileId is ulong lastId && lastId != 0)
			{
				publishedFileId = lastId;
			}

			if (publishedFileId == 0)
			{
				AppendLog("Workshop: enter/publish an item ID first.");
				return;
			}

			var confirm = new ConfirmWindow($"Delete PublishedFileId {publishedFileId}? This cannot be undone.");
			var ok = await confirm.ShowDialog<bool>(this);
			if (!ok)
			{
				return;
			}

			await RunOperationAsync(async (progress, cancellationToken) =>
			{
				await app.DeleteWorkshopItemAsync(
					new WorkshopDeleteRequest(
						AppId: appId,
						PublishedFileId: publishedFileId,
						Progress: progress,
						Output: new Progress<string>(AppendLog)),
					cancellationToken);

				AppendLog($"Workshop: deleted {publishedFileId} (AppID {appId}) via Steamworks");
			});
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private async void OnWorkshopPublishRefreshMyItemsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			uint appId = 4000;
			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			if (!string.IsNullOrWhiteSpace(appIdText) && (!uint.TryParse(appIdText, out appId) || appId == 0))
			{
				throw new InvalidDataException("AppID must be a positive integer.");
			}

			var result = await app.ListWorkshopPublishedItemsAsync(
				new WorkshopListRequest(
					AppId: appId,
					Page: 1,
					Progress: progress,
					Output: new Progress<string>(AppendLog)),
				cancellationToken);

			workshopPublishMyItems.Clear();
			workshopPublishMyItems.AddRange(result.Items.Select(item => new WorkshopPublishedItemListItem(item)));

			RefreshWorkshopPublishMyItemsList();
			AppendLog($"Workshop: listed {result.Items.Count} published item(s) (AppID {appId}) via Steamworks");
		});
	}

	private async void OnWorkshopPublishQuotaClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RunOperationAsync(async (progress, cancellationToken) =>
		{
			uint appId = 4000;
			var appIdText = GetText("WorkshopPublishAppIdTextBox");
			if (!string.IsNullOrWhiteSpace(appIdText) && (!uint.TryParse(appIdText, out appId) || appId == 0))
			{
				throw new InvalidDataException("AppID must be a positive integer.");
			}

			var result = await app.GetWorkshopQuotaAsync(
				new WorkshopQuotaRequest(
					AppId: appId,
					Progress: progress,
					Output: new Progress<string>(AppendLog)),
				cancellationToken);

			var quotaText = GetRequiredControl<TextBlock>("WorkshopPublishQuotaTextBlock");
			quotaText.Text = $"Quota: {FormatBytes(ClampToInt64(result.UsedBytes))} used of {FormatBytes(ClampToInt64(result.TotalBytes))} (available {FormatBytes(ClampToInt64(result.AvailableBytes))})";

			AppendLog($"Workshop: quota read for AppID {appId} via Steamworks");
		});
	}

	private void OnWorkshopPublishMyItemsSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		try
		{
			var list = GetRequiredControl<ListBox>("WorkshopPublishMyItemsListBox");
			if (list.SelectedItem is not WorkshopPublishedItemListItem item)
			{
				return;
			}

			GetRequiredControl<TextBox>("WorkshopPublishPublishedIdTextBox").Text = item.Item.PublishedFileId.ToString();
			lastWorkshopPublishPublishedFileId = item.Item.PublishedFileId;
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

		private void RefreshWorkshopPublishMyItemsList()
		{
			var list = GetRequiredControl<ListBox>("WorkshopPublishMyItemsListBox");
			var query = GetRequiredControl<TextBox>("WorkshopPublishMyItemsFilterTextBox").Text?.Trim();
			if (string.IsNullOrWhiteSpace(query))
			{
				list.ItemsSource = workshopPublishMyItems.ToArray();
				return;
			}

			var field = (WorkshopPublishSearchField)GetComboBoxIndex("WorkshopPublishMyItemsFilterFieldComboBox");
			list.ItemsSource = workshopPublishMyItems
				.Where(item => WorkshopPublishedItemMatchesFilter(item.Item, query, field))
				.ToArray();
		}

		private void OnWorkshopPublishMyItemsFilterChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				RefreshWorkshopPublishMyItemsList();
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private static bool WorkshopPublishedItemMatchesFilter(
			WorkshopPublishedItem item, string query, WorkshopPublishSearchField field)
		{
			bool Contains(string? value) => value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
			bool MatchesOwner() => Contains(item.OwnerName) || Contains(item.OwnerSteamId?.ToString());
			return field switch
			{
				WorkshopPublishSearchField.Id => Contains(item.PublishedFileId.ToString()),
				WorkshopPublishSearchField.Title => Contains(item.Title),
				WorkshopPublishSearchField.Description => Contains(item.Description),
				WorkshopPublishSearchField.Owner => MatchesOwner(),
				_ => Contains(item.PublishedFileId.ToString()) || Contains(item.Title) ||
					Contains(item.Description) || MatchesOwner() || item.Tags.Any(Contains)
			};
		}

		private void OnWorkshopPublishUseInDownloadClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var list = GetRequiredControl<ListBox>("WorkshopPublishMyItemsListBox");
				ulong publishedFileId = 0;

				if (list.SelectedItem is WorkshopPublishedItemListItem item)
				{
					publishedFileId = item.Item.PublishedFileId;
				}
				else if (lastWorkshopPublishPublishedFileId is ulong lastId && lastId != 0)
				{
					publishedFileId = lastId;
				}

				if (publishedFileId == 0)
				{
					AppendLog("Workshop: select a published item first.");
					return;
				}

				GetRequiredControl<TextBox>("WorkshopDownloadIdTextBox").Text = publishedFileId.ToString();

				var appIdText = GetText("WorkshopPublishAppIdTextBox");
				if (!string.IsNullOrWhiteSpace(appIdText))
				{
					GetRequiredControl<TextBox>("WorkshopDownloadAppIdTextBox").Text = appIdText;
				}

				SelectMainTab("WorkshopTabItem");
				GetRequiredControl<TabControl>("WorkshopTabControl").SelectedIndex = 0;
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnWorkshopPublishOpenPageClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
			ulong publishedFileId = 0;
			var text = GetText("WorkshopPublishPublishedIdTextBox");
			if (!string.IsNullOrWhiteSpace(text) && ulong.TryParse(text, out var parsed) && parsed != 0)
			{
				publishedFileId = parsed;
			}
			else if (lastWorkshopPublishPublishedFileId is ulong lastId && lastId != 0)
			{
				publishedFileId = lastId;
			}

			if (publishedFileId == 0)
			{
				AppendLog("Workshop: enter/publish an item ID first.");
				return;
			}

			TryOpenUri($"https://steamcommunity.com/sharedfiles/filedetails/?id={publishedFileId}");
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

		private void OnWorkshopPublishRefreshGamesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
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

				AppendLog($"Found {presets.Count} Steam app(s).");
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private async void OnBrowseWorkshopPublishSteamCmdClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync("Select SteamCMD");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopPublishSteamCmdTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopPublishContentClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseFolderAsync("Select content folder");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopPublishContentTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopPublishPreviewClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseOpenFileAsync(
				"Select preview image",
				fileTypes: new[]
				{
					new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.gif" } },
					new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
				});
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopPublishPreviewTextBox").Text = path;
			}
		}

		private async void OnBrowseWorkshopPublishVdfClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var path = await BrowseSaveFileAsync(
				"Select output VDF",
				fileTypes: new[]
				{
					new FilePickerFileType("VDF") { Patterns = new[] { "*.vdf" } },
					new FilePickerFileType("All files") { Patterns = new[] { "*.*" } }
				},
				defaultExtension: "vdf",
				suggestedFileName: "workshopitem.vdf");
			if (!string.IsNullOrWhiteSpace(path))
			{
				GetRequiredControl<TextBox>("WorkshopPublishVdfTextBox").Text = path;
			}
		}
}
