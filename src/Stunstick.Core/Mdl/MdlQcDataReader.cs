using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Stunstick.Core.Mdl;

public static class MdlQcDataReader
{
	private const int NewEventStyle = 1 << 10;

	/// <summary>
	/// Reads the QC settings, or returns null for MDL versions that store them differently.
	/// Damaged entries are left out, so a model that can be decompiled still can be.
	/// </summary>
	public static MdlQcData? Read(string mdlPath, MdlModel model, string? aniPath = null)
	{
		if (model.Header.Version is < 44 or > 49)
		{
			return null;
		}

		// The offsets below are the ones of studiohdr_t and its related structs in Valve's studio.h.
		var mdl = new Source(File.ReadAllBytes(mdlPath));
		var ani = new Lazy<Source?>(() => aniPath is null ? null : new Source(File.ReadAllBytes(aniPath)));
		var header2 = mdl.Int(400);

		return new MdlQcData(
			Flags: mdl.Int(152),
			DirectionalLightDot: mdl.Byte(376),
			EyePosition: mdl.Vector(80),
			IllumPosition: mdl.Vector(92),
			IllumPositionAttachment: header2 > 0 ? mdl.Int(header2 + 8L) : 0,
			MaxEyeDeflectionCosine: header2 > 0 ? mdl.Float(header2 + 12L) : 0,
			HullMin: mdl.Vector(104),
			HullMax: mdl.Vector(116),
			ViewMin: mdl.Vector(128),
			ViewMax: mdl.Vector(140),
			SurfaceProp: mdl.TextFrom(0, 308),
			Contents: mdl.Int(332),
			KeyValues: mdl.Text(mdl.Int(312), mdl.Int(316)),
			Bones: mdl.Table(0, 156, 216).Select(bone => new MdlBoneSurface(mdl.TextFrom(bone, 176), mdl.Int(bone + 180))).ToArray(),
			BoneControllers: mdl.Table(0, 164, 56).Select(controller => new MdlBoneController(
				mdl.Int(controller), mdl.Int(controller + 4), mdl.Float(controller + 8), mdl.Float(controller + 12), mdl.Int(controller + 20))).ToArray(),
			Attachments: mdl.Table(0, 240, 92).Select(attachment => new MdlAttachment(
				mdl.TextFrom(attachment, 0), mdl.Int(attachment + 4), mdl.Int(attachment + 8),
				[mdl.Row(attachment + 12), mdl.Row(attachment + 28), mdl.Row(attachment + 44)])).ToArray(),
			HitboxSets: mdl.Table(0, 172, 12).Select(set => new MdlHitboxSet(mdl.TextFrom(set, 0),
				mdl.Table(set, 4, 68).Select(box => new MdlHitbox(mdl.Int(box), mdl.Int(box + 4), mdl.Vector(box + 8), mdl.Vector(box + 20),
					mdl.TextFrom(box, 32), mdl.Vector(box + 36), model.Header.Version == 49 ? mdl.Float(box + 48) : 0)).ToArray())).ToArray(),
			PoseParameters: mdl.Table(0, 300, 20).Select(pose => new MdlPoseParameter(
				mdl.TextFrom(pose, 0), mdl.Float(pose + 8), mdl.Float(pose + 12), mdl.Float(pose + 16))).ToArray(),
			IkAutoplayLocks: ReadIkLocks(mdl, 0, 320),
			IncludeModels: mdl.Table(0, 336, 8).Select(group => mdl.TextFrom(group, 4)).Where(name => name.Length > 0).ToArray(),
			NodeNames: mdl.Entries(mdl.Int(248), mdl.Int(256), 4).Select(name => mdl.Text(mdl.Int(name))).ToArray(),
			Sequences: model.SequenceDescs.Select(sequence => ReadSequence(mdl, sequence.OffsetStart)).ToArray(),
			AnimationIkRules: model.AnimationDescs.Select(animation => ReadIkRules(mdl, ani, model, animation.OffsetStart)).ToArray());
	}

	private static MdlSequenceQcData ReadSequence(Source mdl, long start)
	{
		var modifiersStart = mdl.Int(start + 184);
		return new MdlSequenceQcData(
			Activity: mdl.TextFrom(start, 8),
			ActivityWeight: mdl.Int(start + 20),
			FadeInTime: mdl.Float(start + 104),
			FadeOutTime: mdl.Float(start + 108),
			EntryNode: mdl.Int(start + 112),
			ExitNode: mdl.Int(start + 116),
			NodeFlags: mdl.Int(start + 120),
			KeyValues: mdl.Text(start + mdl.Int(start + 172), mdl.Int(start + 176)),
			CyclePoseIndex: mdl.Int(start + 180),
			ActivityModifiers: modifiersStart == 0 ? [] : mdl.Entries(mdl.Int(start + 188), start + modifiersStart, 4)
				.Select(modifier => mdl.TextFrom(modifier, 0)).Where(name => name.Length > 0).ToArray(),
			Events: mdl.Table(start, 24, 80).Select(entry => new MdlSequenceEvent(
				(mdl.Int(entry + 8) & NewEventStyle) != 0 ? mdl.TextFrom(entry, 76) : mdl.Int(entry + 4).ToString(System.Globalization.CultureInfo.InvariantCulture),
				mdl.Float(entry), mdl.Text(entry + 12, 64))).ToArray(),
			Layers: mdl.Table(start, 148, 24).Select(layer => new MdlAutoLayer(
				(short)mdl.Int(layer), mdl.Int(layer) >> 16, mdl.Int(layer + 4),
				mdl.Float(layer + 8), mdl.Float(layer + 12), mdl.Float(layer + 16), mdl.Float(layer + 20))).ToArray(),
			IkLocks: ReadIkLocks(mdl, start, 164));
	}

