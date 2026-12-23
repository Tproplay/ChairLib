using System;
using System.Reflection;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Late-bound bridge and Harmony patch for <c>InGameText.ShowText</c>, avoiding a hard
/// compile-time dependency on <c>Core.dll</c> / <c>Il2CppCore.dll</c>.
/// Uses a scoped suppression depth counter so <c>BanMix</c> cannot leave a sticky flag armed.
/// </summary>
[HarmonyPatch]
internal static class InGameTextPatches
{
    private static int _suppressUnlockHintDepth;

    private static Type? _inGameTextType;
    private static PropertyInfo? _instanceProp;
    private static MethodInfo? _showTextMethod;
    private static bool _resolved;

    internal static void BeginSuppressUnlockHint() => _suppressUnlockHintDepth++;

    internal static void EndSuppressUnlockHint()
    {
        if (_suppressUnlockHintDepth > 0)
            _suppressUnlockHintDepth--;
    }

    private static bool Prepare() => ResolveTarget() != null;

    private static MethodBase? TargetMethod() => ResolveTarget();

    private static MethodInfo? ResolveTarget()
    {
        if (_resolved) return _showTextMethod;
        _resolved = true;

        _inGameTextType = FindType("InGameText", "Il2Cpp.InGameText", "Il2CppCore.InGameText");
        if (_inGameTextType == null) return null;

        _instanceProp = _inGameTextType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        _showTextMethod = _inGameTextType.GetMethod("ShowText", new[] { typeof(string), typeof(float), typeof(bool) });
        return _showTextMethod;
    }

    private static Type? FindType(params string[] fullNames)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int n = 0; n < fullNames.Length; n++)
        {
            string name = fullNames[n];
            for (int i = 0; i < assemblies.Length; i++)
            {
                var type = assemblies[i].GetType(name, throwOnError: false);
                if (type != null) return type;
            }
        }
        return null;
    }

    internal static void Show(string text, float duration)
    {
        try
        {
            var method = ResolveTarget();
            if (method == null || _instanceProp == null) return;
            var instance = _instanceProp.GetValue(null);
            if (instance == null) return;
            method.Invoke(instance, new object[] { text, duration, false });
        }
        catch
        {
            // Non-fatal UI notification failure.
        }
    }

    [HarmonyPrefix]
    private static bool Prefix(string text, float time)
    {
        if (_suppressUnlockHintDepth > 0 && text == "通关挑战模式解锁配方" && time == 7f)
            return false;
        return true;
    }
}
