namespace Meldeplattform.Web.Components.Pages;

public sealed class AdminAuditLoadContext : IDisposable
{
    private readonly object _sync = new();
    private CancellationTokenSource _componentLifetime = new();
    private CancellationTokenSource? _activeLoad;
    private long _loadSequence;
    private bool _disposed;

    public (CancellationToken Token, long Sequence) BeginLoad()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return (CancellationToken.None, 0);
            }

            var sequence = Interlocked.Increment(ref _loadSequence);
            _activeLoad?.Cancel();
            _activeLoad?.Dispose();
            _activeLoad = CancellationTokenSource.CreateLinkedTokenSource(_componentLifetime.Token);
            return (_activeLoad.Token, sequence);
        }
    }

    public bool IsCurrent(long sequence, CancellationToken token)
    {
        return !token.IsCancellationRequested &&
               sequence == Volatile.Read(ref _loadSequence);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _activeLoad?.Cancel();
            _activeLoad?.Dispose();
            _activeLoad = null;
            _componentLifetime.Cancel();
            _componentLifetime.Dispose();
        }
    }
}
