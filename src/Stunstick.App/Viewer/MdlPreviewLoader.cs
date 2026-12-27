using Stunstick.Core.IO;
using Stunstick.Core.Mdl;
using Stunstick.Core.Phy;
using Stunstick.Core.Vtx;
using Stunstick.Core.Vvd;
using Stunstick.App.Decompile;
using System.Numerics;

namespace Stunstick.App.Viewer;

public sealed record MdlPreviewResult(
	string MdlPath,
	MdlModel Model,
	int LodIndex,
	int MaxLodCount,
	ModelGeometry? MeshGeometry,
	string? MeshError,
	ModelGeometry? PhysicsGeometry,
	string? PhysicsError,
	PhyHeader? PhysicsHeader,
	int PhysicsSolidsRead,
	int PhysicsConvexMeshesRead);

public static class MdlPreviewLoader
{
	private const uint IdstId = 0x54534449; // "IDST"
	private const uint MdlzId = 0x5A4C444D; // "MDLZ"

	public static Task<MdlPreviewResult> LoadAsync(string mdlPath, int lodIndex = 0, bool includePhysics = true, CancellationToken cancellationToken = default)
	{
		return Task.Run(() => Load(mdlPath, lodIndex, includePhysics, cancellationToken), cancellationToken);
	}

	public static MdlPreviewResult Load(string mdlPath, int lodIndex = 0, bool includePhysics = true, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(mdlPath))
		{
			throw new ArgumentException("MDL path is required.", nameof(mdlPath));
		}

		if (!File.Exists(mdlPath))
		{
			throw new FileNotFoundException("MDL file not found.", mdlPath);
		}

		var fullPath = Path.GetFullPath(mdlPath);
		var (id, version) = ReadMdlSignature(fullPath);
		if (id == MdlzId && version == 14)
		{
			throw new NotSupportedException("MDLZ (compressed GoldSrc) is not supported for preview yet.");
		}

		if (id != IdstId)
		{
			throw new NotSupportedException(MdlConstants.DescribeUnsupportedSignature(id));
		}

		if (version == 10)
		{
			throw new NotSupportedException("GoldSrc MDL preview is not supported yet.");
		}

		var model = MdlReader.Read(fullPath);

		ModelGeometry? meshGeometry = null;
		string? meshError = null;
		var maxLodCount = 0;

		try
		{
			var vvd = MdlModelGeometryLoader.LoadVvd(model, fullPath);
			var vtx = MdlModelGeometryLoader.LoadVtx(model, fullPath);
			maxLodCount = GetMaxLodCount(vtx);

			meshGeometry = MdlModelGeometryLoader.BuildMeshGeometry(model, vvd, vtx, lodIndex, cancellationToken);
		}
		catch (Exception ex)
		{
			meshError = ex.Message;
		}

		ModelGeometry? physicsGeometry = null;
		string? physicsError = null;
		PhyHeader? physicsHeader = null;
		var physicsSolidsRead = 0;
		var physicsConvexMeshesRead = 0;

		if (includePhysics)
		{
			try
			{
				var phy = TryLoadPhy(model, fullPath);
				if (phy is null)
				{
					physicsError = "PHY file not found.";
				}
				else
				{
					physicsHeader = phy.Header;
					physicsSolidsRead = phy.Solids.Count;
					foreach (var solid in phy.Solids)
					{
						physicsConvexMeshesRead += solid.ConvexMeshes.Count;
					}

					physicsGeometry = BuildPhysicsGeometry(model, phy, cancellationToken);
				}
			}
			catch (Exception ex)
			{
				physicsError = ex.Message;
			}
		}

