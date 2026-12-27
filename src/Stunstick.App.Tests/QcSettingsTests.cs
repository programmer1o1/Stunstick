using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using Stunstick.App.Decompile;
using Stunstick.App.Viewer;
using Stunstick.Core.Mdl;
using static Stunstick.App.Tests.TestWorkspace;

namespace Stunstick.App.Tests;

/// <summary>Decompiles the models in TestModels, whose QC files are known.</summary>
public class QcSettingsTests
{
	[Theory]
	[InlineData("$SurfaceProp \"metal\"")]
	[InlineData("$JointSurfaceProp \"arm\" \"rubber\"")]
	[InlineData("$Contents \"monster\" \"solid\"")]
	[InlineData("$JointContents \"hand\" \"grate\"")]
	[InlineData("$IllumPosition 1 2 30")]
	[InlineData("$EyePosition 3 4 40")]
	[InlineData("$MostlyOpaque")]
	[InlineData("$BoneMerge \"hand\"")]
	[InlineData("$Controller 0 \"arm\" ZR -30 30")]
	[InlineData("$Attachment \"eyes\" \"root\" 0 0 12 rotate 0 90 0")]
	[InlineData("$CBox -1 -2 -3 4 5 6")]
	[InlineData("$BBox -10 -11 0 12 13 50")]
	[InlineData("$HBoxSet \"default\"\n$HBox 1 \"root\" -4 -4 1 4 4 9\n$HBox 5 \"arm\" -2 -2 -2 2 2 6")]
	[InlineData("$KeyValues\n{\n    \"prop_data\"\n    {\n        \"base\" \"Metal.Small\"\n        \"health\" \"25\"\n    }\n}")]
	[InlineData("$PoseParameter \"aim\" -45 45 loop 360")]
	[InlineData("$Sequence \"idle\" \"robot_anim_idle.smd\" fps 1 loop {\n    activity \"ACT_IDLE\" 1\n}")]
	[InlineData("    ikrule \"arm_ik\" touch \"root\" contact 4 height 0 floor 0 radius 0 range 2 4 6 8 target 0")]
	[InlineData("    activity \"ACT_WAVE\" 3\n    snap")]
	[InlineData("    { event \"AE_TEST\" 4 \"left foot\" }\n    { event \"1004\" 10 \"sound\" }")]
	[InlineData("    fadein 0.4\n    fadeout 0.1\n    node \"standing\"\n    addlayer \"idle\"")]
	[InlineData("    keyvalues\n    {\n        \"speed\" \"2\"\n    }")]
	[InlineData("$IncludeModel \"test/shared.mdl\"")]
	[InlineData("    $animatedfriction 1 100 0.5 0.3 0")]
	[InlineData("$CollisionText\n{\n    \"break\"\n    {\n        \"model\" \"test/piece.mdl\"\n        \"health\" \"5\"\n    }\n}")]
	public async Task Decompile_KeepsSetting(string expected)
	{
		Assert.Contains($"\n{expected}\n", await DecompileAsync("robot"), StringComparison.Ordinal);
	}

	[Fact]
	public async Task Decompile_WritesSkinsAfterTheMeshesThatUseThem()
	{
		var qc = await DecompileAsync("robot");

		// StudioMDL stops with "texturegroups must follow model loading" otherwise.
		Assert.True(qc.IndexOf("$BodyGroup", StringComparison.Ordinal) < qc.IndexOf("$TextureGroup", StringComparison.Ordinal));
	}

	[Fact]
	public async Task Decompile_UndoesTheTurnOfStaticPropAttachments()
	{
		Assert.Contains("$Attachment \"handle\" \"static_prop\" 1 2 3 rotate 10 20 30", await DecompileAsync("crate"), StringComparison.Ordinal);
	}

