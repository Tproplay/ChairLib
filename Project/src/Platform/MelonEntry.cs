#if MELONLOADER
using System.IO;
using ChairLib.Assets;
using ChairLib.Platform;
using MelonLoader;

[assembly: MelonInfo(typeof(MelonEntry), ChairLib.Core.Name, ChairLib.Core.Version, ChairLib.Core.Author)]
[assembly: MelonGame("LanPiaoPiao", "PlantsVsZombiesRH")]
[assembly: HarmonyDontPatchAll]

namespace ChairLib.Platform;

public sealed class MelonEntry : MelonMod
{
    public override void OnInitializeMelon()
    {
        ChairLog.Bind(
            msg => LoggerInstance.Msg(msg),
            msg => LoggerInstance.Warning(msg),
            msg => LoggerInstance.Error(msg));

        Core.Initialize(HarmonyInstance);
    }

    public override void OnLateUpdate()
    {
        AtlasSkinCloner.TickActiveInstances();
    }

    public override void OnDeinitializeMelon()
    {
        Core.Shutdown();
    }
}
#endif
