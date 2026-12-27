using System.Reflection;
using System.Text;
using Stunstick.App.Unpack;
using Stunstick.Core;
using static Stunstick.App.Tests.TestWorkspace;

namespace Stunstick.App.Tests;

public class ApkAndHfsPackageTests
{
	private static readonly Dictionary<string, byte[]> Files = new()
	{
		["models/a.mdl"] = Bytes(5_000, seed: 1),
		["root.txt"] = "root"u8.ToArray()
	};

	[Theory]
	[InlineData(".apk")]
	[InlineData(".hfs")]
	public async Task Unpack_ExtractsEveryFile(string extension)
	{
		using var workspace = new TestWorkspace();
		var app = CreateApplication();
		var package = workspace.PathOf("package" + extension);
		File.WriteAllBytes(package, extension == ".apk" ? BuildApk(Files) : BuildHfs(Files));

		var entries = await app.ListPackageEntriesAsync(package, CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("all"), VerifyCrc32: true), CancellationToken.None);
		await app.UnpackAsync(new UnpackRequest(package, workspace.PathOf("one"), OnlyPaths: ["models/a.mdl"]), CancellationToken.None);

		Assert.Equal(Files.Select(f => (f.Key, (long)f.Value.Length)), entries.Select(e => (e.RelativePath, e.SizeBytes)));
		AssertSameFiles(Files, workspace.PathOf("all"));
		Assert.Equal(["models/a.mdl"], ReadTree(workspace.PathOf("one")).Keys);
	}

	[Theory]
	[InlineData(".apk")]
	[InlineData(".hfs")]
	public async Task Unpack_RefusesToWriteOutsideTheOutputFolder(string extension)
	{
		using var workspace = new TestWorkspace();
		var package = workspace.PathOf("evil" + extension);
		var files = new Dictionary<string, byte[]> { [@"..\..\escaped.txt"] = [1] };
		File.WriteAllBytes(package, extension == ".apk" ? BuildApk(files) : BuildHfs(files));

		await Assert.ThrowsAsync<InvalidDataException>(() => CreateApplication().UnpackAsync(new UnpackRequest(package, workspace.PathOf("x", "y", "out")), CancellationToken.None));

		Assert.Empty(Directory.GetFiles(workspace.PathOf(), "escaped*", SearchOption.AllDirectories));
	}

	[Fact]
	public void HfsKey_MatchesCrowbar()
	{
		Assert.Equal(4096, HfsKey.Length);
		Assert.Equal(0xF767661Bu, Crc32.Compute(HfsKey));
	}

	private static byte[] HfsKey { get; } = (byte[])typeof(HfsUnpacker).GetField("FileNameKey", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

	private static byte[] BuildApk(Dictionary<string, byte[]> files)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		writer.Write(0x00002357u);
		writer.Write(16u);
		writer.Write((uint)files.Count);
		writer.Write((uint)(16 + files.Values.Sum(f => f.Length)));
		foreach (var contents in files.Values)
		{
			writer.Write(contents);
		}

		var offset = 16u;
		foreach (var (path, contents) in files)
		{
			writer.Write((uint)path.Length);
			writer.Write(Encoding.ASCII.GetBytes(path));
			writer.Write((byte)0);
			writer.Write(offset);
			writer.Write((uint)contents.Length);
			writer.Write(0L);
			offset += (uint)contents.Length;
		}

		return stream.ToArray();
	}

	private static byte[] BuildHfs(Dictionary<string, byte[]> files)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		var localOffsets = new List<uint>();
		foreach (var (path, contents) in files)
		{
			localOffsets.Add((uint)stream.Position);
			writer.Write(0x02014648u);
			writer.Write(new byte[10]);
			writer.Write(Crc32.Compute(contents));
			writer.Write((uint)contents.Length);
			writer.Write((uint)contents.Length);
			writer.Write((ushort)path.Length);
			writer.Write((ushort)0);
			writer.Write(EncodeHfsName(path, stream.Position));
			writer.Write(contents);
		}

		var directoryOffset = (uint)stream.Position;
		foreach (var ((path, contents), localOffset) in files.Zip(localOffsets))
		{
			writer.Write(0x02014648u);
			writer.Write(new byte[12]);
			writer.Write(Crc32.Compute(contents));
			writer.Write((uint)contents.Length);
			writer.Write((uint)contents.Length);
			writer.Write((ushort)path.Length);
			writer.Write(new byte[12]);
			writer.Write(localOffset);
			writer.Write(EncodeHfsName(path, stream.Position));
		}

		var directorySize = (uint)stream.Position - directoryOffset;
		writer.Write(0x06054648u);
		writer.Write(new byte[6]);
		writer.Write((ushort)files.Count);
		writer.Write(directorySize);
		writer.Write(directoryOffset);
		writer.Write((ushort)0);
		return stream.ToArray();
	}

	/// <summary>HFS hides names by combining them with a repeating key, based on their position in the file.</summary>
	private static byte[] EncodeHfsName(string name, long position)
	{
		return Encoding.ASCII.GetBytes(name).Select((value, i) => (byte)(value ^ HfsKey[(position + i) % HfsKey.Length])).ToArray();
	}
}