	[Fact]
	public void BundledStudioMdl_WritesTheLayoutThatGamesRead()
	{
		// Pointers in these structs once made them larger in 64-bit builds. No game could load the result.
		var mdl = File.ReadAllBytes(ModelPath("crate"));
		var bodyPart = Int(232 + 4);
		var model = bodyPart + Int(bodyPart + 12);
		var mesh = model + Int(model + 76);

		Assert.Equal(408, Int(160)); // Bones come right after the header.
		Assert.Equal(148, Int(model + 76)); // Meshes come right after the only model.
		Assert.Equal(-148, Int(mesh + 4)); // Every mesh points back at its model.
		Assert.Equal(-148 - 116, Int(mesh + 116 + 4)); // So does the next one, which starts right after it.

		int Int(int offset) => BinaryPrimitives.ReadInt32LittleEndian(mdl.AsSpan(offset));
	}

	[Fact]
	public async Task Decompile_PutsTheCollisionModelWhereTheModelIs()
	{
		// The first animation turns and moves the lever. StudioMDL places the collision model with it.
		using var workspace = new TestWorkspace();
		await CreateApplication().DecompileAsync(new DecompileRequest(ModelPath("lever"), workspace.PathOf()), CancellationToken.None);

		var model = ReadCorners(workspace.PathOf("lever", "ref_bodypart0_model0_lod0.smd")).Select(corner => corner.Position).ToArray();
		var collision = ReadCorners(workspace.PathOf("lever", "physics.smd")).Select(corner => corner.Position).ToArray();

		Assert.Equal(96, collision.Length);
		Assert.All(model, corner => Assert.InRange(collision.Min(other => Vector3.Distance(corner, other)), 0, 0.01f));
		Assert.All(collision, corner => Assert.InRange(model.Min(other => Vector3.Distance(corner, other)), 0, 0.01f));
	}

	[Fact]
	public void Preview_ShowsTheCollisionModelWhereTheModelIs()
	{
		var preview = MdlPreviewLoader.Load(ModelPath("lever"));

		Assert.NotNull(preview.MeshGeometry);
		Assert.NotNull(preview.PhysicsGeometry);
		Assert.InRange(Vector3.Distance(preview.MeshGeometry.Min, preview.PhysicsGeometry.Min), 0, 0.01f);
		Assert.InRange(Vector3.Distance(preview.MeshGeometry.Max, preview.PhysicsGeometry.Max), 0, 0.01f);
	}

	[Fact]
	public async Task Decompile_KeepsPartsOfTheCollisionModelApart()
	{
		using var workspace = new TestWorkspace();
		await CreateApplication().DecompileAsync(new DecompileRequest(ModelPath("lever"), workspace.PathOf()), CancellationToken.None);

		var corners = ReadCorners(workspace.PathOf("lever", "physics.smd"));

		// Two boxes and two pyramids. StudioMDL joins parts that have a corner with the same position and direction,
		// like the pyramids, so all 24 corners have to be different for it.
		var different = new List<(Vector3 Position, Vector3 Normal)>();
		foreach (var corner in corners)
		{
			if (!different.Any(other => corner.Position == other.Position && Vector3.Dot(corner.Normal, other.Normal) > MathF.Cos(2 * MathF.PI / 180)))
			{
				different.Add(corner);
			}
		}
		Assert.Equal(24, different.Count);
	}

	[Fact]
	public void BundledStudioMdl_WritesThePhysicsThatGamesExpect()
	{
		var phy = File.ReadAllBytes(Path.ChangeExtension(ModelPath("lever"), ".phy"));
		const int surface = 16 + 4 + 28;

		// Without this value, objects that turn bounce and do not come to rest.
		Assert.Equal(248, phy[surface + 28]);
		// Valve's StudioMDL writes the same numbers for this model.
		Assert.Equal(0.0562, Float(surface + 12), 0.0001);
		Assert.Equal(0.0432, Float(surface + 16), 0.0001);
		Assert.Equal(0.0624, Float(surface + 20), 0.0001);
		// Its air resistance is a little less exact.
		Assert.Equal(0.3070, Float(16 + 4 + 12), 0.005);
		Assert.Equal(0.2750, Float(16 + 4 + 16), 0.005);
		Assert.Equal(0.3152, Float(16 + 4 + 20), 0.005);

		double Float(int offset) => BinaryPrimitives.ReadSingleLittleEndian(phy.AsSpan(offset));
	}

