using System.Globalization;
using System.Numerics;
using System.Text;
using Stunstick.Core.Mdl;

namespace Stunstick.App.Decompile;

/// <summary>Writes the QC commands that restore a model's <see cref="MdlQcData"/>.</summary>
internal sealed class MdlQcDataWriter(MdlModel model, MdlQcData data, DecompileOptions options)
{
	private const int ContentsSolid = 0x1;
	private const int ContentsGrate = 0x8;
	private const int ContentsMonster = 0x2000000;
	private const int ContentsLadder = 0x20000000;
	private const int LayerUsesPose = 0x4000;
	private const float DefaultFadeTime = 0.2f;

	private static readonly (int Flag, string Command)[] ModelFlags =
	[
		(0x4, "$Opaque"), (0x8, "$MostlyOpaque"), (0x200, "$Obsolete"), (0x800, "$NoForcedFade"), (0x1000, "$ForcePhonemeCrossFade")
	];

	// Commands that the bundled StudioMDL stops at. The compilers of newer games know them, so they are written as comments.
	private static readonly (int Flag, string Command)[] NewerModelFlags =
		[(0x20000, "$DoNotCastShadows"), (0x40000, "$CastTextureShadows")];

	private static readonly (int Flag, string Option)[] SequenceFlags =
		[(0x2, "snap"), (0x8, "autoplay"), (0x100, "realtime"), (0x400, "hidden"), (0x4000, "worldspace")];

	private static readonly (int Flag, string Option)[] LayerFlags =
		[(0x80, "xfade"), (0x40, "spline"), (0x200, "noblend"), (0x1000, "local")];

	private static readonly string[] ControlNames = ["X", "Y", "Z", "XR", "YR", "ZR", "LX", "LY", "LZ", "LXR", "LYR", "LZR", "LM", "LQ"];

	private bool UsesAniFile => model.Header.AnimBlockCount > 0 && model.AnimationDescs.Any(animation => animation.AnimBlock > 0);

	private bool IsStaticProp => (data.Flags & MdlConstants.StudioHdrFlagsStaticProp) != 0;

	/// <summary>Gets the commands about the model as a whole. They have to come after the body groups.</summary>
	public string GetModelCommands()
	{
		var output = new StringBuilder();
		var newer = new List<string>();

		Section(GetSurfaceProps());
		Section(GetContents());
		Section(GetPositionsAndFlags(newer));
		Section(data.Bones.Count == model.Bones.Count ? GetBoneFlags(newer) : []);
		Section(GetAttachments());
		Section(GetBoxes(newer));

		var keyValues = FormatKeyValues(data.KeyValues, string.Empty, "qc_path"); // The CS:GO compiler adds qc_path itself.
		if (keyValues.Length > 0)
		{
			output.AppendLine().AppendLine(Keyword("$KeyValues")).Append(keyValues);
		}

		if (newer.Count > 0)
		{
			output.AppendLine().AppendLine("// The bundled StudioMDL does not have these commands. If yours does, remove the slashes.");
			newer.ForEach(command => output.AppendLine("// " + command));
		}

		return output.ToString();

		void Section(IEnumerable<string> lines)
		{
			var first = true;
			foreach (var line in lines)
			{
				if (first)
				{
					output.AppendLine();
					first = false;
				}
				output.AppendLine(line);
			}
		}
	}

	/// <summary>Gets the commands that sequences build on. They have to come after the IK chains and before the first sequence.</summary>
	public IEnumerable<string> GetSharedAnimationCommands()
	{
		if (UsesAniFile)
		{
			yield return $"{Keyword("$AnimBlockSize")} 32";
		}

		foreach (var pose in data.PoseParameters.Where(pose => pose.Name.Length > 0))
		{
			yield return $"{Keyword("$PoseParameter")} {Quote(pose.Name)} {Number(pose.Start)} {Number(pose.End)}{(pose.Loop != 0 ? $" loop {Number(pose.Loop)}" : string.Empty)}";
		}

		foreach (var ikLock in data.IkAutoplayLocks.Where(ikLock => (uint)ikLock.ChainIndex < (uint)model.IkChains.Count))
		{
			yield return $"{Keyword("$IKAutoPlayLock")} {FormatIkLock(ikLock)}";
		}
	}

