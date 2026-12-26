namespace PromptVcs.Core;

/// <summary>
/// Lets the pipeline say how far a build has got, without threading a progress
/// argument through every stage. The host subscribes around one pipeline run;
/// the listener follows that run's async calls only, so two runs never mix.
/// </summary>
public static class BuildProgress
{
    private static readonly AsyncLocal<Action<int, int, string>?> Listener = new();

    public static void Listen(Action<int, int, string> listener) => Listener.Value = listener;

    /// <param name="percent">How much is really finished.</param>
    /// <param name="ceiling">Where the next step lands; a progress bar may ease towards it while waiting.</param>
    /// <param name="message">What is happening now, in plain language.</param>
    public static void Report(int percent, int ceiling, string message) => Listener.Value?.Invoke(percent, ceiling, message);
}
