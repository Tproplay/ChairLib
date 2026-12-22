using System;

namespace ChairLib.Platform;

/// <summary>
/// Unified logging facade over MelonLoader and BepInEx loggers.
/// </summary>
public static class ChairLog
{
    private static Action<string>? _info;
    private static Action<string>? _warn;
    private static Action<string>? _error;

    internal static void Bind(Action<string> info, Action<string> warn, Action<string> error)
    {
        _info = info;
        _warn = warn;
        _error = error;
    }

    public static void Info(string message) => _info?.Invoke(message);
    public static void Warn(string message) => _warn?.Invoke(message);
    public static void Error(string message) => _error?.Invoke(message);
}
