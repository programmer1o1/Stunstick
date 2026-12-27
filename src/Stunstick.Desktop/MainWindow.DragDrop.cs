using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Stunstick.Desktop;

// Dropped files, and files passed on the command line or by another running copy.
public sealed partial class MainWindow
{
	private void EnablePathDragDrop()
	{
		EnableFileOrFolderDrop("InspectPathTextBox");

		EnableFolderDrop("OptionsWorkFolderTextBox");

		EnableFileDrop("UnpackInputTextBox");
		EnableFolderDrop("UnpackOutputTextBox");

		EnableFolderDrop("PackInputTextBox");
		EnableFileDrop("PackOutputTextBox");
		EnableFileDrop("PackVpkToolTextBox");

			EnableFileOrFolderDrop("DecompileMdlTextBox");
			EnableFolderDrop("DecompileOutputTextBox");

			EnableFileOrFolderDrop("CompileQcTextBox");
			EnableFolderDrop("CompileGameDirTextBox");
			EnableFileDrop("CompileStudioMdlTextBox");
		EnableFolderDrop("CompileSteamRootTextBox");
		EnableFolderDrop("CompileWinePrefixTextBox");

		EnableFileDrop("ViewMdlTextBox");
		EnableFolderDrop("ViewGameDirTextBox");
		EnableFileDrop("ViewHlmvTextBox");
		EnableFolderDrop("ViewSteamRootTextBox");
		EnableFolderDrop("ViewWinePrefixTextBox");

		EnableFolderDrop("ToolchainSteamRootTextBox");
		EnableFileDrop("ToolchainStudioMdlTextBox");
		EnableFileDrop("ToolchainHlmvTextBox");
		EnableFileDrop("ToolchainHammerTextBox");
		EnableFileDrop("ToolchainPackerToolTextBox");

		EnableFolderDrop("WorkshopDownloadSteamRootTextBox");
		EnableFolderDrop("WorkshopDownloadOutputTextBox");
		EnableFileDrop("WorkshopDownloadSteamCmdTextBox");
		EnableFolderDrop("WorkshopDownloadSteamCmdInstallTextBox");

		EnableFileDrop("WorkshopPublishSteamCmdTextBox");
		EnableFileOrFolderDrop("WorkshopPublishContentTextBox");
		EnableFileDrop("WorkshopPublishPreviewTextBox");
		EnableFileDrop("WorkshopPublishVdfTextBox");
	}

	private void EnableGlobalDropRouting()
	{
		DragDrop.SetAllowDrop(this, enableGlobalDropRouting);
		AddHandler(DragDrop.DragOverEvent, OnGlobalDragOver);
		AddHandler(DragDrop.DropEvent, OnGlobalDrop);
	}

	private void OnGlobalDragOver(object? sender, DragEventArgs e)
	{
		if (!enableGlobalDropRouting)
		{
			e.DragEffects = DragDropEffects.None;
			e.Handled = true;
			return;
		}

		var path = TryGetFirstDroppedPath(e);
		if (string.IsNullOrWhiteSpace(path))
		{
			e.DragEffects = DragDropEffects.None;
			e.Handled = true;
			return;
		}

		if (!File.Exists(path) && !Directory.Exists(path))
		{
			e.DragEffects = DragDropEffects.None;
			e.Handled = true;
			return;
		}

		e.DragEffects = DragDropEffects.Copy;
		e.Handled = true;
	}

	private async void OnGlobalDrop(object? sender, DragEventArgs e)
	{
		if (!enableGlobalDropRouting)
		{
			return;
		}

		var path = await TryGetFirstDroppedPathAsync(e);
		if (string.IsNullOrWhiteSpace(path))
		{
			return;
		}

		if (TryRoutePathToTab(path))
		{
			e.Handled = true;
		}
	}

	private bool TryRoutePathToTab(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}