		return new MdlPreviewResult(
			MdlPath: fullPath,
			Model: model,
			LodIndex: lodIndex,
			MaxLodCount: maxLodCount,
			MeshGeometry: meshGeometry,
			MeshError: meshError,
			PhysicsGeometry: physicsGeometry,
			PhysicsError: physicsError,
			PhysicsHeader: physicsHeader,
			PhysicsSolidsRead: physicsSolidsRead,
			PhysicsConvexMeshesRead: physicsConvexMeshesRead);
	}

	private static int GetMaxLodCount(VtxFile vtx)
	{
		var max = 0;
		foreach (var bodyPart in vtx.BodyParts)
		{
			foreach (var model in bodyPart.Models)
			{
				max = Math.Max(max, model.Lods.Count);
			}
		}

		return max;
	}

	private static PhyFile? TryLoadPhy(MdlModel model, string mdlPath)
	{
		if (model.Header.Version == 53)
		{
			using var mdlStream = new FileStream(mdlPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			if (MdlV53EmbeddedSectionsReader.TryRead(mdlStream, out var embedded))
			{
				if (embedded.PhyOffset > 0 && embedded.PhySize > 0)
				{
					using var phyStream = new BoundedReadOnlyStream(mdlStream, embedded.PhyOffset, embedded.PhySize);
					return PhyReader.Read(phyStream, sourcePath: mdlPath + "#phy");
				}
			}
		}

		var directoryPath = Path.GetDirectoryName(mdlPath) ?? ".";
		var baseName = Path.GetFileNameWithoutExtension(mdlPath);
		var phyPath = Path.Combine(directoryPath, baseName + ".phy");
		if (!File.Exists(phyPath))
		{
			return null;
		}

		return PhyReader.Read(phyPath);
	}

	private static ModelGeometry BuildPhysicsGeometry(MdlModel model, PhyFile phy, CancellationToken cancellationToken)
	{
		var triangles = new List<ModelTriangle>(capacity: Math.Min(1024 * 16, phy.Solids.Count * 2048));

		var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
		var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

		var bones = model.Bones;

		var toReference = MdlDecompiler.GetPhysicsTransform(model, phy, cancellationToken);

		for (var solidIndex = 0; solidIndex < phy.Solids.Count; solidIndex++)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var solid = phy.Solids[solidIndex];
			var vertices = solid.Vertices;

			for (var meshIndex = 0; meshIndex < solid.ConvexMeshes.Count; meshIndex++)
			{
				cancellationToken.ThrowIfCancellationRequested();

				var mesh = solid.ConvexMeshes[meshIndex];

				// Match old Crowbar behavior: skip convex meshes that have children.
				if ((mesh.Flags & 3) > 0)
				{
					continue;
				}

				var boneIndex = MdlDecompiler.GetPhysicsBoneIndex(bones, mesh.BoneIndex);
				var bone = (uint)boneIndex < (uint)bones.Count ? bones[boneIndex] : bones[0];

				for (var faceIndex = 0; faceIndex < mesh.Faces.Count; faceIndex++)
				{
					var face = mesh.Faces[faceIndex];
					var i0 = (int)face.VertexIndex0;
					var i1 = (int)face.VertexIndex1;
					var i2 = (int)face.VertexIndex2;

					if ((uint)i0 >= (uint)vertices.Count ||
						(uint)i1 >= (uint)vertices.Count ||
						(uint)i2 >= (uint)vertices.Count)
					{
						continue;
					}

					var p0 = toReference(bone, vertices[i0]);
					var p1 = toReference(bone, vertices[i1]);
					var p2 = toReference(bone, vertices[i2]);

					var normal = Vector3.Cross(p1 - p0, p2 - p0);
					if (normal.LengthSquared() > 0)
					{
						normal = Vector3.Normalize(normal);
					}

					triangles.Add(new ModelTriangle(p0, p1, p2, normal, MaterialIndex: -1));

					min = Vector3.Min(min, p0);
					min = Vector3.Min(min, p1);
					min = Vector3.Min(min, p2);
					max = Vector3.Max(max, p0);
					max = Vector3.Max(max, p1);
					max = Vector3.Max(max, p2);
				}
			}
		}

		if (triangles.Count == 0)
		{
			throw new InvalidDataException("No physics triangles found in PHY.");
		}

		return new ModelGeometry(triangles, min, max);
	}

	private static (uint Id, int Version) ReadMdlSignature(string mdlPath)
	{
		using var stream = new FileStream(mdlPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		if (stream.Length < 8)
		{
			return (0, 0);
		}

		using var reader = new BinaryReader(stream);
		stream.Seek(0, SeekOrigin.Begin);
		var id = reader.ReadUInt32();
		var version = reader.ReadInt32();
		return (id, version);
	}
}