	private static MdlIkLock[] ReadIkLocks(Source mdl, long start, int countOffset) =>
		mdl.Table(start, countOffset, 32).Select(entry => new MdlIkLock(mdl.Int(entry), mdl.Float(entry + 4), mdl.Float(entry + 8))).ToArray();

	/// <summary>Returns null when the animation has rules that cannot be read.</summary>
	private static MdlIkRule[]? ReadIkRules(Source mdl, Lazy<Source?> ani, MdlModel model, long start)
	{
		const int ruleSize = 152;
		var count = mdl.Int(start + 60);
		if (count == 0)
		{
			return [];
		}

		var source = mdl;
		var rulesStart = start + mdl.Int(start + 64);
		if (rulesStart == start)
		{
			// Large models keep their animations, and the rules that belong to them, in the ANI file.
			var block = mdl.Int(start + 52);
			if (block <= 0 || block >= model.Header.AnimBlockCount || mdl.Int(start + 68) == 0 || ani.Value is not { } aniSource)
			{
				return null;
			}

			source = aniSource;
			rulesStart = mdl.Int(model.Header.AnimBlockOffset + block * 8L) + (long)mdl.Int(start + 68);
		}

		var rules = source.Entries(count, rulesStart, ruleSize).Select(rule => new MdlIkRule(
			Type: source.Int(rule + 4),
			ChainIndex: source.Int(rule + 8),
			BoneIndex: source.Int(rule + 12),
			Slot: source.Int(rule + 16),
			Height: source.Float(rule + 20),
			Radius: source.Float(rule + 24),
			Floor: source.Float(rule + 28),
			Position: source.Vector(rule + 32),
			Rotation: new Quaternion(source.Float(rule + 44), source.Float(rule + 48), source.Float(rule + 52), source.Float(rule + 56)),
			Start: source.Float(rule + 76),
			Peak: source.Float(rule + 80),
			Tail: source.Float(rule + 84),
			End: source.Float(rule + 88),
			Contact: source.Float(rule + 96),
			Attachment: source.TextFrom(rule, 120))).ToArray();
		return rules.Length == count && rules.All(rule => rule.Type is >= 1 and <= 6 && (uint)rule.ChainIndex < (uint)model.IkChains.Count) ? rules : null;
	}

	/// <summary>The bytes of a file. Reading outside of them gives zeros and empty text.</summary>
	private sealed class Source(byte[] data)
	{
		public byte Byte(long offset) => offset >= 0 && offset < data.Length ? data[offset] : (byte)0;

		public int Int(long offset) =>
			offset >= 0 && offset <= data.Length - 4 ? BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan((int)offset)) : 0;

		public float Float(long offset)
		{
			var value = BitConverter.Int32BitsToSingle(Int(offset));
			return float.IsFinite(value) ? value : 0;
		}

		public Vector3 Vector(long offset) => new(Float(offset), Float(offset + 4), Float(offset + 8));

		public Vector4 Row(long offset) => new(Vector(offset), Float(offset + 12));

		public string Text(long offset, int maxBytes = 512)
		{
			if (offset <= 0 || offset >= data.Length || maxBytes <= 0)
			{
				return string.Empty;
			}

			var bytes = data.AsSpan((int)offset, (int)Math.Min(maxBytes, data.Length - offset));
			var end = bytes.IndexOf((byte)0);
			return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]).Trim();
		}

		/// <summary>Reads text whose position is stored at <paramref name="field"/>, counted from the start of its struct.</summary>
		public string TextFrom(long start, int field) => Int(start + field) is var relative and not 0 ? Text(start + relative) : string.Empty;

		/// <summary>Gives the start of every entry. The count is stored at <paramref name="countOffset"/>, and the position right after it.</summary>
		public IEnumerable<long> Table(long start, int countOffset, int size) =>
			Entries(Int(start + countOffset), start + Int(start + countOffset + 4), size);

		public IEnumerable<long> Entries(int count, long tableStart, int size) =>
			count <= 0 || tableStart <= 0 || tableStart + (long)count * size > data.Length
				? []
				: Enumerable.Range(0, count).Select(index => tableStart + (long)index * size);
	}
}
