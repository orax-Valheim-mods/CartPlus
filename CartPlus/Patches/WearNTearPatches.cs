using HarmonyLib;

namespace CartPlus;

[HarmonyPatch(typeof(WearNTear))]
internal static class WearNTearPatches
{
    // Stop damage requests before they are sent to the owner.
    [HarmonyPatch("Damage")]
    [HarmonyPrefix]
    private static bool DamagePrefix(WearNTear __instance)
    {
        return !ShouldBlockDamage(__instance);
    }

    // Stop incoming damage processing and its effects on carts.
    [HarmonyPatch("RPC_Damage")]
    [HarmonyPrefix]
    private static bool RpcDamagePrefix(WearNTear __instance)
    {
        return !ShouldBlockDamage(__instance);
    }

    // Stop environmental wear from lowering cart health.
    [HarmonyPatch("ApplyDamage")]
    [HarmonyPrefix]
    private static bool ApplyDamagePrefix(WearNTear __instance)
    {
        return !ShouldBlockDamage(__instance);
    }

    private static bool ShouldBlockDamage(WearNTear wearNTear)
    {
        if (!CartPlus.Enabled.Value || !CartPlus.NoCartDamage.Value)
        {
            return false;
        }

        return wearNTear.GetComponentInParent<Vagon>() != null;
    }
}
