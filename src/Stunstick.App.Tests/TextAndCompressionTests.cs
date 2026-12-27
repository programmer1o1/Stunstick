using System.Text;
using Stunstick.App.Toolchain;
using Stunstick.App.Workshop;
using Stunstick.Core;
using Stunstick.Core.Compression;
using Stunstick.Core.Steam;

namespace Stunstick.App.Tests;

public class TextAndCompressionTests
{
	[Fact]
	public void Crc32_MatchesTheStandardCheckValue()
	{
		Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));
		Assert.Equal(0u, Crc32.Compute([]));
	}

	// Both fixtures come from Python's lzma module (FORMAT_ALONE), which marks the end instead of recording the size.
	private const string SmallLzma = "XQAAgAD//////////wAjk0QlzfyjhILxuJf7XiRa064LRqzZYi9+xDtV1s1z2ch5gojxEgs//9QtcAA=";

	private static readonly byte[] SmallLzmaContents = Encoding.ASCII.GetBytes("GMAD" + string.Concat(Enumerable.Repeat("stunstick lzma fixture ", 40)));

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Lzma_DecompressesWithAndWithoutARecordedSize(bool recordSize)
	{
		var compressed = Convert.FromBase64String(SmallLzma);
		if (recordSize)
		{
			BitConverter.GetBytes((long)SmallLzmaContents.Length).CopyTo(compressed, 5);
		}

		Assert.Equal(SmallLzmaContents, Decompress(compressed));
	}

	[Fact]
	public void Lzma_HandlesUnusualSettingsAndASmallWindow()
	{
		// lc=0, lp=2, pb=4, with a 4 KB window that the data wraps around several times.
		var compressed = Convert.FromBase64String(
			"xgAQAAD//////////wAzHIgm0zVNWaaOASLPDPa8JeeTyLh25LaDIWZFncfPbrliB3YA6M21YqUZkmSxIK3Ntoc9vPiCE4wsX0sXbnSvCEhxJ+ntmoNd9pnFj81ygmv4peF/CFi2QWagfu0LcGjxoY7zaJUFACMbxovZJ8adgam87vUzQ+UHHqbFcWA8GYc3xr/+OOhvfdaB7HbLIcIzMnOfeBxqkAcMbph9GTSKn1P0hKUI5UEBBA8ZmwpvuVWSY3/cvdi8OJwVlDg3hyd2LiLerU7GvgCWYdj9pepUfAPlj/crS1wbfaALsrAfeB7FpKMxhy4R3rK3MrfoId+fdcRm2iWp/P/yAOFHWQkMprKzzeRBeJtkr8l2A4QkERO0GLR2AohAL+oK+l/wGxQkGx6RCtGF9flDk7o67m0XF8UCoY7jwlg+t4HB41BXl7Kih6xssZsbdphB7YeZnn2Y25/GHfUURvDccFJoDax31FNq/LYb3tx0nB3JVD7/LpXjZ8xTBZJo5ph3VOkdggTwSuUEw7JnhwZNePwbw2Ucxa88Y/0+Uxv5LVhhsyZSJvJn0CYCL77Mpuq40lcDqjbvD5Avv1f6DKGjVjPuaj0lsDzC7qJxddXu2fxS5+VP4PKZC+XmzJGCR24v1gYpGNe8SduT1qGs7TwmZ+HYWTxiuMiabDqhf/1TEj4vGYKhhMgh967cWVDCnMeJoeH382QePzjulzz6EIQdeLKW7FwEg6lnPdf28M1EQYiNc0IvmzX7j2Aeh28H/RuCSO0Sd7sbG3qbo1PdiaLvPYIt3VIzDfp49vYbQRc6QGsLGy3M9k8I+5ldmZEr9WGoqYjjp3AuNGN7qOsaD3r8a6BO10zhtKYhyZNUgiTuJD+8KjSLZjnkJj8nVL5U3ZAy5w3Jfy4J11bomVRgLa3N7ohEfuBjDXS6zSHxP93gWedV+j6H9XCKuVKQChIBnh5UmfDWbMe7zd8aRFWY4bAAsev0wAyzv79nMT+IrOVzhAeZ9L/GcnEE21D2tTRiK7n9WgoakQaQcXAbsBKuToKsph55bYhG1NUNinkZhWsDDIt9yuwDnA6MjpgmTvH6JssWOcIMY7dt/VZ8R3ynMKXW2L/NX3BhOXpfkbuDKyzEuxYZPHerM9Fm2Z5sxUbP3r++GG3B2/J5wMZKAgruA6L0NXHdZdVM5hTp7KLAXvF8NTGW8r/XL+5MGLNRNG4swVP7n8qmYyAYcIgwMjipvQJ63wAdIi6LVXA7ptPUJb1Utm2/ByIsOVWb2RrLcwXQ5Kqb3gbu2sED5NKIlTJ4ZqiTJ0Qzr1Z/zkrzzUGcqy1+AssL7idqJgqOAvjcksH09L36/D/GFFBuENNG8WjftySqN+TFJW/BG+qq91Z6AXaIwMZZ161arYKjuLfENpKAlKoRPN6uB1mnjhplchc7da2obr/lcqknlLCP5VwC1GvbD/2ngzISugan/sniBIwNbzAy+lZ0/vGiQZH8yus4Y/N5U2IKkByL79jwM5br0F2TIQPMOWGe+bj1JLBTkEqbfrcu///4F2zk");
		var expected = string.Concat(Enumerable.Range(0, 1500).Select(i => $"frame {i % 37} bone {i * i % 11}\n"));

		Assert.Equal(expected, Encoding.ASCII.GetString(Decompress(compressed)));
	}

	[Fact]
	public void Lzma_RejectsTruncatedData()
	{
		Assert.Throws<EndOfStreamException>(() => Decompress(Convert.FromBase64String(SmallLzma)[..40]));
	}

	[Fact]
	public async Task WorkshopDownload_DecompressesLzmaAddons()
	{
		using var workspace = new TestWorkspace();
		var download = Path.Combine(workspace.WriteTree("in", new Dictionary<string, byte[]> { ["addon.lzma"] = Convert.FromBase64String(SmallLzma) }), "addon.lzma");

		var result = await WorkshopDownloader.MaybeConvertDownloadedFileAsync(DownloadRequest(workspace), 4000, download, CancellationToken.None);

		Assert.Equal(workspace.PathOf("in", "addon.gma"), result);
		TestWorkspace.AssertSameFiles(new Dictionary<string, byte[]> { ["addon.gma"] = SmallLzmaContents }, workspace.PathOf("in"));
	}

	[Theory]
	[InlineData(false, 0)] // an existing addon that may not be overwritten
	[InlineData(true, 30)] // a damaged download
	public async Task WorkshopDownload_KeepsExistingFilesWhenItCannotDecompress(bool overwrite, int missingBytes)
	{
		using var workspace = new TestWorkspace();
		var files = new Dictionary<string, byte[]>
		{
			["addon.gma"] = "existing addon"u8.ToArray(),
			["addon.lzma"] = Convert.FromBase64String(SmallLzma)[..^missingBytes]
		};
		var download = Path.Combine(workspace.WriteTree("in", files), "addon.lzma");

		var result = await WorkshopDownloader.MaybeConvertDownloadedFileAsync(DownloadRequest(workspace) with { OverwriteExisting = overwrite }, 4000, download, CancellationToken.None);

		Assert.Equal(download, result);
		TestWorkspace.AssertSameFiles(files, workspace.PathOf("in"));
	}

	private static byte[] Decompress(byte[] compressed)
	{
		using var output = new MemoryStream();
		LzmaDecompressor.Decompress(new MemoryStream(compressed), output, CancellationToken.None);
		return output.ToArray();
	}

	private static WorkshopDownloadRequest DownloadRequest(TestWorkspace workspace) =>
		new(IdOrLink: "123", OutputDirectory: workspace.PathOf("in"), AppId: 4000, ConvertToExpectedFileOrFolder: true, OverwriteExisting: false);

	[Theory]
	[InlineData(null)]
	[InlineData("   ")]
	[InlineData("-nop4 -verbose", "-nop4", "-verbose")]
	[InlineData("-game \"C:\\My Games\\tf\"", "-game", @"C:\My Games\tf")]
	[InlineData("-name \"\" -x", "-name", "", "-x")]
	[InlineData(@"-say \""hi\""", "-say", "\"hi\"")]
	[InlineData(@"-game \\server\share\tf", "-game", @"\\server\share\tf")]
	[InlineData(@"-game ""C:\tf\\"" -x", "-game", @"C:\tf\", "-x")]
	public void ToolArguments_AreSplitLikeACommandLine(string? text, params string[] expected)
	{
		Assert.Equal(expected, ToolArgumentSplitter.Split(text));
	}

	[Theory]
	[InlineData("123456789", 123456789ul)]
	[InlineData("  123456789  ", 123456789ul)]
	[InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=123456789", 123456789ul)]
	[InlineData("https://steamcommunity.com/workshop/filedetails/?searchtext=555555&id=123456789", 123456789ul)]
	[InlineData("steam://url/CommunityFilePage/123456789", 123456789ul)]
	public void WorkshopId_IsReadFromIdsAndLinks(string input, ulong expected)
	{
		Assert.True(WorkshopIdParser.TryParsePublishedFileId(input, out var id));
		Assert.Equal(expected, id);
	}

	[Theory]
	[InlineData("")]
	[InlineData("not an id")]
	[InlineData("https://steamcommunity.com/app/abc")]
	public void WorkshopId_RejectsTextWithoutAnId(string input)
	{
		Assert.False(WorkshopIdParser.TryParsePublishedFileId(input, out _));
	}

	[Fact]
	public void WorkshopNaming_BuildsSafeNames()
	{
		var details = new WorkshopItemDetails(42, "My / Cool  Addon", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), 4000, null, null, null);

		Assert.Equal("42", WorkshopNaming.BuildOutputBaseName(42, details, new()));
		Assert.Equal("My_Cool_Addon_42_20260102_030405", WorkshopNaming.BuildOutputBaseName(42, details, new(IncludeTitle: true, AppendUpdatedTimestamp: true)));
		Assert.Equal("42", WorkshopNaming.BuildOutputBaseName(42, details with { Title = "///" }, new(IncludeTitle: true, IncludeId: false)));
		Assert.InRange(WorkshopNaming.BuildOutputBaseName(42, details with { Title = new string('a', 500) }, new(IncludeTitle: true)).Length, 1, 120);
	}

	[Fact]
	public void Vdf_ReadsNestedObjectsCommentsAndEscapes()
	{
		var root = VdfParser.Parse("""
			// Steam library list
			"libraryfolders"
			{
				"0" { "path" "C:\\Program Files\\Steam" "label" "" }
				bare value
			}
			""");

		Assert.True(root.TryGetObject("libraryfolders", out var folders));
		Assert.True(folders.TryGetObject("0", out var first));
		Assert.True(first.TryGetString("path", out var path));
		Assert.Equal(@"C:\Program Files\Steam", path);
		Assert.True(first.TryGetString("label", out var label));
		Assert.Equal("", label);
		Assert.True(folders.TryGetString("bare", out var bare));
		Assert.Equal("value", bare);
	}

	[Theory]
	[InlineData("}")]
	[InlineData("\"key\"")]
	public void Vdf_RejectsMalformedText(string text)
	{
		Assert.Throws<InvalidDataException>(() => VdfParser.Parse(text));
	}
}
