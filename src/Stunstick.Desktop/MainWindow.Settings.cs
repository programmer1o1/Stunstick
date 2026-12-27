using Avalonia.Controls;
using Avalonia.Input;
using System.Diagnostics;

namespace Stunstick.Desktop;

// Saved settings and the Options tab.
public sealed partial class MainWindow
{
	private void LoadSettings()
	{
		isLoadingSettings = true;
		try
		{
			var settingsPath = GetSettingsPath();
			if (!File.Exists(settingsPath))
			{
				UpdateUnpackSavedSearchesComboBox();
				return;
			}

			var json = File.ReadAllText(settingsPath);
			var settings = System.Text.Json.JsonSerializer.Deserialize<DesktopSettings>(json, new System.Text.Json.JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true,
				TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
			});

			if (settings is null)
			{
				return;
			}

			if (settings.WindowWidth is > 0)
			{
				Width = settings.WindowWidth.Value;
			}

			if (settings.WindowHeight is > 0)
			{
				Height = settings.WindowHeight.Value;
			}

			SetText("OptionsWorkFolderTextBox", settings.WorkFolder);

			enableGlobalDropRouting = settings.EnableGlobalDropRouting;
			dropMdlActionIndex = settings.DropMdlActionIndex;
			dropPackageActionIndex = settings.DropPackageActionIndex;
			dropFolderActionIndex = settings.DropFolderActionIndex;
			dropQcActionIndex = settings.DropQcActionIndex;
			SetText("ToolchainGoldSrcStudioMdlTextBox", settings.ToolchainGoldSrcStudioMdlPath);
			SetText("ToolchainSource2StudioMdlTextBox", settings.ToolchainSource2StudioMdlPath);
			if (dropMdlActionIndex < 0 || dropMdlActionIndex > 2)
			{
				dropMdlActionIndex = 0;
			}
			if (dropPackageActionIndex < 0 || dropPackageActionIndex > 2)
			{
				dropPackageActionIndex = 0;
			}
			if (dropFolderActionIndex < 0 || dropFolderActionIndex > 1)
			{
				dropFolderActionIndex = 0;
			}
			if (dropQcActionIndex < 0 || dropQcActionIndex > 2)
			{
				dropQcActionIndex = 0;
			}

			DragDrop.SetAllowDrop(this, enableGlobalDropRouting);
			SetChecked("OptionsGlobalDropRoutingCheckBox", enableGlobalDropRouting);
			SetComboBoxIndex("OptionsMdlDropActionComboBox", dropMdlActionIndex);
			SetComboBoxIndex("OptionsPackageDropActionComboBox", dropPackageActionIndex);
			SetComboBoxIndex("OptionsFolderDropActionComboBox", dropFolderActionIndex);
			SetComboBoxIndex("OptionsQcDropActionComboBox", dropQcActionIndex);
			SetChecked("OptionsAssocVpkCheckBox", settings.FileAssocVpk);
			SetChecked("OptionsAssocGmaCheckBox", settings.FileAssocGma);
			SetChecked("OptionsAssocFpxCheckBox", settings.FileAssocFpx);
			SetChecked("OptionsAssocMdlCheckBox", settings.FileAssocMdl);
			SetChecked("OptionsAssocQcCheckBox", settings.FileAssocQc);

			SetText("InspectPathTextBox", settings.InspectPath);
			SetChecked("InspectSha256CheckBox", settings.InspectComputeSha256);
			SetComboBoxIndex("InspectMdlVersionComboBox", settings.InspectMdlVersionIndex);

			SetText("UnpackInputTextBox", settings.UnpackInput);
			SetText("UnpackOutputTextBox", settings.UnpackOutput);
			SetChecked("UnpackVerifyCrcCheckBox", settings.UnpackVerifyCrc32);
			SetChecked("UnpackVerifyMd5CheckBox", settings.UnpackVerifyMd5);
			SetChecked("UnpackFolderPerPackageCheckBox", settings.UnpackFolderPerPackage);
			SetChecked("UnpackKeepFullPathCheckBox", settings.UnpackKeepFullPath);
			SetChecked("UnpackWriteLogFileCheckBox", settings.UnpackWriteLogFile);
			SetChecked("UnpackOpenOutputCheckBox", settings.UnpackOpenOutput);
			SetChecked("UnpackShowSizesInBytesCheckBox", settings.UnpackShowSizesInBytes);
				unpackSavedSearches.Clear();
				if (settings.UnpackSavedSearches is not null)
				{
					unpackSavedSearches.AddRange(settings.UnpackSavedSearches
						.Where(s => !string.IsNullOrWhiteSpace(s))
						.Distinct(StringComparer.OrdinalIgnoreCase));
				}
				UpdateUnpackSavedSearchesComboBox();

				SetText("PackInputTextBox", settings.PackInput);
				SetText("PackOutputTextBox", settings.PackOutput);
				SetComboBoxIndex("PackInputModeComboBox", settings.PackInputModeIndex);
				SetComboBoxIndex("PackBatchOutputTypeComboBox", settings.PackBatchOutputTypeIndex);
				SetChecked("PackMultiFileCheckBox", settings.PackMultiFile);
				SetChecked("PackWithMd5CheckBox", settings.PackWithMd5);
					SetText("PackSplitMbTextBox", settings.PackSplitMb);
					SetText("PackPreloadBytesTextBox", settings.PackPreloadBytes);
					SetComboBoxIndex("PackVpkVersionComboBox", settings.PackVpkVersionIndex);
					SetText("PackVpkToolTextBox", settings.PackVpkToolPath);
					SetText("PackDirectOptionsTextBox", settings.PackDirectOptions);
					SetChecked("PackWriteLogFileCheckBox", settings.PackWriteLogFile);
					SetChecked("PackOpenOutputCheckBox", settings.PackOpenOutput);
					SetChecked("PackGmaCreateAddonJsonCheckBox", settings.PackGmaCreateAddonJson);
					SetText("PackGmaTitleTextBox", settings.PackGmaTitle);
					SetText("PackGmaDescriptionTextBox", settings.PackGmaDescription);
					SetText("PackGmaAuthorTextBox", settings.PackGmaAuthor);
					SetText("PackGmaVersionTextBox", settings.PackGmaVersion);
					SetComboBoxSelectionByText("PackGmaTypeComboBox", settings.PackGmaType);
					SetText("PackGmaTagsTextBox", settings.PackGmaTags);
					SetText("PackGmaIgnoreTextBox", settings.PackGmaIgnore);
					SetChecked("PackGmaIgnoreWhitelistCheckBox", settings.PackGmaIgnoreWhitelist);

				SetText("DecompileMdlTextBox", settings.DecompileMdl);
				SetText("DecompileOutputTextBox", settings.DecompileOutput);
				SetComboBoxIndex("DecompileMdlVersionComboBox", settings.DecompileMdlVersionIndex);
				SetChecked("DecompileWriteQcCheckBox", settings.DecompileWriteQc);
				SetChecked("DecompileQcGroupIntoQciFilesCheckBox", settings.DecompileQcGroupIntoQciFiles);
				SetChecked("DecompileQcSkinFamilyOnSingleLineCheckBox", settings.DecompileQcSkinFamilyOnSingleLine);
				SetChecked("DecompileQcOnlyChangedMaterialsInTextureGroupLinesCheckBox", settings.DecompileQcOnlyChangedMaterialsInTextureGroupLines);
				SetChecked("DecompileQcIncludeDefineBoneLinesCheckBox", settings.DecompileQcIncludeDefineBoneLines);
				SetChecked("DecompileWriteRefSmdCheckBox", settings.DecompileWriteRefSmd);
				SetChecked("DecompileWriteLodSmdCheckBox", settings.DecompileWriteLodSmd);
					SetChecked("DecompileWritePhysicsSmdCheckBox", settings.DecompileWritePhysicsSmd);
					SetChecked("DecompileWriteTextureBmpsCheckBox", settings.DecompileWriteTextureBmps);
					SetChecked("DecompileWriteProceduralBonesVrdCheckBox", settings.DecompileWriteProceduralBonesVrd);
					SetChecked("DecompileWriteDeclareSequenceQciCheckBox", settings.DecompileWriteDeclareSequenceQci);
					SetChecked("DecompileWriteDebugInfoFilesCheckBox", settings.DecompileWriteDebugInfoFiles);
					SetChecked("DecompileWriteAnimsCheckBox", settings.DecompileWriteAnims);
					SetChecked("DecompileAnimsSameFolderCheckBox", settings.DecompileAnimsSameFolder);
					SetChecked("DecompileWriteVtaCheckBox", settings.DecompileWriteVta);
				SetChecked("DecompileStripMaterialPathsCheckBox", settings.DecompileStripMaterialPaths);
							SetChecked("DecompileMixedCaseQcCheckBox", settings.DecompileMixedCaseQc);
						SetChecked("DecompileNonValveUvCheckBox", settings.DecompileNonValveUv);
						SetChecked("DecompileFlatOutputCheckBox", settings.DecompileFlatOutput);
						SetChecked("DecompileIncludeSubfoldersCheckBox", settings.DecompileIncludeSubfolders);
						SetChecked("DecompilePrefixFileNamesWithModelNameCheckBox", settings.DecompilePrefixFileNamesWithModelName);
						SetChecked("DecompileStricterFormatCheckBox", settings.DecompileStricterFormat);
						SetChecked("DecompileWriteLogFileCheckBox", settings.DecompileWriteLogFile);
						SetChecked("DecompileOpenOutputCheckBox", settings.DecompileOpenOutput);

			SetText("CompileQcTextBox", settings.CompileQc);
			SetText("CompileGameDirTextBox", settings.CompileGameDir);
			SetText("CompileStudioMdlTextBox", settings.CompileStudioMdl);
			SetText("CompileSteamAppIdTextBox", settings.CompileSteamAppId);
			SetText("CompileSteamRootTextBox", settings.CompileSteamRoot);
			SetText("CompileWinePrefixTextBox", settings.CompileWinePrefix);
			SetText("CompileWineCommandTextBox", settings.CompileWineCommand);
			SetChecked("CompileNoP4CheckBox", settings.CompileNoP4);
			SetChecked("CompileVerboseCheckBox", settings.CompileVerbose);
				SetChecked("CompileIncludeSubfoldersCheckBox", settings.CompileIncludeSubfolders);
				SetChecked("CompileDefineBonesCheckBox", settings.CompileDefineBones);
			SetChecked("CompileDefineBonesWriteQciFileCheckBox", settings.CompileDefineBonesWriteQciFile);
			SetText("CompileDefineBonesQciFileNameTextBox", settings.CompileDefineBonesQciFileName);
					SetChecked("CompileDefineBonesOverwriteQciFileCheckBox", settings.CompileDefineBonesOverwriteQciFile);
					SetChecked("CompileDefineBonesModifyQcFileCheckBox", settings.CompileDefineBonesModifyQcFile);
					SetText("CompileDirectOptionsTextBox", settings.CompileDirectOptions);
						SetChecked("CompileWriteLogFileCheckBox", settings.CompileWriteLogFile);
						SetChecked("CompileCopyOutputCheckBox", settings.CompileCopyOutput);
						SetText("CompileOutputCopyFolderTextBox", settings.CompileOutputCopyFolder);

			SetText("ViewMdlTextBox", settings.ViewMdl);
			SetText("ViewGameDirTextBox", settings.ViewGameDir);
			SetText("ViewHlmvTextBox", settings.ViewHlmv);
			SetText("ViewSteamAppIdTextBox", settings.ViewSteamAppId);
			SetText("ViewSteamRootTextBox", settings.ViewSteamRoot);
			SetText("ViewWinePrefixTextBox", settings.ViewWinePrefix);
			SetText("ViewWineCommandTextBox", settings.ViewWineCommand);
			SetChecked("ViewDataViewerAutoRunCheckBox", settings.ViewDataViewerAutoRun);
			SetComboBoxIndex("ViewDataViewerMdlVersionComboBox", settings.ViewDataViewerMdlVersionIndex);

				SetText("ToolchainSteamRootTextBox", settings.ToolchainSteamRoot);
				toolchainOverrides.Clear();
				if (settings.ToolchainOverrides is not null)
				{
					toolchainOverrides.AddRange(settings.ToolchainOverrides);
				}
				toolchainSelectedAppId = settings.ToolchainSelectedAppId;
				toolchainCustomPresets.Clear();
				if (settings.ToolchainCustomPresets is not null)
				{
					toolchainCustomPresets.AddRange(settings.ToolchainCustomPresets);
				}
				toolchainSelectedCustomId = settings.ToolchainSelectedCustomId;
				toolchainLibraryRoots.Clear();
				if (settings.ToolchainLibraryRoots is not null)
				{
					toolchainLibraryRoots.AddRange(settings.ToolchainLibraryRoots.Where(p => !string.IsNullOrWhiteSpace(p)));
				}
				toolchainMacros.Clear();
				if (settings.ToolchainMacros is not null)
				{
					toolchainMacros.AddRange(settings.ToolchainMacros.Where(m => !string.IsNullOrWhiteSpace(m?.Name)));
				}
				UpdateToolchainLibraryUi();
				UpdateToolchainMacroUi();
				UpdateToolchainPresetList();

			SetText("WorkshopDownloadAppIdTextBox", settings.WorkshopDownloadAppId);
			SetText("WorkshopDownloadSteamRootTextBox", settings.WorkshopDownloadSteamRoot);
			SetText("WorkshopDownloadIdTextBox", settings.WorkshopDownloadIdOrLink);
			SetText("WorkshopDownloadOutputTextBox", settings.WorkshopDownloadOutput);
			SetChecked("WorkshopDownloadFetchDetailsCheckBox", settings.WorkshopDownloadFetchDetails);
			SetChecked("WorkshopDownloadIncludeTitleCheckBox", settings.WorkshopDownloadIncludeTitleInName);
			SetChecked("WorkshopDownloadIncludeIdCheckBox", settings.WorkshopDownloadIncludeIdInName);
			SetChecked("WorkshopDownloadAppendUpdatedCheckBox", settings.WorkshopDownloadAppendUpdatedTimestamp);
			SetChecked("WorkshopDownloadUnderscoresCheckBox", settings.WorkshopDownloadReplaceSpacesWithUnderscores);
			SetChecked("WorkshopDownloadConvertCheckBox", settings.WorkshopDownloadConvertToExpectedFileOrFolder);
			SetChecked("WorkshopDownloadOverwriteCheckBox", settings.WorkshopDownloadOverwriteOutput);
			SetChecked("WorkshopDownloadOpenOutputCheckBox", settings.WorkshopDownloadOpenOutput);
			SetChecked("WorkshopDownloadSteamworksFallbackCheckBox", settings.WorkshopDownloadUseSteamworksFallback);
			SetChecked("WorkshopDownloadSteamCmdFallbackCheckBox", settings.WorkshopDownloadUseSteamCmdFallback);
			SetText("WorkshopDownloadSteamCmdTextBox", settings.WorkshopDownloadSteamCmdPath);
			SetText("WorkshopDownloadSteamCmdUserTextBox", settings.WorkshopDownloadSteamCmdUser);
			SetText("WorkshopDownloadSteamCmdInstallTextBox", settings.WorkshopDownloadSteamCmdInstallDirectory);

			SetText("WorkshopPublishAppIdTextBox", settings.WorkshopPublishAppId);
			SetText("WorkshopPublishSteamCmdTextBox", settings.WorkshopPublishSteamCmdPath);
			SetText("WorkshopPublishSteamCmdUserTextBox", settings.WorkshopPublishSteamCmdUser);
			SetText("WorkshopPublishPublishedIdTextBox", settings.WorkshopPublishPublishedFileId);
			SetComboBoxIndex("WorkshopPublishVisibilityComboBox", settings.WorkshopPublishVisibilityIndex);
			SetText("WorkshopPublishContentTextBox", settings.WorkshopPublishContentFolder);
			SetChecked("WorkshopPublishStageCleanCheckBox", settings.WorkshopPublishStageCleanPayload);
			SetChecked("WorkshopPublishPackVpkCheckBox", settings.WorkshopPublishPackToVpkBeforeUpload);
			SetWorkshopPublishVpkVersionInForm(settings.WorkshopPublishVpkVersion);
			SetChecked("WorkshopPublishVpkMd5CheckBox", settings.WorkshopPublishVpkIncludeMd5Sections);
			SetChecked("WorkshopPublishVpkMultiFileCheckBox", settings.WorkshopPublishVpkMultiFile);
			SetText("WorkshopPublishPreviewTextBox", settings.WorkshopPublishPreviewFile);
			SetText("WorkshopPublishTitleTextBox", settings.WorkshopPublishTitle);
			SetText("WorkshopPublishDescriptionTextBox", settings.WorkshopPublishDescription);
			SetText("WorkshopPublishChangeNoteTextBox", settings.WorkshopPublishChangeNote);
			SetText("WorkshopPublishTagsTextBox", settings.WorkshopPublishTags);
			SetComboBoxSelectionByText("WorkshopPublishGmodTypeComboBox", settings.WorkshopPublishContentType, defaultIndex: 0);
			SetWorkshopPublishGmodSelectedTags(settings.WorkshopPublishContentTags);
			SetText("WorkshopPublishVdfTextBox", settings.WorkshopPublishVdfPath);
				SetChecked("WorkshopPublishOpenPageCheckBox", settings.WorkshopPublishOpenPageWhenDone);
				workshopPublishSelectedAppId = settings.WorkshopPublishSelectedAppId;

				workshopPublishDrafts.Clear();
				if (settings.WorkshopPublishDrafts is not null)
				{
				workshopPublishDrafts.AddRange(settings.WorkshopPublishDrafts);
			}

			workshopPublishSelectedDraftId = settings.WorkshopPublishSelectedDraftId;
			var selectedDraft = GetSelectedWorkshopPublishDraft();
			if (selectedDraft is not null)
			{
				LoadWorkshopPublishDraftIntoForm(selectedDraft);
			}
				RefreshWorkshopPublishDraftsList();
					UpdateWorkshopPublishDraftStatus();
					UpdateWorkshopPublishGmodUiVisibility();
					UpdateWorkshopPublishVpkOptionsUiVisibility();
					UpdateWorkshopPublishTagPresetsUiVisibility();
					UpdateWorkshopPublishGamePresetList();
				}
		catch (Exception ex)
		{
			AppendLog($"Failed to load settings: {ex.Message}");
		}
		finally
		{
			isLoadingSettings = false;
			ScheduleViewDataViewerUpdate(delayMs: 0);
		}
	}

	private void SaveSettings()
	{
		try
		{
				var settings = new DesktopSettings
				{
				WindowWidth = Width,
				WindowHeight = Height,

				WorkFolder = GetText("OptionsWorkFolderTextBox"),

				EnableGlobalDropRouting = enableGlobalDropRouting,
				DropMdlActionIndex = dropMdlActionIndex,
				DropPackageActionIndex = dropPackageActionIndex,
				DropFolderActionIndex = dropFolderActionIndex,
				DropQcActionIndex = dropQcActionIndex,
				FileAssocVpk = GetChecked("OptionsAssocVpkCheckBox"),
				FileAssocGma = GetChecked("OptionsAssocGmaCheckBox"),
				FileAssocFpx = GetChecked("OptionsAssocFpxCheckBox"),
				FileAssocMdl = GetChecked("OptionsAssocMdlCheckBox"),
				FileAssocQc = GetChecked("OptionsAssocQcCheckBox"),
				ToolchainGoldSrcStudioMdlPath = GetText("ToolchainGoldSrcStudioMdlTextBox"),
				ToolchainSource2StudioMdlPath = GetText("ToolchainSource2StudioMdlTextBox"),

				InspectPath = GetText("InspectPathTextBox"),
				InspectComputeSha256 = GetChecked("InspectSha256CheckBox"),
				InspectMdlVersionIndex = GetComboBoxIndex("InspectMdlVersionComboBox"),

				UnpackInput = GetText("UnpackInputTextBox"),
				UnpackOutput = GetText("UnpackOutputTextBox"),
				UnpackVerifyCrc32 = GetChecked("UnpackVerifyCrcCheckBox"),
				UnpackVerifyMd5 = GetChecked("UnpackVerifyMd5CheckBox"),
				UnpackFolderPerPackage = GetChecked("UnpackFolderPerPackageCheckBox"),
				UnpackKeepFullPath = GetChecked("UnpackKeepFullPathCheckBox"),
				UnpackWriteLogFile = GetChecked("UnpackWriteLogFileCheckBox"),
				UnpackOpenOutput = GetChecked("UnpackOpenOutputCheckBox"),
				UnpackShowSizesInBytes = GetChecked("UnpackShowSizesInBytesCheckBox"),
				UnpackSavedSearches = new List<string>(unpackSavedSearches),

				PackInput = GetText("PackInputTextBox"),
				PackOutput = GetText("PackOutputTextBox"),
				PackInputModeIndex = GetComboBoxIndex("PackInputModeComboBox"),
				PackBatchOutputTypeIndex = GetComboBoxIndex("PackBatchOutputTypeComboBox"),
					PackMultiFile = GetChecked("PackMultiFileCheckBox"),
					PackWithMd5 = GetChecked("PackWithMd5CheckBox"),
						PackSplitMb = GetText("PackSplitMbTextBox"),
						PackPreloadBytes = GetText("PackPreloadBytesTextBox"),
						PackVpkVersionIndex = GetComboBoxIndex("PackVpkVersionComboBox"),
						PackVpkToolPath = GetText("PackVpkToolTextBox"),
						PackDirectOptions = GetText("PackDirectOptionsTextBox"),
						PackWriteLogFile = GetChecked("PackWriteLogFileCheckBox"),
						PackOpenOutput = GetChecked("PackOpenOutputCheckBox"),
						PackGmaCreateAddonJson = GetChecked("PackGmaCreateAddonJsonCheckBox"),
						PackGmaTitle = GetText("PackGmaTitleTextBox"),
					PackGmaDescription = GetText("PackGmaDescriptionTextBox"),
					PackGmaAuthor = GetText("PackGmaAuthorTextBox"),
					PackGmaVersion = GetText("PackGmaVersionTextBox"),
					PackGmaType = GetComboBoxText("PackGmaTypeComboBox"),
					PackGmaTags = GetText("PackGmaTagsTextBox"),
					PackGmaIgnore = GetText("PackGmaIgnoreTextBox"),
					PackGmaIgnoreWhitelist = GetChecked("PackGmaIgnoreWhitelistCheckBox"),

					DecompileMdl = GetText("DecompileMdlTextBox"),
					DecompileOutput = GetText("DecompileOutputTextBox"),
					DecompileMdlVersionIndex = GetComboBoxIndex("DecompileMdlVersionComboBox"),
					DecompileWriteQc = GetChecked("DecompileWriteQcCheckBox"),
					DecompileQcGroupIntoQciFiles = GetChecked("DecompileQcGroupIntoQciFilesCheckBox"),
					DecompileQcSkinFamilyOnSingleLine = GetChecked("DecompileQcSkinFamilyOnSingleLineCheckBox"),
					DecompileQcOnlyChangedMaterialsInTextureGroupLines = GetChecked("DecompileQcOnlyChangedMaterialsInTextureGroupLinesCheckBox"),
					DecompileQcIncludeDefineBoneLines = GetChecked("DecompileQcIncludeDefineBoneLinesCheckBox"),
					DecompileWriteRefSmd = GetChecked("DecompileWriteRefSmdCheckBox"),
					DecompileWriteLodSmd = GetChecked("DecompileWriteLodSmdCheckBox"),
						DecompileWritePhysicsSmd = GetChecked("DecompileWritePhysicsSmdCheckBox"),
						DecompileWriteTextureBmps = GetChecked("DecompileWriteTextureBmpsCheckBox"),
						DecompileWriteProceduralBonesVrd = GetChecked("DecompileWriteProceduralBonesVrdCheckBox"),
						DecompileWriteDeclareSequenceQci = GetChecked("DecompileWriteDeclareSequenceQciCheckBox"),
						DecompileWriteDebugInfoFiles = GetChecked("DecompileWriteDebugInfoFilesCheckBox"),
						DecompileWriteAnims = GetChecked("DecompileWriteAnimsCheckBox"),
						DecompileAnimsSameFolder = GetChecked("DecompileAnimsSameFolderCheckBox"),
						DecompileWriteVta = GetChecked("DecompileWriteVtaCheckBox"),
					DecompileStripMaterialPaths = GetChecked("DecompileStripMaterialPathsCheckBox"),
								DecompileMixedCaseQc = GetChecked("DecompileMixedCaseQcCheckBox"),
							DecompileNonValveUv = GetChecked("DecompileNonValveUvCheckBox"),
							DecompileFlatOutput = GetChecked("DecompileFlatOutputCheckBox"),
							DecompileIncludeSubfolders = GetChecked("DecompileIncludeSubfoldersCheckBox"),
							DecompilePrefixFileNamesWithModelName = GetChecked("DecompilePrefixFileNamesWithModelNameCheckBox"),
							DecompileStricterFormat = GetChecked("DecompileStricterFormatCheckBox"),
							DecompileWriteLogFile = GetChecked("DecompileWriteLogFileCheckBox"),
							DecompileOpenOutput = GetChecked("DecompileOpenOutputCheckBox"),

				CompileQc = GetText("CompileQcTextBox"),
				CompileGameDir = GetText("CompileGameDirTextBox"),
				CompileStudioMdl = GetText("CompileStudioMdlTextBox"),
				CompileSteamAppId = GetText("CompileSteamAppIdTextBox"),
				CompileSteamRoot = GetText("CompileSteamRootTextBox"),
				CompileWinePrefix = GetText("CompileWinePrefixTextBox"),
				CompileWineCommand = GetText("CompileWineCommandTextBox"),
				CompileNoP4 = GetChecked("CompileNoP4CheckBox"),
					CompileVerbose = GetChecked("CompileVerboseCheckBox"),
					CompileIncludeSubfolders = GetChecked("CompileIncludeSubfoldersCheckBox"),
					CompileDefineBones = GetChecked("CompileDefineBonesCheckBox"),
				CompileDefineBonesWriteQciFile = GetChecked("CompileDefineBonesWriteQciFileCheckBox"),
				CompileDefineBonesQciFileName = GetText("CompileDefineBonesQciFileNameTextBox"),
				CompileDefineBonesOverwriteQciFile = GetChecked("CompileDefineBonesOverwriteQciFileCheckBox"),
						CompileDefineBonesModifyQcFile = GetChecked("CompileDefineBonesModifyQcFileCheckBox"),
						CompileDirectOptions = GetText("CompileDirectOptionsTextBox"),
							CompileWriteLogFile = GetChecked("CompileWriteLogFileCheckBox"),
							CompileCopyOutput = GetChecked("CompileCopyOutputCheckBox"),
							CompileOutputCopyFolder = GetText("CompileOutputCopyFolderTextBox"),

					ViewMdl = GetText("ViewMdlTextBox"),
				ViewGameDir = GetText("ViewGameDirTextBox"),
				ViewHlmv = GetText("ViewHlmvTextBox"),
				ViewSteamAppId = GetText("ViewSteamAppIdTextBox"),
				ViewSteamRoot = GetText("ViewSteamRootTextBox"),
				ViewWinePrefix = GetText("ViewWinePrefixTextBox"),
				ViewWineCommand = GetText("ViewWineCommandTextBox"),
				ViewDataViewerAutoRun = GetChecked("ViewDataViewerAutoRunCheckBox"),
				ViewDataViewerMdlVersionIndex = GetComboBoxIndex("ViewDataViewerMdlVersionComboBox"),

					ToolchainSteamRoot = GetText("ToolchainSteamRootTextBox"),
					ToolchainOverrides = new List<ToolchainPresetOverrides>(toolchainOverrides),
					ToolchainSelectedAppId = toolchainSelectedAppId,
					ToolchainCustomPresets = new List<ToolchainCustomPreset>(toolchainCustomPresets),
					ToolchainSelectedCustomId = toolchainSelectedCustomId,
					ToolchainLibraryRoots = new List<string>(toolchainLibraryRoots),
					ToolchainMacros = toolchainMacros
						.Select(m => new ToolchainMacro { Name = m.Name, Path = m.Path })
						.ToList(),

				WorkshopDownloadAppId = GetText("WorkshopDownloadAppIdTextBox"),
				WorkshopDownloadSteamRoot = GetText("WorkshopDownloadSteamRootTextBox"),
				WorkshopDownloadIdOrLink = GetText("WorkshopDownloadIdTextBox"),
				WorkshopDownloadOutput = GetText("WorkshopDownloadOutputTextBox"),
				WorkshopDownloadFetchDetails = GetChecked("WorkshopDownloadFetchDetailsCheckBox"),
				WorkshopDownloadIncludeTitleInName = GetChecked("WorkshopDownloadIncludeTitleCheckBox"),
				WorkshopDownloadIncludeIdInName = GetChecked("WorkshopDownloadIncludeIdCheckBox"),
				WorkshopDownloadAppendUpdatedTimestamp = GetChecked("WorkshopDownloadAppendUpdatedCheckBox"),
				WorkshopDownloadReplaceSpacesWithUnderscores = GetChecked("WorkshopDownloadUnderscoresCheckBox"),
				WorkshopDownloadConvertToExpectedFileOrFolder = GetChecked("WorkshopDownloadConvertCheckBox"),
				WorkshopDownloadOverwriteOutput = GetChecked("WorkshopDownloadOverwriteCheckBox"),
				WorkshopDownloadOpenOutput = GetChecked("WorkshopDownloadOpenOutputCheckBox"),
				WorkshopDownloadUseSteamworksFallback = GetChecked("WorkshopDownloadSteamworksFallbackCheckBox"),
				WorkshopDownloadUseSteamCmdFallback = GetChecked("WorkshopDownloadSteamCmdFallbackCheckBox"),
				WorkshopDownloadSteamCmdPath = GetText("WorkshopDownloadSteamCmdTextBox"),
				WorkshopDownloadSteamCmdUser = GetText("WorkshopDownloadSteamCmdUserTextBox"),
				WorkshopDownloadSteamCmdInstallDirectory = GetText("WorkshopDownloadSteamCmdInstallTextBox"),

				WorkshopPublishAppId = GetText("WorkshopPublishAppIdTextBox"),
				WorkshopPublishSteamCmdPath = GetText("WorkshopPublishSteamCmdTextBox"),
				WorkshopPublishSteamCmdUser = GetText("WorkshopPublishSteamCmdUserTextBox"),
				WorkshopPublishPublishedFileId = GetText("WorkshopPublishPublishedIdTextBox"),
				WorkshopPublishVisibilityIndex = GetComboBoxIndex("WorkshopPublishVisibilityComboBox"),
				WorkshopPublishContentFolder = GetText("WorkshopPublishContentTextBox"),
				WorkshopPublishStageCleanPayload = GetChecked("WorkshopPublishStageCleanCheckBox"),
				WorkshopPublishPackToVpkBeforeUpload = GetChecked("WorkshopPublishPackVpkCheckBox"),
				WorkshopPublishVpkVersion = GetWorkshopPublishVpkVersionFromForm(),
				WorkshopPublishVpkIncludeMd5Sections = GetWorkshopPublishVpkIncludeMd5SectionsFromForm(),
				WorkshopPublishVpkMultiFile = GetChecked("WorkshopPublishVpkMultiFileCheckBox"),
				WorkshopPublishPreviewFile = GetText("WorkshopPublishPreviewTextBox"),
				WorkshopPublishTitle = GetText("WorkshopPublishTitleTextBox"),
				WorkshopPublishDescription = GetText("WorkshopPublishDescriptionTextBox"),
				WorkshopPublishChangeNote = GetText("WorkshopPublishChangeNoteTextBox"),
				WorkshopPublishTags = GetText("WorkshopPublishTagsTextBox"),
				WorkshopPublishContentType = GetComboBoxText("WorkshopPublishGmodTypeComboBox"),
				WorkshopPublishContentTags = GetWorkshopPublishGmodSelectedTags().ToList(),
					WorkshopPublishVdfPath = GetText("WorkshopPublishVdfTextBox"),
					WorkshopPublishOpenPageWhenDone = GetChecked("WorkshopPublishOpenPageCheckBox"),
					WorkshopPublishSelectedAppId = GetWorkshopPublishSelectedGameAppId(),

					WorkshopPublishDrafts = new List<WorkshopPublishDraft>(workshopPublishDrafts),
					WorkshopPublishSelectedDraftId = workshopPublishSelectedDraftId
				};

			var json = System.Text.Json.JsonSerializer.Serialize(settings, new System.Text.Json.JsonSerializerOptions
			{
				WriteIndented = true,
				TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
			});
			DesktopSettings.WriteSettings(json);
		}
		catch
		{
			// Ignore failures during shutdown.
		}
	}

	private static string GetSettingsPath() => DesktopSettings.SettingsPath;

	private void InitializeSingleInstanceOption()
	{
		var option = GetRequiredControl<CheckBox>("OptionsSingleInstanceCheckBox");
		option.IsChecked = DesktopSettings.ReadSingleInstanceEnabled();
		option.IsCheckedChanged += OnOptionsSingleInstanceChanged;
	}

	private void OnOptionsSingleInstanceChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var option = GetRequiredControl<CheckBox>("OptionsSingleInstanceCheckBox");
		try
		{
			DesktopSettings.WriteSingleInstanceEnabled(option.IsChecked == true);
		}
		catch (Exception ex)
		{
			option.IsCheckedChanged -= OnOptionsSingleInstanceChanged;
			option.IsChecked = DesktopSettings.ReadSingleInstanceEnabled();
			option.IsCheckedChanged += OnOptionsSingleInstanceChanged;
			AppendLog($"Failed to save single-instance preference: {ex.Message}");
		}
	}

	private static string GetDefaultStunstickDocumentsFolder()
	{
		var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		if (string.IsNullOrWhiteSpace(documents))
		{
			documents = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		}

		if (string.IsNullOrWhiteSpace(documents))
		{
			documents = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		}

		if (string.IsNullOrWhiteSpace(documents))
		{
			documents = ".";
		}

		return Path.Combine(documents, "Stunstick");
	}

	private static string GetDefaultWorkFolder()
	{
		return Path.Combine(GetDefaultStunstickDocumentsFolder(), "Work");
	}

	private string GetWorkFolder()
	{
		var configured = GetText("OptionsWorkFolderTextBox");
		if (!string.IsNullOrWhiteSpace(configured))
		{
			try
			{
				return Path.GetFullPath(configured);
			}
			catch
			{
				return configured;
			}
		}

		return GetDefaultWorkFolder();
	}

	private void OnOptionsDropRoutingChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		try
		{
			enableGlobalDropRouting = GetChecked("OptionsGlobalDropRoutingCheckBox");
			DragDrop.SetAllowDrop(this, enableGlobalDropRouting);
			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnOptionsDropActionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		try
		{
			dropMdlActionIndex = GetComboBoxIndex("OptionsMdlDropActionComboBox");
			dropPackageActionIndex = GetComboBoxIndex("OptionsPackageDropActionComboBox");
			dropFolderActionIndex = GetComboBoxIndex("OptionsFolderDropActionComboBox");
			dropQcActionIndex = GetComboBoxIndex("OptionsQcDropActionComboBox");

			if (dropMdlActionIndex < 0)
			{
				dropMdlActionIndex = 0;
			}
			if (dropPackageActionIndex < 0)
			{
				dropPackageActionIndex = 0;
			}
			if (dropFolderActionIndex < 0)
			{
				dropFolderActionIndex = 0;
			}
			if (dropQcActionIndex < 0)
			{
				dropQcActionIndex = 0;
			}

			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private void OnOptionsFileAssocToggled(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		if (isLoadingSettings)
		{
			return;
		}

		try
		{
			SaveSettings();
		}
		catch (Exception ex)
		{
			AppendError(ex);
		}
	}

	private IReadOnlyList<string> GetSelectedFileAssociations()
	{
		var list = new List<string>();
		if (GetChecked("OptionsAssocVpkCheckBox"))
		{
			list.Add(".vpk");
		}
		if (GetChecked("OptionsAssocGmaCheckBox"))
		{
			list.Add(".gma");
		}
		if (GetChecked("OptionsAssocFpxCheckBox"))
		{
			list.Add(".fpx");
		}
		if (GetChecked("OptionsAssocMdlCheckBox"))
		{
			list.Add(".mdl");
		}
		if (GetChecked("OptionsAssocQcCheckBox"))
		{
			list.Add(".qc");
		}

		return list;
	}

	private async void OnOptionsRegisterFileAssocClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RegisterFileAssociationsAsync(register: true, GetSelectedFileAssociations());
	}

	private async void OnOptionsRemoveFileAssocClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await RegisterFileAssociationsAsync(register: false, GetSelectedFileAssociations());
	}

	private async Task RegisterFileAssociationsAsync(bool register, IReadOnlyList<string>? extensions = null)
	{
		try
		{
			if (!OperatingSystem.IsWindows())
			{
				AppendLog("Shell integration is supported on Windows only.");
				return;
			}

			var assoc = (extensions is null || extensions.Count == 0)
				? new[] { ".vpk", ".gma", ".fpx", ".mdl", ".qc" }
				: extensions;

			if (assoc.Count == 0)
			{
				AppendLog("No extensions selected for shell integration.");
				return;
			}

			var exe = Process.GetCurrentProcess().MainModule?.FileName;
			if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
			{
				throw new FileNotFoundException("Could not find current executable path.");
			}

			var regPath = Path.Combine(Path.GetTempPath(), $"stunstick-assoc-{Guid.NewGuid():N}.reg");
			if (register)
			{
				var progId = "Stunstick.Package";
				var sb = new System.Text.StringBuilder();
				sb.AppendLine("Windows Registry Editor Version 5.00");
				foreach (var ext in assoc)
				{
					sb.AppendLine($@"[HKEY_CURRENT_USER\\Software\\Classes\\{ext}]");
					sb.AppendLine($@"@=""{progId}""");
					sb.AppendLine();
				}

				sb.AppendLine($@"[HKEY_CURRENT_USER\\Software\\Classes\\{progId}]");
				sb.AppendLine($@"@=""Stunstick file""");
					sb.AppendLine($@"[HKEY_CURRENT_USER\\Software\\Classes\\{progId}\\shell]");
					sb.AppendLine($@"@=""open""");
					sb.AppendLine($@"[HKEY_CURRENT_USER\\Software\\Classes\\{progId}\\shell\\open]");
					sb.AppendLine($@"[HKEY_CURRENT_USER\\Software\\Classes\\{progId}\\shell\\open\\command]");
					sb.AppendLine($"@=\"\\\"{exe}\\\" \\\"%1\\\"\"");

				File.WriteAllText(regPath, sb.ToString());
				await RunProcessAsync("reg", $"import \"{regPath}\"");
				AppendLog($"Registered file associations ({string.Join(", ", assoc)}) for current user.");
			}
			else
			{
				foreach (var ext in assoc)
				{
					await RunProcessAsync("reg", $"delete HKCU\\Software\\Classes\\{ext} /f", ignoreErrors: true);
				}
				await RunProcessAsync("reg", "delete HKCU\\Software\\Classes\\Stunstick.Package /f", ignoreErrors: true);
				AppendLog($"Removed Stunstick file associations ({string.Join(", ", assoc)}).");
			}

			try { File.Delete(regPath); } catch { }
		}
		catch (Exception ex)
		{
			AppendLog($"Shell integration failed: {ex.Message}");
		}
	}

	private static async Task RunProcessAsync(string fileName, string arguments, bool ignoreErrors = false)
	{
		var tcs = new TaskCompletionSource<int>();
		var psi = new ProcessStartInfo
		{
			FileName = fileName,
			Arguments = arguments,
			UseShellExecute = false,
			CreateNoWindow = true
		};

		using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
		process.Exited += (_, _) => tcs.TrySetResult(process.ExitCode);

		process.Start();
		var exit = await tcs.Task.ConfigureAwait(false);
		if (!ignoreErrors && exit != 0)
		{
			throw new InvalidOperationException($"{fileName} exited with code {exit}.");
		}
	}

		private async void OnBrowseOptionsWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var path = await BrowseFolderAsync("Select work folder");
				if (!string.IsNullOrWhiteSpace(path))
				{
					GetRequiredControl<TextBox>("OptionsWorkFolderTextBox").Text = path;
				}
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}

		private void OnOpenOptionsWorkFolderClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var folder = GetWorkFolder();
				Directory.CreateDirectory(folder);
				TryOpenFolder(folder);
			}
			catch (Exception ex)
			{
				AppendError(ex);
			}
		}
}
