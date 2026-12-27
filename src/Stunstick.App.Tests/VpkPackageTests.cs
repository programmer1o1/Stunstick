using System.Text;
using Stunstick.App.Pack;
using Stunstick.App.Unpack;
using Stunstick.Core;
using static Stunstick.App.Tests.TestWorkspace;

namespace Stunstick.App.Tests;

public class VpkPackageTests
{
	private static readonly Dictionary<string, byte[]> SampleFiles = new()
	{
		["root.txt"] = "root"u8.ToArray(),
		["empty.cfg"] = [],
		["materials/models/a.vmt"] = "\"VertexLitGeneric\"{}"u8.ToArray(),
		["materials/models/a.vtf"] = Bytes(300_000, seed: 1),
		["models/props/a.dx90.vtx"] = Bytes(4_097, seed: 2),
		["models/props/a.mdl"] = Bytes(1_000, seed: 3)
	};

	public static TheoryData<string, uint, bool, int, bool> RoundTripModes()
	{
		var data = new TheoryData<string, uint, bool, int, bool>();
		foreach (var extension in new[] { ".vpk", ".fpx" })
		foreach (var (version, md5) in new[] { (1u, false), (2u, false), (2u, true) })
		foreach (var preload in new[] { 0, 1_000 })
		foreach (var multiFile in new[] { false, true })
		{
			data.Add(extension, version, md5, preload, multiFile);
		}

		return data;
	}

	[Theory]
	[MemberData(nameof(RoundTripModes))]
	public async Task RoundTrip_PreservesEveryFile(string extension, uint version, bool md5, int preload, bool multiFile)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out", (extension == ".fpx" ? "pak01_fdr" : "pak01_dir") + extension);

		await app.PackAsync(
			new PackRequest(workspace.WriteTree("in", SampleFiles), package, MultiFile: multiFile, PreloadBytes: preload, VpkVersion: version, IncludeMd5Sections: md5),
			CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted"), VerifyCrc32: true, VerifyMd5: true), CancellationToken.None);

		AssertSameFiles(SampleFiles, workspace.PathOf("extracted"));
		var listed = await app.ListPackageEntriesAsync(package, CancellationToken.None);
		Assert.Equal(SampleFiles.Sum(f => (long)f.Value.Length), listed.Sum(e => e.SizeBytes));
	}

