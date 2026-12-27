using System.Text;

namespace Stunstick.App.Toolchain;

internal static class ToolArgumentSplitter
{
	/// <summary>
	/// Splits text the way Windows splits a command line: a backslash is an ordinary character unless the run it
	/// belongs to ends at a quote, where each pair means one backslash and an odd one left over escapes the quote.
	/// </summary>
	public static IReadOnlyList<string> Split(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return Array.Empty<string>();
		}

		var args = new List<string>();
		var current = new StringBuilder();
		var hasCurrent = false;
		var inQuotes = false;

		for (var i = 0; i < text.Length; i++)
		{
			var ch = text[i];

			if (!inQuotes && char.IsWhiteSpace(ch))
			{
				if (hasCurrent)
				{
					args.Add(current.ToString());
					current.Clear();
					hasCurrent = false;
				}

				continue;
			}

			// An opening quote starts an argument even when nothing follows, so "" is passed on as an empty one.
			hasCurrent = true;

			if (ch == '"')
			{
				inQuotes = !inQuotes;
				continue;
			}

			if (ch != '\\')
			{
				current.Append(ch);
				continue;
			}

			var end = i;
			while (end < text.Length && text[end] == '\\')
			{
				end++;
			}

			var count = end - i;
			i = end - 1;
			if (end == text.Length || text[end] != '"')
			{
				current.Append('\\', count);
				continue;
			}

			current.Append('\\', count / 2);
			if (count % 2 != 0)
			{
				current.Append('"');
				i = end;
			}
		}

		if (hasCurrent)
		{
			args.Add(current.ToString());
		}

		return args;
	}
}
