using System.Text;
using System.Text.Json;
using Stunstick.App.Pack;
using Stunstick.App.Unpack;
using Stunstick.App.Workshop;
using Stunstick.Core;
using static Stunstick.App.Tests.TestWorkspace;

namespace Stunstick.App.Tests;

public class GmaPackageTests
{
	private static byte[] AddonJson(string extra = "") =>
		Encoding.UTF8.GetBytes($$"""{ "title": "Крейт", "description": "A \"crate\"", "author": "me", "type": "Model", "tags": ["Fun", "build"]{{extra}} }""");

	[Fact]
	public async Task RoundTrip_PreservesEveryFile()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]>
		{
			["lua/autorun/a.lua"] = "print('hi')"u8.ToArray(),
			["materials/a.vtf"] = Bytes(300_000, seed: 1),
			["models/a.dx90.vtx"] = Bytes(4_097, seed: 2),
			["sound/русский.wav"] = [1],
			["materials/木箱.vmt"] = [2]
		};
		var package = workspace.PathOf("out.gma");

		await app.PackAsync(new PackRequest(workspace.WriteTree("in", new Dictionary<string, byte[]>(files) { ["addon.json"] = AddonJson() }), package), CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted"), VerifyCrc32: true), CancellationToken.None);

		AssertSameFiles(files, workspace.PathOf("extracted"));
	}

	[Fact]
	public async Task Pack_MatchesTheLayoutWrittenByGmad()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.json"] = AddonJson(), ["Models/Props/Crate.MDL"] = [1, 2, 3] });

		await app.PackAsync(new PackRequest(input, package), CancellationToken.None);

		var bytes = File.ReadAllBytes(package);
		using var reader = new BinaryReader(new MemoryStream(bytes));
		Assert.Equal("GMAD\u0003"u8.ToArray(), reader.ReadBytes(5));
		reader.ReadBytes(16); // Steam ID and timestamp
		Assert.Equal(0, reader.ReadByte()); // required content
		Assert.Equal("Крейт", ReadString(reader));

		// gmad stores the description, type, and tags together as JSON, in lower case.
		using var description = JsonDocument.Parse(ReadString(reader));
		Assert.Equal("A \"crate\"", description.RootElement.GetProperty("description").GetString());
		Assert.Equal("model", description.RootElement.GetProperty("type").GetString());
		Assert.Equal(["fun", "build"], description.RootElement.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));

		ReadString(reader); // author
		reader.ReadInt32(); // addon version
		Assert.Equal(1u, reader.ReadUInt32());
		Assert.Equal("models/props/crate.mdl", ReadString(reader)); // the game looks files up in lower case
		Assert.Equal(3L, reader.ReadInt64());
		Assert.Equal(Crc32.Compute([1, 2, 3]), reader.ReadUInt32());
		Assert.Equal(0u, reader.ReadUInt32());
		Assert.Equal(new byte[] { 1, 2, 3 }, reader.ReadBytes(3));

		// A checksum of everything before it ends the file.
		Assert.Equal(Crc32.Compute(bytes.AsSpan(0, bytes.Length - 4)), reader.ReadUInt32());
		Assert.Equal(bytes.Length, reader.BaseStream.Position);
	}

	[Fact]
	public async Task Pack_FillsInMissingDetailsLikeGmad()
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.json"] = """{ "title": "Crate", "type": "model", "tags": [] }"""u8.ToArray(), ["a.lua"] = [1] });

		await CreateApplication().PackAsync(new PackRequest(input, package), CancellationToken.None);

		using var reader = new BinaryReader(File.OpenRead(package));
		reader.ReadBytes(22); // everything before the title
		Assert.Equal("Crate", ReadString(reader));
		using var description = JsonDocument.Parse(ReadString(reader));
		Assert.Equal("Description", description.RootElement.GetProperty("description").GetString());
		Assert.Equal("Author Name", ReadString(reader));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Pack_WarnsAboutFilesGmadRefuses(bool ignoreWarnings)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]>
		{
			["Models/a.dx90.VTX"] = [1],
			["models/a.sw.vtx"] = [2],
			["gamemodes/mine/mine.txt"] = [3],
			["gamemodes/mine/docs/notes.txt"] = [4],
			["readme.txt"] = [5]
		};
		var warnings = new List<string>();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]>(files) { ["addon.json"] = AddonJson() });

		await app.PackAsync(new PackRequest(input, package, IgnoreWhitelistWarnings: ignoreWarnings, ReportWarning: warnings.Add), CancellationToken.None);

		// The files are still packed: the game can load a local addon that the Workshop tool refuses.
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted")), CancellationToken.None);
		Assert.Equal(files.Count, Directory.GetFiles(workspace.PathOf("extracted"), "*", SearchOption.AllDirectories).Length);
		if (ignoreWarnings)
		{
			Assert.Empty(warnings);
			return;
		}

		var warning = Assert.Single(warnings);
		Assert.Contains("gamemodes/mine/docs/notes.txt, models/a.sw.vtx, readme.txt", warning);
		Assert.DoesNotContain("dx90", warning);
		Assert.DoesNotContain("mine.txt", warning);
	}

	[Fact]
	public void CreatedAddonJson_HasATypeAndEveryDetail()
	{
		using var defaults = JsonDocument.Parse(GmaAddonJson.Create("Crate"));
		Assert.Equal("ServerContent", defaults.RootElement.GetProperty("type").GetString());

		using var full = JsonDocument.Parse(GmaAddonJson.Create("Ящик \"A\"", " MODEL ", "A crate", "me", 3, ["fun", "build"], ["*.psd"]));
		var root = full.RootElement;
		Assert.Equal("Ящик \"A\"", root.GetProperty("title").GetString());
		Assert.Equal("model", root.GetProperty("type").GetString());
		Assert.Equal("A crate", root.GetProperty("description").GetString());
		Assert.Equal("me", root.GetProperty("author").GetString());
		Assert.Equal(3, root.GetProperty("version").GetInt32());
		Assert.Equal(["fun", "build"], root.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()));
		Assert.Equal(["*.psd"], root.GetProperty("ignore").EnumerateArray().Select(pattern => pattern.GetString()));

		Assert.Throws<InvalidDataException>(() => GmaAddonJson.Create("Crate", "prop"));
	}

	[Fact]
	public async Task CreatedAddonJson_KeepsItsTypeWhenPacked()
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.json"] = Encoding.UTF8.GetBytes(GmaAddonJson.Create("Crate", "entity")), ["lua/a.lua"] = [1] });

		await CreateApplication().PackAsync(new PackRequest(input, package), CancellationToken.None);

		Assert.Equal("entity", ReadInfo(package).GetProperty("type").GetString());
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Pack_WarnsAboutEmptyFiles(bool ignoreWhitelistWarnings)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]> { ["lua/a.lua"] = [1], ["lua/Empty.lua"] = [], ["materials/empty.vmt"] = [] };
		var warnings = new List<string>();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]>(files) { ["addon.json"] = AddonJson(""", "ignore": ["*.tmp"]"""), ["ignored.tmp"] = [] });

		await app.PackAsync(new PackRequest(input, package, IgnoreWhitelistWarnings: ignoreWhitelistWarnings, ReportWarning: warnings.Add), CancellationToken.None);

		// GMAD refuses empty files whether or not its whitelist is being ignored.
		var warning = Assert.Single(warnings);
		Assert.Contains("empty", warning);
		Assert.EndsWith(": lua/empty.lua, materials/empty.vmt", warning);

		// They are still packed.
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted")), CancellationToken.None);
		Assert.Equal(["lua/a.lua", "lua/empty.lua", "materials/empty.vmt"], ReadTree(workspace.PathOf("extracted")).Keys);
	}

	[Theory]
	[InlineData("""[]""")]
	[InlineData("""["Fun", "build"]""")]
	[InlineData("""["fun", "Props"]""", "\"Props\" is not supported")]
	[InlineData("""["props", "crate"]""", "\"props\", \"crate\" are not supported")]
	[InlineData("""["fun", "build", "water"]""", "there are 3 tags, but only 2 are allowed")]
	[InlineData("""["fun", "build", "props"]""", "\"props\" is not supported", "there are 3 tags, but only 2 are allowed")]
	public async Task Pack_WarnsAboutTagsGmadRefuses(string tags, params string[] problems)
	{
		using var workspace = new TestWorkspace();
		var warnings = new List<string>();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.json"] = Encoding.UTF8.GetBytes($$"""{ "title": "Crate", "type": "model", "tags": {{tags}} }"""), ["lua/a.lua"] = [1] });

		// Tags are not part of the whitelist, so ignoring whitelist warnings must not hide this one.
		await CreateApplication().PackAsync(new PackRequest(input, package, IgnoreWhitelistWarnings: true, ReportWarning: warnings.Add), CancellationToken.None);

		Assert.True(File.Exists(package));
		if (problems.Length == 0)
		{
			Assert.Empty(warnings);
			return;
		}

		var warning = Assert.Single(warnings);
		Assert.Contains($"addon.json: {string.Join("; ", problems)}.", warning);
		Assert.Contains("fun, roleplay, scenic, movie, realism, cartoon, water, comic, build", warning);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Publish_AcceptsEveryAddonType(bool hasAddonJson)
	{
		using var workspace = new TestWorkspace();
		var files = new Dictionary<string, byte[]> { ["lua/a.lua"] = [1] };
		if (hasAddonJson)
		{
			files["addon.json"] = """{ "title": "Crate", "tags": [] }"""u8.ToArray(); // no type, so the chosen one is added
		}

		var input = workspace.WriteTree("in", files);
		foreach (var type in GmaAddonJson.Types)
		{
			var request = new WorkshopPublishRequest(4000, input, "preview.jpg", "Crate", "A crate", "", ContentType: type, StageCleanPayload: true);
			var (payloadFolder, cleanupFolders) = await WorkshopPublisher.PrepareWorkshopPayloadFolderAsync(request, CancellationToken.None);
			try
			{
				Assert.Equal(type.ToLowerInvariant(), ReadInfo(Assert.Single(Directory.GetFiles(payloadFolder))).GetProperty("type").GetString());
			}
			finally
			{
				Directory.Delete(Assert.Single(cleanupFolders), recursive: true);
			}
		}
	}

	[Theory]
	[InlineData(4000u, "Invalid Garry's Mod addon type")]
	[InlineData(550u, "VPK version must be 1 or 2")]
	public async Task Publish_LeavesNoCopyBehindWhenPreparingFails(uint appId, string expectedError)
	{
		using var workspace = new TestWorkspace();
		var marker = $"{Guid.NewGuid():N}.lua";
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { [$"lua/{marker}"] = [1] });
		var request = new WorkshopPublishRequest(
			appId, input, "preview.jpg", "Crate", "A crate", "",
			ContentType: "nonsense", StageCleanPayload: true, PackToVpkBeforeUpload: true, VpkVersion: 3);

		var error = await Assert.ThrowsAnyAsync<Exception>(() => WorkshopPublisher.PrepareWorkshopPayloadFolderAsync(request, CancellationToken.None));
		Assert.Contains(expectedError, error.Message);

		var publishFolder = Path.Combine(Path.GetTempPath(), "Stunstick", "Workshop", "Publish");
		var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None };
		Assert.Empty(Directory.EnumerateFiles(publishFolder, marker, options));
	}

	[Fact]
	public async Task Pack_AppliesIgnorePatternsToFoldersAndSkipsMetadata()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out.gma");
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]>
		{
			["addon.json"] = AddonJson(""", "ignore": ["*.psd", "*.svn*", "source/"]"""),
			[".DS_Store"] = [1],
			[".git/config"] = [1],
			[".gitignore"] = [1],
			["models/.DS_Store"] = [1],
			["models/.svn/entries"] = [1],
			["models/a.mdl"] = [1],
			["models/a.psd"] = [1],
			["models/Thumbs.db"] = [1],
			["source/a.smd"] = [1]
		});

		await app.PackAsync(new PackRequest(input, package), CancellationToken.None);

		Assert.Equal(["models/a.mdl"], (await app.ListPackageEntriesAsync(package, CancellationToken.None)).Select(e => e.RelativePath));
	}

	[Fact]
	public async Task Pack_RejectsNamesThatDifferOnlyByCase()
	{
		using var workspace = new TestWorkspace();
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.json"] = AddonJson(), ["a.lua"] = [1], ["A.lua"] = [2] });
		if (Directory.GetFiles(input, "*.lua").Length < 2)
		{
			return; // This file system cannot hold both names.
		}

		await Assert.ThrowsAsync<InvalidDataException>(() => CreateApplication().PackAsync(new PackRequest(input, workspace.PathOf("out.gma")), CancellationToken.None));
	}

	[Fact]
	public async Task Unpack_TreatsBackslashesAsFolders()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("windows.gma");
		File.WriteAllBytes(package, BuildGma(@"lua\autorun\a.lua", [1]));

		var entry = Assert.Single(await app.ListPackageEntriesAsync(package, CancellationToken.None));
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("picked"), OnlyPaths: [entry.RelativePath]), CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("flat"), KeepFullPath: false), CancellationToken.None);

		Assert.Equal(["lua/autorun/a.lua"], ReadTree(workspace.PathOf("picked")).Keys);
		Assert.Equal(["a.lua"], ReadTree(workspace.PathOf("flat")).Keys);
	}

	[Theory]
	[InlineData("../../escaped.lua")]
	[InlineData(@"..\..\escaped.lua")]
	public async Task Unpack_RefusesToWriteOutsideTheOutputFolder(string entryPath)
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("evil.gma");
		File.WriteAllBytes(package, BuildGma(entryPath, [1]));

		await Assert.ThrowsAsync<InvalidDataException>(() => CreateApplication().UnpackAsync(new UnpackRequest(package, workspace.PathOf("x", "y", "out")), CancellationToken.None));

		Assert.Empty(Directory.GetFiles(workspace.PathOf(), "escaped*", SearchOption.AllDirectories));
	}

	[Fact]
	public async Task CanceledPack_LeavesThePreviousPackageUsable()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out", "addon.gma");
		var before = new Dictionary<string, byte[]> { ["a.lua"] = Bytes(900, seed: 1), ["b.lua"] = Bytes(900, seed: 2) };
		var newInput = workspace.WriteTree("new", new Dictionary<string, byte[]> { ["addon.json"] = AddonJson(), ["a.lua"] = Bytes(800, seed: 3), ["b.lua"] = Bytes(700, seed: 4) });
		await app.PackAsync(new PackRequest(workspace.WriteTree("old", new Dictionary<string, byte[]>(before) { ["addon.json"] = AddonJson() }), package), CancellationToken.None);

		var canceled = 0;
		for (var report = 1; ; report++)
		{
			using var source = new CancellationTokenSource();
			try
			{
				await app.PackAsync(new PackRequest(newInput, package, Progress: new CancelOnReport(source, report)), source.Token);
				break;
			}
			catch (OperationCanceledException)
			{
				canceled++;
			}

			Assert.Equal([package], Directory.GetFiles(workspace.PathOf("out")));
			var extracted = workspace.PathOf($"extracted{report}");
			await app.UnpackAsync(new UnpackRequest(package, extracted, VerifyCrc32: true), CancellationToken.None);
			AssertSameFiles(before, extracted);
		}

		Assert.True(canceled > 0);
	}

	/// <summary>Reads the JSON that a package keeps in its description field.</summary>
	private static JsonElement ReadInfo(string package)
	{
		using var reader = new BinaryReader(File.OpenRead(package));
		reader.ReadBytes(22); // everything before the title
		ReadString(reader);
		using var info = JsonDocument.Parse(ReadString(reader));
		return info.RootElement.Clone();
	}

	private static string ReadString(BinaryReader reader)
	{
		var bytes = new List<byte>();
		for (var value = reader.ReadByte(); value != 0; value = reader.ReadByte())
		{
			bytes.Add(value);
		}

		return Encoding.UTF8.GetString([.. bytes]);
	}

	private static byte[] BuildGma(string entryPath, byte[] contents)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		writer.Write("GMAD\u0003"u8);
		writer.Write(new byte[17]); // Steam ID, timestamp, required content
		writer.Write("title\0description\0author\0"u8);
		writer.Write(1);
		writer.Write(1u);
		writer.Write(Encoding.UTF8.GetBytes(entryPath));
		writer.Write((byte)0);
		writer.Write((long)contents.Length);
		writer.Write(Crc32.Compute(contents));
		writer.Write(0u);
		writer.Write(contents);
		return stream.ToArray();
	}
}
