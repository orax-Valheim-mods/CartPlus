using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CartPlus;

[HarmonyPatch(typeof(Vagon))]
internal static class VagonPatches
{
    // Keep an attached cart hitched while the player pulls it, and allow a forced attach from the hotkey.
    [HarmonyPatch("CanAttach")]
    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static bool CanAttachPrefix(Vagon __instance, GameObject go, ref bool __result)
    {
        if (!CartPlus.Enabled.Value)
        {
            return true;
        }

        Character character = go != null ? go.GetComponent<Character>() : null;
        if (character == null)
        {
            return true;
        }

        bool force = CartPlus.ConsumeForceAttach(__instance);
        bool attached = __instance.IsAttached(character);
        if (force)
        {
            CartLog.LogInfo(
                $"[CanAttach] force cart={__instance.name}#{__instance.GetInstanceID()} attached={attached} "
                    + $"dead={character.IsDead()} teleporting={character.IsTeleporting()}"
            );
        }

        if (!force && !attached)
        {
            if (!character.IsDead() && !character.IsTeleporting())
            {
                CartUpright.UprightCart(__instance, character);
            }
            return true;
        }

        if (character.IsDead() || character.IsTeleporting())
        {
            __result = false;
            return false;
        }

        if (!attached)
        {
            CartUpright.UprightCart(__instance, character);
        }

        if (force && __instance.m_attachPoint != null)
        {
            Vector3 target = character.transform.TransformPoint(__instance.m_attachOffset);
            float distance = Vector3.Distance(target, __instance.m_attachPoint.position);
            if (distance > __instance.m_detachDistance)
            {
                CartTeleport.TeleportCartToPlayer(__instance, character);
            }
        }

        if (force || CartPlus.KeepCartAttached.Value)
        {
            __result = true;
            return false;
        }

        return true;
    }

    // Prevent the attachment joint from breaking under load, without leaving m_breakForce modified.
    [HarmonyPatch("AttachTo")]
    [HarmonyPrefix]
    private static void AttachToPrefix(Vagon __instance, GameObject go, out float __state)
    {
        __state = __instance.m_breakForce;
        if (CartPlus.Enabled.Value && go != null)
        {
            CartUpright.UprightCart(__instance, go.GetComponent<Character>());
        }

        float distance = -1f;
        if (go != null && __instance.m_attachPoint != null)
        {
            Vector3 target = go.transform.position + __instance.m_attachOffset;
            distance = Vector3.Distance(target, __instance.m_attachPoint.position);
        }

        CartLog.LogInfo(
            $"[AttachTo] pre cart={__instance.name}#{__instance.GetInstanceID()} player={go?.name} "
                + $"dist={distance:F2} breakForce={__state} keep={CartPlus.KeepCartAttached.Value}"
        );
        if (!CartPlus.Enabled.Value || !CartPlus.KeepCartAttached.Value)
        {
            return;
        }

        __instance.m_breakForce = float.PositiveInfinity;
    }

    // Restore m_breakForce and ignore collisions between the attached player and the cart.
    [HarmonyPatch("AttachTo")]
    [HarmonyPostfix]
    private static void AttachToPostfix(Vagon __instance, GameObject go, float __state)
    {
        __instance.m_breakForce = __state;
        if (!CartPlus.Enabled.Value || go == null)
        {
            return;
        }

        CartCollision.IgnorePlayerCartCollisions(__instance, go.GetComponent<Character>());
        CartLog.StartTelemetry(__instance);
    }

    [HarmonyPatch("Detach")]
    [HarmonyPostfix]
    private static void DetachPostfix(Vagon __instance)
    {
        CartLog.LogInfo($"[Detach] cart={__instance.name}#{__instance.GetInstanceID()}");
        CartCollision.RestoreCollisionsFor(__instance);
    }

    [HarmonyPatch("RPC_RequestDenied")]
    [HarmonyPostfix]
    private static void RpcRequestDeniedPostfix(Vagon __instance)
    {
        CartPlus.ClearForceAttach(__instance);
    }

    // Show the attach/detach hotkey while the player points at a cart.
    [HarmonyPatch("GetHoverText")]
    [HarmonyPostfix]
    private static void GetHoverTextPostfix(Vagon __instance, ref string __result)
    {
        if (!CartPlus.Enabled.Value)
        {
            return;
        }

        KeyboardShortcut shortcut = CartPlus.Hotkey.Value;
        if (shortcut.MainKey == KeyCode.None)
        {
            return;
        }

        string text = CartPlus.HotkeyText.Value;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        float radius = Mathf.Max(0.1f, CartPlus.HotkeyRadius.Value);
        text = text.Replace("{radius}", radius.ToString("0.##"));
        string key = CartPlus.DescribeShortcut(shortcut);
        __result += $"\n[<color=yellow><b>{key}</b></color>] {text}";
    }
}
