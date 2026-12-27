using Stunstick.Cli;

namespace Stunstick.App.Tests;

public sealed class AppInfoAndUsageTests
{
	[Fact]
	public void Version_IsTheReleaseVersionWithoutTheCommit()
	{
		Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", AppInfo.Version);
	}

	[Fact]
	public void Describe_NamesTheMissingFileOnce()
	{
		Assert.Equal("VVD file not found next to MDL: \"/a/b.vvd\".", AppInfo.Describe(new FileNotFoundException("VVD file not found next to MDL.", "/a/b.vvd")));
		Assert.Equal("Could not find '/a/b.vvd'.", AppInfo.Describe(new FileNotFoundException("Could not find '/a/b.vvd'.", "/a/b.vvd")));
		Assert.Equal("GMAD not found.", AppInfo.Describe(new FileNotFoundException("GMAD not found.")));
	}

	[Fact]
	public void ResourceDirectory_IsInsideTheMacAppBundle()
	{
		static string Folder(params string[] parts) => Path.Combine([Path.GetTempPath(), .. parts]);

		Assert.Equal(
			Folder("Stunstick.app", "Contents", "Resources"),
			AppInfo.GetResourceDirectory(Folder("Stunstick.app", "Contents", "MacOS") + Path.DirectorySeparatorChar));
		Assert.Equal(Folder("desktop"), AppInfo.GetResourceDirectory(Folder("desktop")));
	}

	[Fact]
	public void Usage_CoversOneCommandOrAll()
	{
		Assert.DoesNotContain("stunstick unpack", Help("pack"));
		Assert.Contains("stunstick pack --batch", Help("pack"));
		Assert.Contains("stunstick unpack", Help(null));
		Assert.Contains("ZeqMacaw", Help(null));
		Assert.Equal(Help(null), Help("bogus"));
		Assert.False(CliUsage.IsCommand("bogus"));

		static string Help(string? command)
		{
			var writer = new StringWriter();
			CliUsage.Print(writer, command);
			return writer.ToString();
		}
	}

	[Fact]
	public void Usage_FindsMisspelledOptions()
	{
		Assert.Equal(["--gma-typ"], CliUsage.FindUnknownOptions(["pack", "--in", "a", "--out", "b.gma", "--gma-typ", "map", "--opts", "-nop4"]));
		Assert.Equal(["--verify"], CliUsage.FindUnknownOptions(["pack", "--verify"])); // belongs to another command
	}
}