		var fullPath = Path.GetFullPath(path);
		if (File.Exists(fullPath))
		{
			var ext = Path.GetExtension(fullPath).ToLowerInvariant();
			if (ext is ".vpk" or ".fpx" or ".gma")
			{
				switch (dropPackageActionIndex)
				{
					case 1:
						GetRequiredControl<TextBox>("InspectPathTextBox").Text = fullPath;
						SelectMainTab("InspectTabItem");
						return true;
					case 2:
						GetRequiredControl<TextBox>("PackInputTextBox").Text = Path.GetDirectoryName(fullPath) ?? fullPath;
						SelectMainTab("PackTabItem");
						return true;
					default:
						GetRequiredControl<TextBox>("UnpackInputTextBox").Text = fullPath;
						SelectMainTab("ExploreTabItem");
						return true;
				}
			}

			if (ext is ".mdl")
			{
				switch (dropMdlActionIndex)
				{
					case 1:
						GetRequiredControl<TextBox>("ViewMdlTextBox").Text = fullPath;
						SelectMainTab("ViewTabItem");
						return true;
					case 2:
						GetRequiredControl<TextBox>("InspectPathTextBox").Text = fullPath;
						SelectMainTab("InspectTabItem");
						return true;
					default:
						GetRequiredControl<TextBox>("DecompileMdlTextBox").Text = fullPath;
						SelectMainTab("DecompileTabItem");
						return true;
				}
			}

			if (ext is ".qc")
			{
				switch (dropQcActionIndex)
				{
					case 1:
						GetRequiredControl<TextBox>("ViewMdlTextBox").Text = fullPath;
						SelectMainTab("ViewTabItem");
						return true;
					case 2:
						GetRequiredControl<TextBox>("InspectPathTextBox").Text = fullPath;
						SelectMainTab("InspectTabItem");
						return true;
					default:
						GetRequiredControl<TextBox>("CompileQcTextBox").Text = fullPath;
						SelectMainTab("CompileTabItem");
						return true;
				}
			}

			GetRequiredControl<TextBox>("InspectPathTextBox").Text = fullPath;
			SelectMainTab("InspectTabItem");
			return true;
		}

		if (Directory.Exists(fullPath))
		{
			if (dropFolderActionIndex == 1)
			{
				GetRequiredControl<TextBox>("InspectPathTextBox").Text = fullPath;
				SelectMainTab("InspectTabItem");
				return true;
			}

			GetRequiredControl<TextBox>("PackInputTextBox").Text = fullPath;
			SelectMainTab("PackTabItem");
			return true;
		}