	[Fact]
	public async Task Decompile_ExplainsGoldSourceAnimationFiles()
	{
		using var workspace = new TestWorkspace();
		var path = workspace.PathOf("zombie01.mdl");
		File.WriteAllBytes(path, [.. "IDSQ"u8, 10, 0, 0, 0, .. new byte[100]]);

		var error = await Assert.ThrowsAnyAsync<Exception>(() =>
			CreateApplication().DecompileAsync(new DecompileRequest(path, workspace.PathOf("out")), CancellationToken.None));

		Assert.Contains("extra animations for another model", error.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("a - (b - c)", 'a', 'b', 'c', '-', '-')]
	[InlineData("a - (b + c)", 'a', 'b', 'c', '+', '-')]
	[InlineData("a - b - c", 'a', 'b', '-', 'c', '-')]
	[InlineData("a / (b * c)", 'a', 'b', 'c', '*', '/')]
	[InlineData("a / b * c", 'a', 'b', '/', 'c', '*')]
	[InlineData("a * (b - c)", 'a', 'b', 'c', '-', '(', '*')]
	public void FlexRule_KeepsItsMeaning(string expected, params char[] stack)
	{
		var controllers = "abc".Select((name, index) => new MdlFlexController(index, "test", name.ToString(), 0, 0, 1)).ToArray();
		var ops = stack.Select(symbol => symbol switch
		{
			'+' => new MdlFlexOp(4, 0, 0),
			'-' => new MdlFlexOp(5, 0, 0),
			'*' => new MdlFlexOp(6, 0, 0),
			'/' => new MdlFlexOp(7, 0, 0),
			'(' => new MdlFlexOp(10, 0, 0),
			_ => new MdlFlexOp(2, symbol - 'a', 0)
		}).ToArray();

		var line = MdlFlexRuleFormatter.GetFlexRuleLine([new MdlFlexDesc(0, "smile")], controllers, new MdlFlexRule(0, 0, ops), string.Empty);

		Assert.Equal($"%smile = {expected}", line);
	}

	[Theory]
	[InlineData("", "")]
	[InlineData("mdlkeyvalue { }", "")]
	[InlineData("qc_path { \"value\" \"x\" }", "")]
	[InlineData("a { b c", "{\n    \"a\"\n    {\n        \"b\" \"c\"\n    }\n}\n")]
	[InlineData("a b } }", "{\n    \"a\" \"b\"\n}\n")]
	public void FormatKeyValues_ClosesWhatIsOpenAndLeavesOutEmptyBlocks(string text, string expected)
	{
		Assert.Equal(expected, MdlQcDataWriter.FormatKeyValues(text, string.Empty, "qc_path").ReplaceLineEndings("\n"));
	}

	private static List<(Vector3 Position, Vector3 Normal)> ReadCorners(string smdPath) => File.ReadLines(smdPath)
		.SkipWhile(line => line != "triangles")
		.Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
		.Where(fields => fields.Length >= 9)
		.Select(fields => fields.Skip(1).Take(6).Select(field => float.Parse(field, CultureInfo.InvariantCulture)).ToArray())
		.Select(values => (new Vector3(values), new Vector3(values.AsSpan(3))))
		.ToList();

	private static string ModelPath(string name) => Path.Combine(AppContext.BaseDirectory, "TestModels", name + ".mdl");

	private static async Task<string> DecompileAsync(string name)
	{
		using var workspace = new TestWorkspace();
		await CreateApplication().DecompileAsync(new DecompileRequest(ModelPath(name), workspace.PathOf()), CancellationToken.None);
		return (await File.ReadAllTextAsync(workspace.PathOf(name, "model.qc"))).ReplaceLineEndings("\n");
	}
}
