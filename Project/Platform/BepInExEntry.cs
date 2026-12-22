#if BEPINEX
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace ChairLib.Platform;

[BepInPlugin(Core.Guid, Core.Name, Core.Version)]
public sealed class BepInExEntry : BasePlugin
{
    private Harmony? _harmony;

    public override void Load()
    {
        ChairLog.Bind(
            msg => Log.LogInfo(msg),
            msg => Log.LogWarning(msg),
            msg => Log.LogError(msg));

        _harmony = new Harmony(Core.Guid);
        Core.Initialize(_harmony);
    }

    public override bool Unload()
    {
        _harmony?.UnpatchSelf();
        return base.Unload();
    }
}
#endif
