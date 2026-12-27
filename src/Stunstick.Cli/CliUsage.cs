using Stunstick.App;
using System.Text.RegularExpressions;

namespace Stunstick.Cli;

/// <summary>The help text, which is also the list of commands and options that exist.</summary>
internal static class CliUsage
{
	private static readonly string[] Lines =
	[
		"stunstick decompile --mdl <pathOrFolder> --out <dir> [--recursive] [--mdl-version <n>] [--anims|--no-anims] [--anims-same-folder] [--declare-sequence-qci] [--vta] [--strip-smd-material-path] [--mixed-case-qc|--no-mixed-case-qc|--lowercase-qc] [--qc-group-qci] [--qc-skinfamily-multi-line] [--qc-texturegroup-all-materials] [--no-qc-definebones] [--non-valve-uv|--valve-uv] [--flat-output] [--prefix-mesh-with-model-name] [--stricter-format|--no-stricter-format] [--no-physics-indent] [--debug-info] [--no-qc] [--no-ref-smds] [--no-lods] [--no-physics] [--no-texture-bmps] [--no-vrd] [--log]",
		"stunstick unpack --in <path> --out <dir> [--verify] [--verify-md5] [--log]",
		"stunstick pack --in <dir> --out <path> [--multi-file] [--split-mb <mb>] [--preload-bytes <n>] [--vpk-version <1|2>] [--with-md5] [--vpk-tool <path>] [--gmad <path>] [--game <dir>] [--steam-appid <id>] [--steam-root <dir>] [--wine-prefix <dir>] [--wine <cmd>] [--opts <text>] [--gma-type <type>] [--gma-tags <csv>] [--ignore-whitelist-warnings] [--log]",
		"stunstick pack --batch --in <parentDir> --out <dir> [--type <vpk|fpx|gma>] [--multi-file] [--split-mb <mb>] [--preload-bytes <n>] [--vpk-version <1|2>] [--with-md5] [--vpk-tool <path>] [--gmad <path>] [--game <dir>] [--steam-appid <id>] [--steam-root <dir>] [--wine-prefix <dir>] [--wine <cmd>] [--opts <text>] [--gma-type <type>] [--gma-tags <csv>] [--ignore-whitelist-warnings] [--log]",
		"stunstick inspect <path> [--no-hash] [--mdl-version <n>]",
		"stunstick compile --qc <pathOrFolder> [--recursive] [--studiomdl <path>] [--game <dir>] [--steam-appid <id>] [--steam-root <dir>] [--wine-prefix <dir>] [--wine <cmd>] [--no-nop4] [--no-verbose] [--definebones] [--definebones-write-qci] [--definebones-qci <name>] [--definebones-overwrite-qci] [--definebones-modify-qc] [--opts <text>] [--copy-to <dir>] [--log]",
		"stunstick view --mdl <path> [--hlmv <path>] [--game <dir>] [--steam-appid <id>] [--steam-root <dir>] [--wine-prefix <dir>] [--wine <cmd>] [--replacement]",
		"stunstick download --id <idOrLink> --out <dir> [--appid <id>] [--steam-root <dir>] [--with-title] [--no-id] [--fetch-details] [--append-updated] [--keep-spaces] [--no-convert] [--overwrite] [--steamworks] [--steampipe <path>] [--steamcmd-fallback] [--steamcmd <path>] [--steamcmd-user <name>] [--steamcmd-install <dir>]",
		"stunstick publish --appid <id> --content <path> --preview <file> --title <text> --description <text> --change-note <text> [--published-id <id>] [--visibility <public|friends|private|unlisted>] [--tags <csv>] [--content-type <text>] [--content-tags <csv>] [--extra-preview <file>]... [--remove-preview <index>]... [--pack-vpk] [--steamworks] [--steampipe <path>] [--steamcmd-user <name>] [--vdf <path>] [--steamcmd <path>]",
		"stunstick delete --appid <id> --published-id <id> [--steampipe <path>]",
		"stunstick workshop list --appid <id> [--page <n>] [--steampipe <path>]",
		"stunstick workshop quota --appid <id> [--steampipe <path>]",
		"stunstick steam list [--steam-root <dir>]"
	];

	private static readonly string[] Notes =
	[
		"  - On macOS/Linux, .exe tools run via Wine by default; native binaries are used when available.",
		"  - Packing to .gma uses the built-in GMA writer (requires addon.json). Pass --gmad or --opts to run external GMAD instead.",
		"  - Unpack supports .vpk/.fpx/.gma/.apk/.hfs. --verify-md5 applies to VPK v2 MD5 sections only.",
		"  - Decompile writes QC + SMDs when matching .vvd/.vtx files exist next to the .mdl (or are embedded in v53 MDLs).",
		"  - Workshop download uses local cache when available; on cache miss it will try web download (Steam file_url) and optionally Steamworks (--steamworks) or SteamCMD (--steamcmd-fallback)."
	];

	/// <summary>Writes the help for one command, or for all of them when there is no such command.</summary>
	public static void Print(TextWriter writer, string? command = null)
	{
		var lines = GetLines(command);
		var isCommand = lines.Length > 0;
		if (!isCommand)
		{
			lines = Lines;
			writer.WriteLine($"Stunstick {AppInfo.Version}");
			writer.WriteLine(AppInfo.Credit);
			writer.WriteLine();
		}

		writer.WriteLine("Usage:");
		foreach (var line in lines)
		{
			writer.WriteLine("  " + line);
		}

		if (!isCommand)
		{
			writer.WriteLine("  stunstick <command> --help");
			writer.WriteLine("  stunstick --version");
			writer.WriteLine();
			writer.WriteLine("Notes:");
			foreach (var note in Notes)
			{
				writer.WriteLine(note);
			}
		}
	}

	public static bool IsCommand(string command) => GetLines(command).Length > 0;

	/// <summary>Finds options that the command would ignore, which are usually spelling mistakes.</summary>
	public static IReadOnlyList<string> FindUnknownOptions(string[] args)
	{
		var known = GetLines(args.FirstOrDefault())
			.SelectMany(line => Regex.Matches(line, "--[a-z0-9-]+").Select(match => match.Value))
			.ToHashSet(StringComparer.Ordinal);

		return args.Where(arg => arg.StartsWith("--", StringComparison.Ordinal) && !known.Contains(arg)).Distinct().ToArray();
	}

	private static string[] GetLines(string? command) =>
		Lines.Where(line => line.Split(' ')[1] == command).ToArray();
}
