using Stunstick.App.Progress;
using Stunstick.App.Toolchain;

namespace Stunstick.App.Tests;

/// <summary>A temporary folder that is removed when the test ends.</summary>
internal sealed class TestWorkspace : IDisposable
{
	private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("stunstick-tests-");

	public static StunstickApplication CreateApplication() => new(new ToolchainLauncher(new SystemProcessLauncher()));

	public string PathOf(params string[] parts) => Path.Combine([root.FullName, .. parts]);

	/// <summary>Writes files under a folder of the workspace and returns that folder.</summary>
	public string WriteTree(string folder, IReadOnlyDictionary<string, byte[]> files)
	{
		var directory = Directory.CreateDirectory(PathOf(folder)).FullName;
		foreach (var (relativePath, contents) in files)
		{
			var path = Path.Combine(directory, relativePath);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, contents);
		}

		return directory;
	}

	public static SortedDictionary<string, byte[]> ReadTree(string directory)
	{
		var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
		foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
		{
			files.Add(Path.GetRelativePath(directory, path).Replace('\\', '/'), File.ReadAllBytes(path));
		}

		return files;
	}

	public static void AssertSameFiles(IReadOnlyDictionary<string, byte[]> expected, string actualDirectory)
	{
		var actual = ReadTree(actualDirectory);
		Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys);
		foreach (var (path, contents) in expected)
		{
			Assert.True(contents.AsSpan().SequenceEqual(actual[path]), $"Contents differ: {path}");
		}
	}

	public static byte[] Bytes(int length, int seed)
	{
		var bytes = new byte[length];
		new Random(seed).NextBytes(bytes);
		return bytes;
	}

	public void Dispose() => root.Delete(recursive: true);
}

/// <summary>Cancels a token when the given number of progress reports has arrived.</summary>
internal sealed class CancelOnReport(CancellationTokenSource source, int reportNumber) : IProgress<StunstickProgress>
{
	private int count;

	public void Report(StunstickProgress value)
	{
		if (Interlocked.Increment(ref count) == reportNumber)
		{
			source.Cancel();
		}
	}
}
