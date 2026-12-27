namespace Stunstick.App.IO;

/// <summary>
/// Writes a file under a temporary name beside its destination, and replaces the destination only when committed.
/// If writing fails or is canceled, an existing destination file stays as it was.
/// </summary>
internal sealed class StagedOutputFile : IAsyncDisposable
{
	private const int DefaultBufferSize = 1024 * 256;

	private readonly string destinationPath;
	private readonly string stagingPath;
	private bool committed;

	public StagedOutputFile(string destinationPath)
	{
		this.destinationPath = Path.GetFullPath(destinationPath);
		var directory = Path.GetDirectoryName(this.destinationPath)
			?? throw new ArgumentException("Destination must be a file path.", nameof(destinationPath));

		Directory.CreateDirectory(directory);
		stagingPath = Path.Combine(directory, $".{Path.GetRandomFileName()}.tmp");
		Stream = new FileStream(stagingPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, DefaultBufferSize, useAsync: true);
	}

	public FileStream Stream { get; }

	/// <summary>Closes the file without publishing it, so that several files can be committed together.</summary>
	public ValueTask FinishWritingAsync() => Stream.DisposeAsync();

	public async Task CommitAsync()
	{
		await FinishWritingAsync();
		File.Move(stagingPath, destinationPath, overwrite: true);
		committed = true;
	}

	public async ValueTask DisposeAsync()
	{
		await Stream.DisposeAsync();
		if (committed)
		{
			return;
		}

		try
		{
			File.Delete(stagingPath);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// Leaving a temporary file behind is better than hiding the error that brought us here.
		}
	}
}
