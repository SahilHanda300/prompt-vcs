using System.Collections.Concurrent;

namespace PromptVcs.McpServer.Services;

public sealed record BuildProgressState(int Percent, int Ceiling, string Message);

/// <summary>
/// Progress of the builds running right now, in memory only. Deliberately apart
/// from ServerStore, whose lock is held for a whole build.
/// </summary>
public class BuildProgressTracker
{
    private readonly ConcurrentDictionary<(string User, string PromptId), Run> _runs = new();

    public Run Start(string username, string promptId)
    {
        var run = new Run(this, (username, promptId));
        // A second submit of the same prompt waits its turn and stays
        // untracked, so it can't overwrite the running build's progress.
        _runs.TryAdd((username, promptId), run);
        return run;
    }

    public BuildProgressState? Find(string username, string promptId) =>
        _runs.TryGetValue((username, promptId), out var run) ? run.State : null;

    public sealed class Run : IDisposable
    {
        private readonly BuildProgressTracker _tracker;
        private readonly (string, string) _key;
        private readonly object _gate = new();

        internal Run(BuildProgressTracker tracker, (string, string) key)
        {
            _tracker = tracker;
            _key = key;
        }

        public BuildProgressState State { get; private set; } = new(0, 2, "Starting");

        /// Parallel steps can report out of order, so progress never goes back.
        public void Report(int percent, int ceiling, string message)
        {
            lock (_gate)
            {
                if (percent >= State.Percent) State = new(percent, ceiling, message);
            }
        }

        public void Dispose() => _tracker._runs.TryRemove(KeyValuePair.Create(_key, this));
    }
}