	public IEnumerable<string> GetIncludeModelCommands() =>
		data.IncludeModels.Select(name => name.Replace('\\', '/'))
			.Select(name => name.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? name[7..] : name)
			.Select(name => $"{Keyword("$IncludeModel")} {Quote(name)}");

	/// <param name="writtenSequences">The indexes of the sequences that the QC contains, because a layer can only use one of those.</param>
	public IEnumerable<string> GetSequenceOptions(MdlSequenceDesc sequence, IReadOnlySet<int> writtenSequences)
	{
		var details = data.Sequences[sequence.Index];
		var lastFrame = Math.Max(0, (model.AnimationDescs.ElementAtOrDefault(sequence.AnimDescIndexes[0])?.FrameCount ?? 1) - 1);

		if (details.Activity.Length > 0)
		{
			// StudioMDL does not accept an activity without a weight.
			yield return $"{(details.ActivityWeight == 0 ? "// " : string.Empty)}activity {Quote(details.Activity)} {details.ActivityWeight}";
		}

		foreach (var modifier in details.ActivityModifiers)
		{
			yield return $"// activitymodifier {Quote(modifier)} // The bundled StudioMDL does not have this option.";
		}

		foreach (var (flag, option) in SequenceFlags.Where(entry => (sequence.Flags & entry.Flag) != 0))
		{
			yield return option;
		}

		if ((sequence.Flags & 0x80) != 0 && data.PoseParameters.ElementAtOrDefault(details.CyclePoseIndex) is { } cyclePose)
		{
			yield return $"// posecycle {Quote(cyclePose.Name)} // The bundled StudioMDL does not have this option.";
		}

		foreach (var entry in details.Events.Where(entry => entry.Name.Length > 0))
		{
			var frame = Math.Clamp((int)MathF.Round(entry.Cycle * lastFrame), 0, lastFrame);
			yield return $"{{ event {Quote(entry.Name)} {frame}{(entry.Options.Length > 0 ? " " + Quote(entry.Options) : string.Empty)} }}";
		}

		if (details.FadeInTime != DefaultFadeTime)
		{
			yield return $"fadein {Number(details.FadeInTime)}";
		}

		if (details.FadeOutTime != DefaultFadeTime)
		{
			yield return $"fadeout {Number(details.FadeOutTime)}";
		}

		if (data.NodeNames.ElementAtOrDefault(details.EntryNode - 1) is { } entryNode &&
			data.NodeNames.ElementAtOrDefault(details.ExitNode - 1) is { } exitNode)
		{
			yield return details.EntryNode == details.ExitNode
				? $"node {Quote(entryNode)}"
				: $"{((details.NodeFlags & 1) != 0 ? "rtransition" : "transition")} {Quote(entryNode)} {Quote(exitNode)}";
		}

		foreach (var ikLock in details.IkLocks.Where(ikLock => (uint)ikLock.ChainIndex < (uint)model.IkChains.Count))
		{
			yield return $"iklock {FormatIkLock(ikLock)}";
		}

		foreach (var layer in details.Layers.Where(layer => writtenSequences.Contains(layer.SequenceIndex)))
		{
			var name = Quote(MdlDecompiler.GetSequenceName(model.SequenceDescs[layer.SequenceIndex]));
			if (layer.Flags == 0 && layer.Start == layer.End)
			{
				yield return $"addlayer {name}";
				continue;
			}

			// The range is in frames, unless a pose parameter controls it.
			var usesPose = (layer.Flags & LayerUsesPose) != 0;
			var scale = usesPose ? 1 : lastFrame;
			var range = string.Join(' ', new[] { layer.Start, layer.Peak, layer.Tail, layer.End }.Select(value => Number(MathF.Round(value * scale, usesPose ? 6 : 0))));
			var layerOptions = string.Concat(LayerFlags.Where(entry => (layer.Flags & entry.Flag) != 0).Select(entry => " " + entry.Option));
			var pose = usesPose && data.PoseParameters.ElementAtOrDefault(layer.PoseIndex) is { } parameter ? $" poseparameter {Quote(parameter.Name)}" : string.Empty;
			yield return $"blendlayer {name} {range}{layerOptions}{pose}";
		}

		var keyValues = FormatKeyValues(details.KeyValues, string.Empty);
		if (keyValues.Length > 0)
		{
			yield return "keyvalues";
			foreach (var line in keyValues.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
			{
				yield return line;
			}
		}
	}

	/// <param name="isFirstInSequence">Whether a written sequence uses this animation as its first one.</param>
	public IEnumerable<string> GetIkOptions(int animationIndex, bool isFirstInSequence)
	{
		if (model.IkChains.Count == 0 || data.AnimationIkRules.ElementAtOrDefault(animationIndex) is not { } rules ||
			model.AnimationDescs.ElementAtOrDefault(animationIndex) is not { } animation)
		{
			yield break;
		}

		// StudioMDL gives every chain without a rule a "release" rule for the whole animation.
		// That needs no line of its own, unless another chain really has no rule.
		var everyChainHasRule = rules.Select(rule => rule.ChainIndex).Distinct().Count() == model.IkChains.Count;
		var lastFrame = Math.Max(0, animation.FrameCount - 1);
		foreach (var rule in rules.Where(rule => !(everyChainHasRule && IsAutomatic(rule))))
		{
			var wraps = false;
			var frames = new[] { rule.Start, rule.Peak, rule.Tail, rule.End, rule.Contact }.Select(cycle =>
			{
				var frame = (int)MathF.Round(cycle * lastFrame);
				if (frame > lastFrame && lastFrame > 0)
				{
					wraps = true;
					frame = (frame - 1) % lastFrame + 1;
				}
				return Math.Max(0, frame);
			}).ToArray();

			var kind = rule.Type switch
			{
				1 => $"touch {Quote(model.Bones.ElementAtOrDefault(rule.BoneIndex)?.Name ?? string.Empty)}",
				3 => "footstep",
				4 => "release",
				5 => $"attachment {Quote(rule.Attachment)} {FormatFixedTarget(rule)}",
				6 => "unlatch",
				_ => null
			};
			if (kind is null)
			{
				continue;
			}

			// The frames after the last one can come from an animation that loops, or else only from its sequence.
			var loops = (animation.Flags & MdlConstants.StudioSequenceLooping) != 0;
			var isUsable = !wraps || loops || isFirstInSequence;
			yield return $"{(isUsable ? string.Empty : "// ")}ikrule {Quote(model.IkChains[rule.ChainIndex].Name)} {kind} contact {frames[4]} " +
				$"height {Number(rule.Height)} floor {Number(rule.Floor)} radius {Number(rule.Radius)} " +
				$"range {frames[0]} {frames[1]} {frames[2]} {frames[3]} target {rule.Slot}{(wraps && !loops ? " usesequence" : string.Empty)}";
		}

		if (!everyChainHasRule)
		{
			yield return "noautoik";
		}

		static bool IsAutomatic(MdlIkRule rule) =>
			rule is { Type: 4, Start: 0, Peak: 0, Tail: 1, End: 1 } && rule.Slot == rule.ChainIndex;

		static string FormatFixedTarget(MdlIkRule rule)
		{
			var matrix = Matrix4x4.CreateFromQuaternion(rule.Rotation);
			var angles = GetAngles(new Vector3(matrix.M11, matrix.M21, matrix.M31), new Vector3(matrix.M12, matrix.M22, matrix.M32), new Vector3(matrix.M13, matrix.M23, matrix.M33));
			return $"fakeorigin {Format(rule.Position)} fakerotate {Format(angles)}";
		}
	}

	private IEnumerable<string> GetSurfaceProps()
	{
		if (data.SurfaceProp.Length > 0)
		{
			yield return $"{Keyword("$SurfaceProp")} {Quote(data.SurfaceProp)}";
		}

		foreach (var (bone, surface, parent) in GetBonesWithParents())
		{
			if (surface.SurfaceProp.Length > 0 && !surface.SurfaceProp.Equals(parent?.SurfaceProp ?? data.SurfaceProp, StringComparison.OrdinalIgnoreCase))
			{
				yield return $"{Keyword("$JointSurfaceProp")} {Quote(bone.Name)} {Quote(surface.SurfaceProp)}";
			}
		}
	}

	private IEnumerable<string> GetContents()
	{
		if (data.Contents != ContentsSolid)
		{
			yield return $"{Keyword("$Contents")} {FormatContents(data.Contents)}";
		}

		foreach (var (bone, surface, parent) in GetBonesWithParents())
		{
			if (surface.Contents != (parent?.Contents ?? data.Contents))
			{
				yield return $"{Keyword("$JointContents")} {Quote(bone.Name)} {FormatContents(surface.Contents)}";
			}
		}
	}

	/// <summary>StudioMDL gives a bone the surface and contents of its parent, so only the differences have to be written.</summary>
	private IEnumerable<(MdlBone Bone, MdlBoneSurface Surface, MdlBoneSurface? Parent)> GetBonesWithParents() =>
		model.Bones.Zip(data.Bones, (bone, surface) => (bone, surface, data.Bones.ElementAtOrDefault(bone.ParentIndex)));

	private IEnumerable<string> GetPositionsAndFlags(List<string> newer)
	{
		if (data.Attachments.ElementAtOrDefault(data.IllumPositionAttachment - 1) is { } illumAttachment &&
			model.Bones.ElementAtOrDefault(illumAttachment.BoneIndex) is { } illumBone)
		{
			newer.Add($"{Keyword("$IllumPosition")} {Format(GetPosition(illumAttachment))} {Quote(illumBone.Name)}");
		}
		else
		{
			yield return $"{Keyword("$IllumPosition")} {Format(ToQcAxes(data.IllumPosition))}";
		}

		if (data.EyePosition != Vector3.Zero)
		{
			yield return $"{Keyword("$EyePosition")} {Format(ToQcAxes(data.EyePosition))}";
		}

		if (data.MaxEyeDeflectionCosine is not 0 and >= -1 and <= 1)
		{
			newer.Add($"{Keyword("$MaxEyeDeflection")} {Number(MathF.Acos(data.MaxEyeDeflectionCosine) * 180 / MathF.PI, 3)}");
		}

		foreach (var (_, command) in ModelFlags.Where(entry => (data.Flags & entry.Flag) != 0))
		{
			yield return Keyword(command);
		}

		if ((data.Flags & (model.Header.Version == 44 ? 0x8000 : 0x10000)) != 0)
		{
			yield return Keyword("$AmbientBoost");
		}

		if ((data.Flags & 0x2000) != 0)
		{
			// StudioMDL rounds down to a byte, so aim for the middle of it.
			yield return $"{Keyword("$ConstantDirectionalLight")} {Number(Math.Min(1, (data.DirectionalLightDot + 0.5f) / 255))}";
		}

		newer.AddRange(NewerModelFlags.Where(entry => (data.Flags & entry.Flag) != 0).Select(entry => Keyword(entry.Command)));

		static Vector3 ToQcAxes(Vector3 position) => new(position.Y, -position.X, position.Z);
	}

	private IEnumerable<string> GetBoneFlags(List<string> newer)
	{
		foreach (var bone in model.Bones)
		{
			var name = Quote(bone.Name);
			if ((bone.Flags & 0x40000) != 0)
			{
				yield return $"{Keyword("$BoneMerge")} {name}";
			}

			if ((bone.Flags & 0x100000) != 0)
			{
				yield return $"{Keyword("$LimitRotation")} {name}";
			}

			if ((bone.Flags & 0x18) != 0)
			{
				yield return $"{Keyword("$ScreenAlign")} {name} {((bone.Flags & 0x8) != 0 ? "sphere" : "cylinder")}";
			}

			// This only has a meaning for animations in an ANI file.
			if (UsesAniFile && (bone.Flags & 0x600000) != 0)
			{
				yield return $"{Keyword("$BoneSaveFrame")} {name}{((bone.Flags & 0x200000) != 0 ? " position" : string.Empty)}{((bone.Flags & 0x400000) != 0 ? " rotation" : string.Empty)}";
			}

			if ((bone.Flags & 0x80000) != 0)
			{
				newer.Add($"{Keyword("$WorldAlign")} {name}");
			}
		}

		foreach (var controller in data.BoneControllers)
		{
			var control = Enumerable.Range(0, ControlNames.Length).Where(bit => (controller.Type & (1 << bit)) != 0).Select(bit => ControlNames[bit]).FirstOrDefault();
			if (control is not null && model.Bones.ElementAtOrDefault(controller.BoneIndex) is { } bone)
			{
				yield return $"{Keyword("$Controller")} {(controller.InputField == 4 ? "mouth" : controller.InputField)} {Quote(bone.Name)} {control} {Number(controller.Start)} {Number(controller.End)}";
			}
		}
	}

	private IEnumerable<string> GetAttachments()
	{
		for (var index = 0; index < data.Attachments.Count; index++)
		{
			var attachment = data.Attachments[index];
			if (index == data.IllumPositionAttachment - 1 || model.Bones.ElementAtOrDefault(attachment.BoneIndex) is not { } bone)
			{
				continue;
			}

			var (x, y, z) = GetAxes(attachment);
			var name = attachment.Name.Length > 0 ? attachment.Name : index.ToString(CultureInfo.InvariantCulture);
			yield return $"{Keyword("$Attachment")} {Quote(name)} {Quote(bone.Name)} {Format(GetPosition(attachment))}" +
				$"{((attachment.Flags & 0x10000) != 0 ? " world_align" : string.Empty)} rotate {Format(GetAngles(x, y, z))}";
		}
	}

	private IEnumerable<string> GetBoxes(List<string> newer)
	{
		if (data.ViewMin != Vector3.Zero || data.ViewMax != Vector3.Zero)
		{
			yield return $"{Keyword("$CBox")} {Format(data.ViewMin)} {Format(data.ViewMax)}";
		}

		yield return $"{Keyword("$BBox")} {Format(data.HullMin)} {Format(data.HullMax)}";

		if ((data.Flags & MdlConstants.StudioHdrFlagsAutogeneratedHitbox) != 0)
		{
			yield break;
		}

		foreach (var set in data.HitboxSets)
		{
			yield return $"{Keyword("$HBoxSet")} {Quote(set.Name)}";
			foreach (var hitbox in set.Hitboxes)
			{
				if (model.Bones.ElementAtOrDefault(hitbox.BoneIndex) is not { } bone)
				{
					continue;
				}

				var box = $"{Keyword("$HBox")} {hitbox.Group} {Quote(bone.Name)} {Format(hitbox.Min)} {Format(hitbox.Max)}";
				var name = hitbox.Name.Length > 0 ? " " + Quote(hitbox.Name) : string.Empty;
				if (hitbox.CapsuleRadius != 0)
				{
					var angles = hitbox.CapsuleAngles;
					newer.Add($"{box} {Number(angles.Z)} {Number(angles.X)} {Number(angles.Y)} {Number(hitbox.CapsuleRadius)}{name}");
				}
				yield return box + name;
			}
		}
	}

	/// <summary>
	/// Gets the axes of an attachment as the QC needs them. StudioMDL turns the attachments of a static prop
	/// by 90 degrees, just like its mesh, so that is undone here.
	/// </summary>
	private (Vector3 X, Vector3 Y, Vector3 Z) GetAxes(MdlAttachment attachment)
	{
		var rows = GetRows(attachment);
		return (new(rows[0].X, rows[1].X, rows[2].X), new(rows[0].Y, rows[1].Y, rows[2].Y), new(rows[0].Z, rows[1].Z, rows[2].Z));
	}

	private Vector3 GetPosition(MdlAttachment attachment)
	{
		var rows = GetRows(attachment);
		return new(rows[0].W, rows[1].W, rows[2].W);
	}

	private IReadOnlyList<Vector4> GetRows(MdlAttachment attachment) =>
		IsStaticProp ? [attachment.Rows[1], -attachment.Rows[0], attachment.Rows[2]] : attachment.Rows;

	/// <summary>Gets Valve's pitch, yaw and roll in degrees for a rotation with these axes.</summary>
	private static Vector3 GetAngles(Vector3 x, Vector3 y, Vector3 z)
	{
		var horizontal = MathF.Sqrt(x.X * x.X + x.Y * x.Y);
		var pitch = MathF.Atan2(-x.Z, horizontal);
		var (yaw, roll) = horizontal > 0.001f
			? (MathF.Atan2(x.Y, x.X), MathF.Atan2(y.Z, z.Z))
			: (MathF.Atan2(-y.X, y.Y), 0);
		return new Vector3(pitch, yaw, roll) * (180 / MathF.PI);
	}

	private static string FormatContents(int contents)
	{
		var names = new List<string>();
		Add(ContentsGrate, "grate");
		Add(ContentsMonster, "monster");
		Add(ContentsLadder, "ladder");
		Add(ContentsSolid, "solid");
		if ((contents & (ContentsSolid | ContentsGrate)) == 0)
		{
			names.Add("\"notsolid\"");
		}
		return string.Join(' ', names);

		void Add(int flag, string name)
		{
			if ((contents & flag) != 0)
			{
				names.Add($"\"{name}\"");
			}
		}
	}

	private string FormatIkLock(MdlIkLock ikLock) =>
		$"{Quote(model.IkChains[ikLock.ChainIndex].Name)} {Number(ikLock.PositionWeight)} {Number(ikLock.RotationWeight)}";

	/// <summary>
	/// Formats the text that StudioMDL stored for $keyvalues or $collisiontext as a block in braces.
	/// Returns empty text when nothing is left without <paramref name="skippedSections"/>.
	/// </summary>
	internal static string FormatKeyValues(string text, string indent, params string[] skippedSections)
	{
		var tokens = Tokenize(text);
		var output = new StringBuilder();
		var depth = 1;
		for (var i = 0; i < tokens.Count; i++)
		{
			var token = tokens[i];
			var startsSection = i + 1 < tokens.Count && tokens[i + 1] == "{";
			if (token == "{")
			{
				AppendLine("{");
				depth++;
			}
			else if (token == "}")
			{
				if (depth > 1)
				{
					depth--;
					AppendLine("}");
				}
			}
			else if (depth == 1 && startsSection && token == "\"mdlkeyvalue\"")
			{
				i++; // StudioMDL adds this section around the text itself. Its closing brace is ignored above.
			}
			else if (depth == 1 && startsSection && skippedSections.Contains(token.Trim('"'), StringComparer.OrdinalIgnoreCase))
			{
				var nested = 0;
				do
				{
					i++;
					nested += tokens[i] switch { "{" => 1, "}" => -1, _ => 0 };
				}
				while (nested > 0 && i + 1 < tokens.Count);
			}
			else if (startsSection || i + 1 >= tokens.Count || tokens[i + 1] == "}")
			{
				AppendLine(token);
			}
			else
			{
				AppendLine($"{token} {tokens[++i]}");
			}
		}

		if (output.Length == 0)
		{
			return string.Empty;
		}

		while (depth > 1)
		{
			depth--;
			AppendLine("}");
		}
		return $"{indent}{{{Environment.NewLine}{output}{indent}}}{Environment.NewLine}";

		void AppendLine(string line) => output.Append(indent).Append(' ', depth * 4).AppendLine(line);
	}

	/// <summary>Splits the text into braces and values. The values are returned in quotes.</summary>
	private static List<string> Tokenize(string text)
	{
		var tokens = new List<string>();
		for (var i = 0; i < text.Length;)
		{
			if (char.IsWhiteSpace(text[i]))
			{
				i++;
			}
			else if (text[i] is '{' or '}')
			{
				tokens.Add(text[i++].ToString());
			}
			else if (text[i] == '"')
			{
				var end = text.IndexOf('"', i + 1);
				end = end < 0 ? text.Length : end;
				tokens.Add($"\"{text[(i + 1)..end]}\"");
				i = end + 1;
			}
			else
			{
				var start = i;
				while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '"'))
				{
					i++;
				}
				tokens.Add($"\"{text[start..i]}\"");
			}
		}
		return tokens;
	}

	private string Keyword(string mixedCase) => options.QcUseMixedCaseForKeywords ? mixedCase : mixedCase.ToLowerInvariant();

	private static string Quote(string value) => MdlDecompiler.QuoteQcValue(value);

	private static string Format(Vector3 value) => $"{Number(value.X)} {Number(value.Y)} {Number(value.Z)}";

	private static string Number(float value, int decimals = 6)
	{
		var text = Math.Round((double)value, decimals).ToString("0.######", CultureInfo.InvariantCulture);
		return text == "-0" ? "0" : text;
	}
}
