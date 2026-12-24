#if BEPINEX
using BepInEx;
using BepInEx.Unity.IL2CPP;
using ChairLib.Assets;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace ChairLib.Platform;

[BepInPlugin(Core.Guid, Core.Name, Core.Version)]
public sealed class BepInExEntry : BasePlugin
{
    private Harmony? _harmony;
    private UnityAction? _beforeRenderHandler;

    public override void Load()
    {
        ChairLog.Bind(
            msg => Log.LogInfo(msg),
            msg => Log.LogWarning(msg),
            msg => Log.LogError(msg));

        _harmony = new Harmony(Core.Guid);
        Core.Initialize(_harmony);

        _beforeRenderHandler = (System.Action)AtlasSkinCloner.TickActiveInstances;
        Application.add_onBeforeRender(_beforeRenderHandler);
    }

    public override bool Unload()
    {
        if (_beforeRenderHandler is not null)
        {
            Application.remove_onBeforeRender(_beforeRenderHandler);
            _beforeRenderHandler = null;
        }
        _harmony?.UnpatchSelf();
        return base.Unload();
    }
}
#endif
