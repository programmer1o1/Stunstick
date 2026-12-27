using Stunstick.Desktop;

namespace Stunstick.App.Tests;

public sealed class SingleInstanceTests
{
	[Fact]
	public async Task SecondLaunch_HandsItsFilesToTheFirst()
	{
		var file = Path.Combine(Environment.CurrentDirectory, $"single-instance-{Guid.NewGuid():N}.vpk");
		File.WriteAllText(file, string.Empty);
		try
		{
			var received = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
			Assert.True(SingleInstanceIpc.TryStartOrForward([]));
			SingleInstanceIpc.SetHandler(args => received.TrySetResult(args));

			// Another program may be running in a different folder, so the first one needs the whole path.
			Assert.False(SingleInstanceIpc.TryStartOrForward([Path.GetFileName(file), "--other"]));

			Assert.Equal([file, "--other"], await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
		}
		finally
		{
			SingleInstanceIpc.Stop();
			File.Delete(file);
		}
	}
}
