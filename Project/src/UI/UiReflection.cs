using System;
using System.Reflection;
using ChairLib.Platform;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace ChairLib.UI;

/// <summary>
/// Shared cached reflection helpers for UI component types not referenced directly at compile time
/// (such as <c>TextMeshProUGUI</c> and <c>BoxCollider2D</c>).
/// </summary>
internal static class UiReflection
{
    private static PropertyInfo? _tmpTextProperty;
    private static Type? _tmpComponentType;
    private static Il2CppSystem.Type? _tmpIl2CppType;
    private static bool _tmpResolved;

    private static PropertyInfo? _colliderEnabledProperty;
    private static Type? _colliderType;
    private static Il2CppSystem.Type? _colliderIl2CppType;
    private static bool _colliderResolved;

    internal static void TryEnableCollider(GameObject go)
    {
        try
        {
            if (!_colliderResolved)
            {
                _colliderResolved = true;
                _colliderType = FindType("UnityEngine.BoxCollider2D");
                if (_colliderType != null)
                {
                    _colliderIl2CppType = Il2CppType.From(_colliderType);
                    _colliderEnabledProperty = _colliderType.GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
                }
            }

            if (_colliderType == null || _colliderIl2CppType == null || _colliderEnabledProperty == null)
                return;

            var comp = go.GetComponent(_colliderIl2CppType);
            if (comp == null) return;

            var typed = Activator.CreateInstance(_colliderType, comp.Pointer);
            if (typed != null)
                _colliderEnabledProperty.SetValue(typed, true);
        }
        catch
        {
            // Non-fatal collider toggle failure.
        }
    }

    internal static void TrySetTmpText(GameObject go, string text)
    {
        try
        {
            if (!_tmpResolved)
            {
                _tmpResolved = true;
                _tmpComponentType = FindType("TMPro.TextMeshProUGUI", "Il2CppTMPro.TextMeshProUGUI");
                if (_tmpComponentType != null)
                {
                    _tmpIl2CppType = Il2CppType.From(_tmpComponentType);
                    _tmpTextProperty = _tmpComponentType.GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                }
            }

            if (_tmpComponentType == null || _tmpIl2CppType == null || _tmpTextProperty == null)
                return;

            var comps = go.GetComponentsInChildren(_tmpIl2CppType, true);
            if (comps == null) return;

            for (int i = 0; i < comps.Length; i++)
            {
                var comp = comps[i];
                if (comp == null) continue;
                var typed = Activator.CreateInstance(_tmpComponentType, comp.Pointer);
                if (typed != null)
                    _tmpTextProperty.SetValue(typed, text);
            }
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to set TMP text '{text}' on '{go.name}': {ex.Message}");
        }
    }

    internal static Type? FindType(params string[] fullNames)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int n = 0; n < fullNames.Length; n++)
        {
            string name = fullNames[n];
            for (int i = 0; i < assemblies.Length; i++)
            {
                var t = assemblies[i].GetType(name, throwOnError: false);
                if (t != null) return t;
            }
        }
        return null;
    }
}