		return false;
	}

	private void ProcessActivationArgs(IEnumerable<string>? args)
	{
		if (args is null)
		{
			return;
		}

		foreach (var arg in args)
		{
			if (string.IsNullOrWhiteSpace(arg))
			{
				continue;
			}

			var normalized = arg.Trim().Trim('"');
			try
			{
				if (TryRoutePathToTab(normalized))
				{
					return;
				}
			}
			catch
			{
				// Ignore malformed args; keep scanning remaining ones.
			}
		}
	}

	internal void HandleStartupArgs(string[] args)
	{
		ProcessActivationArgs(args);
	}

	internal void HandleActivationArgsFromIpc(string[] args)
	{
		Dispatcher.UIThread.Post(() =>
		{
			BringToFrontFromIpc();
			ProcessActivationArgs(args);
		});
	}

	private void EnableFileDrop(string textBoxName)
	{
		var textBox = GetRequiredControl<TextBox>(textBoxName);
		DragDrop.SetAllowDrop(textBox, true);
		textBox.Tag = "file";
		textBox.AddHandler(DragDrop.DragOverEvent, OnPathDragOver);
		textBox.AddHandler(DragDrop.DropEvent, OnPathDrop);
	}

	private void EnableFolderDrop(string textBoxName)
	{
		var textBox = GetRequiredControl<TextBox>(textBoxName);
		DragDrop.SetAllowDrop(textBox, true);
		textBox.Tag = "folder";
		textBox.AddHandler(DragDrop.DragOverEvent, OnPathDragOver);
		textBox.AddHandler(DragDrop.DropEvent, OnPathDrop);
	}

	private void EnableFileOrFolderDrop(string textBoxName)
	{
		var textBox = GetRequiredControl<TextBox>(textBoxName);
		DragDrop.SetAllowDrop(textBox, true);
		textBox.Tag = "fileOrFolder";
		textBox.AddHandler(DragDrop.DragOverEvent, OnPathDragOver);
		textBox.AddHandler(DragDrop.DropEvent, OnPathDrop);
	}

	private void OnPathDragOver(object? sender, DragEventArgs e)
	{
		if (sender is not TextBox textBox)
		{
			return;
		}

		var tag = textBox.Tag?.ToString();

		var path = TryGetFirstDroppedPath(e);
		if (string.IsNullOrWhiteSpace(path))
		{
			e.DragEffects = DragDropEffects.None;
			e.Handled = true;
			return;
		}

		var ok = tag switch
		{
			"folder" => Directory.Exists(path) || File.Exists(path),
			"fileOrFolder" => Directory.Exists(path) || File.Exists(path),
			_ => File.Exists(path)
		};
		e.DragEffects = ok ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;
	}

	private async void OnPathDrop(object? sender, DragEventArgs e)
	{
		if (sender is not TextBox textBox)
		{
			return;
		}

		var path = await TryGetFirstDroppedPathAsync(e);
		if (string.IsNullOrWhiteSpace(path))
		{
			return;
		}

			var tag = textBox.Tag?.ToString();
			if (tag == "folder")
			{
				if (Directory.Exists(path))
				{
					textBox.Text = path;
					e.Handled = true;
					return;
				}

				if (File.Exists(path))
				{
					textBox.Text = Path.GetDirectoryName(path) ?? path;
					e.Handled = true;
					return;
				}

				return;
			}

			if (tag == "fileOrFolder")
			{
				if (Directory.Exists(path) || File.Exists(path))
				{
					textBox.Text = path;
					e.Handled = true;
				}

				return;
			}

			if (File.Exists(path))
			{
				textBox.Text = path;
				e.Handled = true;
			}
	}

	private async Task<string?> TryGetFirstDroppedPathAsync(DragEventArgs e)
	{
		var path = TryGetFirstDroppedPath(e);
		if (!string.IsNullOrWhiteSpace(path))
		{
			return path;
		}

		try
		{
			if (e.DataTransfer is IAsyncDataTransfer asyncData)
			{
				var files = await asyncData.TryGetFilesAsync().ConfigureAwait(false);
				if (files is not null)
				{
					foreach (var file in files)
					{
						var p = file?.TryGetLocalPath();
						if (!string.IsNullOrWhiteSpace(p))
						{
							return p;
						}
					}
				}

				var text = await asyncData.TryGetTextAsync().ConfigureAwait(false);
				if (!string.IsNullOrWhiteSpace(text))
				{
					var first = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
					var p = NormalizeDroppedPath(first);
					if (!string.IsNullOrWhiteSpace(p))
					{
						return p;
					}
				}
			}
		}
		catch
		{
			// best-effort
		}

		return null;
	}

	private static string? TryGetFirstDroppedPath(DragEventArgs e)
	{
		try
		{
			var data = e.DataTransfer;
			if (data is null)
			{
				return null;
			}

			// Preferred: file list provided by platform (covers KDE/Nautilus/Explorer/Win/Mac).
			var storageFiles = data.TryGetFiles();
			if (storageFiles is not null)
			{
				foreach (var file in storageFiles)
				{
					var path = file?.TryGetLocalPath();
					if (!string.IsNullOrWhiteSpace(path))
					{
						return path;
					}
				}
			}

			// Fallback: text/uri-list or plain text path.
			var text = data.TryGetText();
			if (!string.IsNullOrWhiteSpace(text))
			{
				var first = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
				var path = NormalizeDroppedPath(first);
				if (!string.IsNullOrWhiteSpace(path))
				{
					return path;
				}
			}
		}
		catch
		{
			// Ignore drag/drop probing failures.
		}

		return null;
	}

	private static string? NormalizeDroppedPath(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return null;
		}

		try
		{
			if (raw.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
			{
				var uri = new Uri(raw);
				if (uri.IsFile)
				{
					return uri.LocalPath;
				}
			}

			if (Path.IsPathRooted(raw))
			{
				return Path.GetFullPath(raw);
			}
		}
		catch
		{
			// Ignore and let caller continue probing.
		}

		return null;
	}
}
