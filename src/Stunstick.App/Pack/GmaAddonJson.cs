using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Stunstick.App.Pack;

/// <summary>Creates the addon.json that describes a Garry's Mod addon.</summary>
public static class GmaAddonJson
{
	public const string DefaultType = "ServerContent";

	/// <summary>The addon types that GMAD accepts. It refuses an addon.json without one.</summary>
	public static IReadOnlyList<string> Types { get; } =
		[DefaultType, "gamemode", "map", "weapon", "vehicle", "npc", "entity", "tool", "effects", "model"];

	public const int MaxTags = 2;

	/// <summary>The addon tags that GMAD accepts, in any case. It refuses other tags, or more than <see cref="MaxTags"/>.</summary>
	public static IReadOnlyList<string> Tags { get; } =
		["fun", "roleplay", "scenic", "movie", "realism", "cartoon", "water", "comic", "build"];

	/// <exception cref="InvalidDataException">The type is not one that GMAD accepts.</exception>
	public static string Create(
		string title,
		string? type = null,
		string? description = null,
		string? author = null,
		uint version = 1,
		IReadOnlyList<string>? tags = null,
		IReadOnlyList<string>? ignore = null)
	{
		var requestedType = string.IsNullOrWhiteSpace(type) ? DefaultType : type.Trim();
		var knownType = Types.FirstOrDefault(known => string.Equals(known, requestedType, StringComparison.OrdinalIgnoreCase))
			?? throw new InvalidDataException($"Unknown Garry's Mod addon type \"{requestedType}\". Use one of: {string.Join(", ", Types)}.");

		return JsonSerializer.Serialize(
			new
			{
				title,
				description = description ?? string.Empty,
				author = author ?? string.Empty,
				version,
				type = knownType,
				tags = tags ?? [],
				ignore = ignore ?? []
			},
			new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() });
	}
}
