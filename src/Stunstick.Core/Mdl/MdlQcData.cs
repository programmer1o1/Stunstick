using System.Numerics;

namespace Stunstick.Core.Mdl;

/// <summary>The settings in an MDL that only matter when its QC file is written again.</summary>
public sealed record MdlQcData(
	int Flags,
	byte DirectionalLightDot,
	Vector3 EyePosition,
	Vector3 IllumPosition,
	int IllumPositionAttachment,
	float MaxEyeDeflectionCosine,
	Vector3 HullMin,
	Vector3 HullMax,
	Vector3 ViewMin,
	Vector3 ViewMax,
	string SurfaceProp,
	int Contents,
	string KeyValues,
	IReadOnlyList<MdlBoneSurface> Bones,
	IReadOnlyList<MdlBoneController> BoneControllers,
	IReadOnlyList<MdlAttachment> Attachments,
	IReadOnlyList<MdlHitboxSet> HitboxSets,
	IReadOnlyList<MdlPoseParameter> PoseParameters,
	IReadOnlyList<MdlIkLock> IkAutoplayLocks,
	IReadOnlyList<string> IncludeModels,
	IReadOnlyList<string> NodeNames,
	IReadOnlyList<MdlSequenceQcData> Sequences,
	IReadOnlyList<IReadOnlyList<MdlIkRule>?> AnimationIkRules
);

public sealed record MdlBoneSurface(string SurfaceProp, int Contents);

public sealed record MdlBoneController(int BoneIndex, int Type, float Start, float End, int InputField);

/// <param name="Rows">The three rows of the attachment's matrix. W is the position.</param>
public sealed record MdlAttachment(string Name, int Flags, int BoneIndex, IReadOnlyList<Vector4> Rows);

public sealed record MdlHitboxSet(string Name, IReadOnlyList<MdlHitbox> Hitboxes);

/// <param name="CapsuleRadius">Only used by CS:GO. Other games leave it at 0.</param>
public sealed record MdlHitbox(int BoneIndex, int Group, Vector3 Min, Vector3 Max, string Name, Vector3 CapsuleAngles, float CapsuleRadius);

public sealed record MdlPoseParameter(string Name, float Start, float End, float Loop);

public sealed record MdlIkLock(int ChainIndex, float PositionWeight, float RotationWeight);

public sealed record MdlSequenceQcData(
	string Activity,
	int ActivityWeight,
	float FadeInTime,
	float FadeOutTime,
	int EntryNode,
	int ExitNode,
	int NodeFlags,
	string KeyValues,
	int CyclePoseIndex,
	IReadOnlyList<string> ActivityModifiers,
	IReadOnlyList<MdlSequenceEvent> Events,
	IReadOnlyList<MdlAutoLayer> Layers,
	IReadOnlyList<MdlIkLock> IkLocks
);

public sealed record MdlSequenceEvent(string Name, float Cycle, string Options);

public sealed record MdlAutoLayer(int SequenceIndex, int PoseIndex, int Flags, float Start, float Peak, float Tail, float End);

public sealed record MdlIkRule(
	int Type,
	int ChainIndex,
	int BoneIndex,
	int Slot,
	float Height,
	float Radius,
	float Floor,
	Vector3 Position,
	Quaternion Rotation,
	float Start,
	float Peak,
	float Tail,
	float End,
	float Contact,
	string Attachment
);