	[Fact]
	public async Task PackAndUnpack_WorkWithBareFileNames()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]> { ["sound/a.wav"] = Bytes(3000, seed: 1), ["sound/b.wav"] = Bytes(3000, seed: 2) };
		var input = workspace.WriteTree("in", files);
		var name = $"bare{Guid.NewGuid():N}"; // in the current folder, where someone who uses the command line would be
		try
		{
			await app.PackAsync(new PackRequest(input, $"{name}_dir.vpk", MultiFile: true, MaxArchiveSizeBytes: 3000), CancellationToken.None);
			await app.UnpackAsync(new UnpackRequest($"{name}_dir.vpk", workspace.PathOf("out"), VerifyCrc32: true), CancellationToken.None);

			AssertSameFiles(files, workspace.PathOf("out"));
			Assert.Equal(2, (await app.ListPackageEntriesAsync($"{name}_dir.vpk", CancellationToken.None)).Count);
		}
		finally
		{
			foreach (var file in Directory.GetFiles(Environment.CurrentDirectory, name + "*"))
			{
				File.Delete(file);
			}
		}
	}

	[Fact]
	public async Task MultiFile_SplitsArchivesWithinTheSizeLimit()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = Enumerable.Range(0, 7).ToDictionary(i => $"data/{i}.bin", i => Bytes(400, seed: i));
		var package = workspace.PathOf("out", "pak01_dir.vpk");

		await app.PackAsync(new PackRequest(workspace.WriteTree("in", files), package, MultiFile: true, MaxArchiveSizeBytes: 1_000), CancellationToken.None);

		var archives = Directory.GetFiles(workspace.PathOf("out"), "pak01_0*.vpk");
		Assert.Equal(4, archives.Length);
		Assert.All(archives, path => Assert.InRange(new FileInfo(path).Length, 1, 1_000));

		// Opening a numbered archive should find the directory file next to it.
		await app.UnpackAsync(new UnpackRequest(workspace.PathOf("out", "pak01_002.vpk"), workspace.PathOf("extracted"), VerifyCrc32: true), CancellationToken.None);
		AssertSameFiles(files, workspace.PathOf("extracted"));
	}

	[Fact]
	public async Task MultiFile_GivesAFileAboveTheSizeLimitItsOwnArchive()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]> { ["a.bin"] = Bytes(400, 1), ["b.bin"] = Bytes(2_500, 2), ["c.bin"] = Bytes(400, 3) };
		var package = workspace.PathOf("out", "pak01_dir.vpk");

		await app.PackAsync(new PackRequest(workspace.WriteTree("in", files), package, MultiFile: true, MaxArchiveSizeBytes: 1_000), CancellationToken.None);

		var lengths = Directory.GetFiles(workspace.PathOf("out"), "pak01_0*.vpk").Order(StringComparer.Ordinal).Select(path => new FileInfo(path).Length);
		Assert.Equal([400, 2_500, 400], lengths);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted"), VerifyCrc32: true), CancellationToken.None);
		AssertSameFiles(files, workspace.PathOf("extracted"));
	}

	[Fact]
	public async Task Pack_SkipsOperatingSystemMetadata()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var input = workspace.WriteTree("in", new Dictionary<string, byte[]>
		{
			[".DS_Store"] = [1],
			["models/.DS_Store"] = [1],
			["models/Thumbs.db"] = [1],
			["models/desktop.ini"] = [1],
			["models/._a.mdl"] = [1],
			["models/a.mdl"] = [2]
		});

		var package = workspace.PathOf("out.vpk");
		await app.PackAsync(new PackRequest(input, package), CancellationToken.None);

		Assert.Equal(["models/a.mdl"], (await app.ListPackageEntriesAsync(package, CancellationToken.None)).Select(e => e.RelativePath));
	}

	[Fact]
	public async Task RoundTrip_PreservesNamesWithoutExtensionsAndNonEnglishNames()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var files = new Dictionary<string, byte[]>
		{
			["LICENSE"] = [1],
			["docs/README"] = [2],
			["docs/.hidden"] = [3],
			["sound/русский.wav"] = [4],
			["materials/模型.vmt"] = [5],
			["materials/木箱.vmt"] = [6]
		};

		var package = workspace.PathOf("out.vpk");
		await app.PackAsync(new PackRequest(workspace.WriteTree("in", files), package), CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted"), VerifyCrc32: true), CancellationToken.None);

		AssertSameFiles(files, workspace.PathOf("extracted"));
	}

	[Fact]
	public async Task Unpack_ReadsExtensionlessFilesTheWayValveStoresThem()
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("valve.vpk");
		File.WriteAllBytes(package, BuildVpk(" ", " ", "LICENSE", "text"u8.ToArray()));

		Assert.Equal("LICENSE", Assert.Single(await CreateApplication().ListPackageEntriesAsync(package, CancellationToken.None)).RelativePath);
	}

	[Fact]
	public async Task Unpack_TreatsBackslashesAsFolders()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("windows.vpk");
		File.WriteAllBytes(package, BuildVpk("txt", @"docs\guide", "a", "text"u8.ToArray()));

		var entry = Assert.Single(await app.ListPackageEntriesAsync(package, CancellationToken.None));
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("picked"), OnlyPaths: [entry.RelativePath]), CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("flat"), KeepFullPath: false), CancellationToken.None);

		Assert.Equal(["docs/guide/a.txt"], ReadTree(workspace.PathOf("picked")).Keys);
		Assert.Equal(["a.txt"], ReadTree(workspace.PathOf("flat")).Keys);
	}

	[Fact]
	public async Task Unpack_WithAnEmptySelectionWritesNothing()
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("some.vpk");
		File.WriteAllBytes(package, BuildVpk("txt", "docs", "a", "text"u8.ToArray()));
		var output = Directory.CreateDirectory(workspace.PathOf("none")).FullName;

		await CreateApplication().UnpackAsync(new UnpackRequest(package, output, OnlyPaths: []), CancellationToken.None);

		Assert.Empty(ReadTree(output));
	}

	[Theory]
	[InlineData("../..")]
	[InlineData(@"..\..")]
	[InlineData("a/../../..")]
	public async Task Unpack_RefusesToWriteOutsideTheOutputFolder(string directory)
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("evil.vpk");
		File.WriteAllBytes(package, BuildVpk("txt", directory, "escaped", [1]));

		await Assert.ThrowsAsync<InvalidDataException>(() =>
			CreateApplication().UnpackAsync(new UnpackRequest(package, workspace.PathOf("x", "y", "out")), CancellationToken.None));

		Assert.Empty(Directory.GetFiles(workspace.PathOf(), "escaped*", SearchOption.AllDirectories));
	}

	[Fact]
	public async Task Unpack_CorruptEntryDoesNotReplaceAnExistingFile()
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out.vpk");
		await app.PackAsync(new PackRequest(workspace.WriteTree("in", new Dictionary<string, byte[]> { ["a.txt"] = Bytes(500, seed: 1) }), package), CancellationToken.None);
		var bytes = File.ReadAllBytes(package);
		bytes[^1] ^= 0xFF;
		File.WriteAllBytes(package, bytes);
		var existing = new Dictionary<string, byte[]> { ["a.txt"] = "good copy"u8.ToArray() };
		var output = workspace.WriteTree("extracted", existing);

		var error = await Assert.ThrowsAsync<InvalidDataException>(() => app.UnpackAsync(new UnpackRequest(package, output, VerifyCrc32: true), CancellationToken.None));

		Assert.Contains("CRC32 mismatch", error.Message);
		AssertSameFiles(existing, output);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Unpack_Md5CheckDetectsTampering(bool multiFile)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("out", "pak01_dir.vpk");
		await app.PackAsync(new PackRequest(workspace.WriteTree("in", SampleFiles), package, MultiFile: multiFile, VpkVersion: 2, IncludeMd5Sections: true), CancellationToken.None);

		var target = multiFile ? workspace.PathOf("out", "pak01_000.vpk") : package;
		var bytes = File.ReadAllBytes(target);
		bytes[bytes.Length / 2] ^= 0xFF;
		File.WriteAllBytes(target, bytes);

		var error = await Assert.ThrowsAsync<InvalidDataException>(() => app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("extracted"), VerifyMd5: true), CancellationToken.None));
		Assert.Contains("MD5 mismatch", error.Message);
	}

	[Fact]
	public async Task Unpack_RejectsImpossibleDirectorySize()
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("truncated.vpk");
		var bytes = BuildVpk("txt", " ", "a", [1]);
		BitConverter.GetBytes(int.MaxValue).CopyTo(bytes, 8);
		File.WriteAllBytes(package, bytes);

		await Assert.ThrowsAsync<InvalidDataException>(() => CreateApplication().ListPackageEntriesAsync(package, CancellationToken.None));
	}

	[Theory]
	[InlineData(false, 1, false)]
	[InlineData(false, 2, true)]
	[InlineData(true, 1, false)]
	[InlineData(true, 2, true)]
	public async Task CanceledPack_LeavesThePreviousPackageUsable(bool multiFile, uint version, bool md5)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var before = new Dictionary<string, byte[]> { ["a.txt"] = Bytes(900, seed: 1), ["b.txt"] = Bytes(900, seed: 2) };
		var after = new Dictionary<string, byte[]> { ["a.txt"] = Bytes(800, seed: 3), ["b.txt"] = Bytes(700, seed: 4) };
		var package = workspace.PathOf("out", "pak01_dir.vpk");
		PackRequest Request(string input) => new(input, package, MultiFile: multiFile, MaxArchiveSizeBytes: 1_000, VpkVersion: version, IncludeMd5Sections: md5);
		var newInput = workspace.WriteTree("new", after);
		await app.PackAsync(Request(workspace.WriteTree("old", before)), CancellationToken.None);
		var originalFiles = Directory.GetFiles(workspace.PathOf("out")).Order().ToArray();

		var canceled = 0;
		for (var report = 1; ; report++)
		{
			using var source = new CancellationTokenSource();
			try
			{
				await app.PackAsync(Request(newInput) with { Progress = new CancelOnReport(source, report) }, source.Token);
				break;
			}
			catch (OperationCanceledException)
			{
				canceled++;
			}

			Assert.Equal(originalFiles, Directory.GetFiles(workspace.PathOf("out")).Order());
			var extracted = workspace.PathOf($"extracted{report}");
			await app.UnpackAsync(new UnpackRequest(package, extracted, VerifyCrc32: true, VerifyMd5: true), CancellationToken.None);
			AssertSameFiles(before, extracted);
		}

		Assert.True(canceled > 0);
	}

	/// <summary>Builds a one-file version 1 VPK by hand, so tests can use names our packer would never write.</summary>
	private static byte[] BuildVpk(string extension, string directory, string fileName, byte[] contents)
	{
		using var tree = new MemoryStream();
		using (var writer = new BinaryWriter(tree, Encoding.UTF8, leaveOpen: true))
		{
			foreach (var name in new[] { extension, directory, fileName })
			{
				writer.Write(Encoding.UTF8.GetBytes(name));
				writer.Write((byte)0);
			}

			writer.Write(Crc32.Compute(contents));
			writer.Write((ushort)0);
			writer.Write((ushort)0x7FFF);
			writer.Write(0u);
			writer.Write((uint)contents.Length);
			writer.Write((ushort)0xFFFF);
			writer.Write(new byte[3]);
		}

		return [.. BitConverter.GetBytes(0x55AA1234u), .. BitConverter.GetBytes(1u), .. BitConverter.GetBytes((uint)tree.Length), .. tree.ToArray(), .. contents];
	}
}
