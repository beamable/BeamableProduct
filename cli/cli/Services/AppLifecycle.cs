namespace cli.Services;

public class AppLifecycle
{
	private readonly TaskCompletionSource _cancelCompleted = new TaskCompletionSource();
	
	public CancellationTokenSource Source { get; set; } = new CancellationTokenSource();

	public CancellationToken CancellationToken => Source.Token;

	public bool IsCancelled => Source.IsCancellationRequested;

	public void Cancel() => Source.Cancel();

	// Process-wide: `beam server serve` runs several invocations in one process, each with its own Ctrl+C handler, and
	// any one of them exiting ends them all.
	private static int _exitHolds;

	/// <summary>True while anything in this process holds Ctrl+C's hard exit (see <see cref="HoldExit"/>).</summary>
	public bool ExitHeld => Volatile.Read(ref _exitHolds) > 0;

	/// <summary>The longest a hold can keep Ctrl+C's hard exit waiting.</summary>
	public static readonly TimeSpan MaxExitHold = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Keeps Ctrl+C's hard exit (normally a quarter second after cancelling) waiting until the hold is disposed, for at
	/// most <see cref="MaxExitHold"/>, so cleanup that must outlive the command isn't cut short. A second Ctrl+C exits
	/// anyway.
	/// </summary>
	public IDisposable HoldExit()
	{
		Interlocked.Increment(ref _exitHolds);
		return new ExitHold(this);
	}

	private sealed class ExitHold : IDisposable
	{
		private AppLifecycle _owner;

		public ExitHold(AppLifecycle owner) => _owner = owner;

		public void Dispose()
		{
			var owner = Interlocked.Exchange(ref _owner, null);
			if (owner != null)
			{
				Interlocked.Decrement(ref _exitHolds);
			}
		}
	}
}
