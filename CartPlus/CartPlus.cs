using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CartPlus;

[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
internal class CartPlus : BaseUnityPlugin
{
    public const string PluginGUID = "orax.CartPlus";
    public const string PluginName = "CartPlus";
    public const string PluginVersion = "0.1.0";

    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<bool> KeepCartAttached;
    internal static ConfigEntry<bool> UprightCartBeforeAttach;
    internal static ConfigEntry<KeyboardShortcut> Hotkey;
    internal static ConfigEntry<string> HotkeyText;
    internal static ConfigEntry<bool> AttachWithoutPointing;
    internal static ConfigEntry<float> HotkeyRadius;
    internal static ConfigEntry<bool> NoCartDamage;
    internal static ConfigEntry<bool> EnableLogs;
    private Harmony _harmony;

    private static Vagon _forceTarget;
    private static float _forceExpiresAt;
    private static readonly FieldInfo _vagonInstancesField = AccessTools.Field(
        typeof(Vagon),
        "m_instances"
    );
    private static List<Vagon> _vagonInstances;
    private static KeyCode _hotkeyMainKey = KeyCode.None;
    private static KeyCode[] _hotkeyModifiers = new KeyCode[0];

    private void Awake()
    {
        Log = base.Logger;
        if (ZNet.instance != null && ZNet.instance.IsDedicated())
        {
            Log.LogInfo("CartPlus is disabled on a dedicated server");
            enabled = false;
            return;
        }

        Enabled = Config.Bind("General", "Enabled", true, "Turn the mod on or off.");
        KeepCartAttached = Config.Bind(
            "General",
            "Keep cart attached",
            true,
            "Keep the cart attached while it is pulled."
        );
        UprightCartBeforeAttach = Config.Bind(
            "General",
            "Upright cart before attach",
            true,
            "Set the cart upright before attaching it."
        );
        Hotkey = Config.Bind(
            "General",
            "Hotkey to attach/detach",
            new KeyboardShortcut(KeyCode.V),
            "Attach or detach the pointed or nearest cart even when it is not in the right position."
        );
        Hotkey.SettingChanged += (_, _) => CacheHotkey();
        CacheHotkey();
        HotkeyText = Config.Bind(
            "General",
            "Hotkey text",
            "Attach/detach nearby cart in {radius} m",
            "Text shown after the hotkey in the cart hover text. Use {radius} to show Hotkey radius. Leave empty to hide the line."
        );
        AttachWithoutPointing = Config.Bind(
            "General",
            "Attach without pointing",
            true,
            "Allow the hotkey to attach a cart that is not under the cursor."
        );
        HotkeyRadius = Config.Bind(
            "General",
            "Hotkey radius",
            5f,
            new ConfigDescription(
                "Maximum distance in meters to find a cart with the hotkey when none is under the cursor.",
                new AcceptableValueRange<float>(1f, 30f)
            )
        );
        NoCartDamage = Config.Bind(
            "General",
            "No cart damage",
            true,
            "Prevent the cart from taking damage."
        );
        EnableLogs = Config.Bind(
            "General",
            "Enable logs",
            false,
            "Write diagnostic logs to the BepInEx console."
        );
        Log.LogInfo("CartPlus has landed");

        _harmony = new Harmony(PluginGUID);
        _harmony.PatchAll();
    }

    private void Update()
    {
        if (!Enabled.Value)
        {
            return;
        }

        if (CartLog.HasTelemetry)
        {
            CartLog.UpdateTelemetry();
        }

        if (_forceTarget != null && Time.time > _forceExpiresAt)
        {
            _forceTarget = null;
        }

        if (_hotkeyMainKey == KeyCode.None || !IsShortcutPressed() || IsInputBlocked())
        {
            return;
        }

        Player player = Player.m_localPlayer;
        if (player == null || player.IsDead())
        {
            return;
        }

        // The game only fills the hover object within interaction range, so a hovered cart is always close enough.
        Vagon vagon = FindHoveredCart(player);
        CartLog.LogInfo(
            $"[hotkey] hovered={CartLog.DescribeCart(vagon, player)} radius={HotkeyRadius.Value:F2} attachWithoutPointing={AttachWithoutPointing.Value}"
        );
        if (vagon == null)
        {
            float radius = Mathf.Max(0.1f, HotkeyRadius.Value);
            vagon = FindNearestCart(player, radius, attachedOnly: !AttachWithoutPointing.Value);
            CartLog.LogInfo(
                $"[hotkey] nearest={CartLog.DescribeCart(vagon, player)} radius={radius:F2}"
            );
            if (vagon == null)
            {
                return;
            }
        }

        if (vagon.IsAttached(player))
        {
            CartLog.LogInfo($"[hotkey] detach {CartLog.DescribeCart(vagon, player)}");
            vagon.Interact(player, hold: false, alt: false);
            return;
        }

        if (vagon.IsAttached() || vagon.InUse())
        {
            CartLog.LogInfo($"[hotkey] skip cart in use {CartLog.DescribeCart(vagon, player)}");
            return;
        }

        // The owner reads m_useRequester on its next Update; mark the request so CanAttach skips the position check.
        CartLog.LogInfo($"[hotkey] force attach {CartLog.DescribeCart(vagon, player)}");
        _forceTarget = vagon;
        _forceExpiresAt = Time.time + 5f;
        vagon.Interact(player, hold: false, alt: false);
    }

    private void OnDestroy()
    {
        CartCollision.RestoreIgnoredCollisions();
        _harmony?.UnpatchSelf();
    }

    private static Vagon FindHoveredCart(Player player)
    {
        GameObject hovered = player.GetHoverObject();
        Vagon vagon = hovered != null ? hovered.GetComponentInParent<Vagon>() : null;
        return vagon != null && vagon.m_attachPoint != null ? vagon : null;
    }

    private static Vagon FindNearestCart(Player player, float radius, bool attachedOnly)
    {
        List<Vagon> wagons = _vagonInstances;
        if (wagons == null)
        {
            wagons = _vagonInstancesField?.GetValue(null) as List<Vagon>;
            _vagonInstances = wagons;
        }
        if (wagons == null)
        {
            return null;
        }

        Vector3 origin = player.transform.position + Vector3.up;
        Vagon nearest = null;
        float nearestSqr = radius * radius;
        for (int i = 0; i < wagons.Count; i++)
        {
            Vagon vagon = wagons[i];
            if (vagon == null || !vagon.isActiveAndEnabled || vagon.m_attachPoint == null)
            {
                continue;
            }

            bool attachedToPlayer = vagon.IsAttached(player);
            if (!attachedToPlayer && (attachedOnly || vagon.InUse()))
            {
                continue;
            }

            float sqr = (vagon.m_attachPoint.position - origin).sqrMagnitude;
            if (sqr >= nearestSqr)
            {
                continue;
            }

            nearestSqr = sqr;
            nearest = vagon;
        }

        return nearest;
    }

    private static void CacheHotkey()
    {
        KeyboardShortcut shortcut = Hotkey.Value;
        _hotkeyMainKey = shortcut.MainKey;
        List<KeyCode> modifiers = new List<KeyCode>();
        foreach (KeyCode modifier in shortcut.Modifiers)
        {
            modifiers.Add(modifier);
        }
        _hotkeyModifiers = modifiers.ToArray();
    }

    private static bool IsShortcutPressed()
    {
        if (!Input.GetKeyDown(_hotkeyMainKey))
        {
            return false;
        }

        foreach (KeyCode modifier in _hotkeyModifiers)
        {
            if (!Input.GetKey(modifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInputBlocked()
    {
        return Console.IsVisible()
            || Menu.IsVisible()
            || TextInput.IsVisible()
            || InventoryGui.IsVisible()
            || Minimap.IsOpen()
            || StoreGui.IsVisible()
            || (Chat.instance != null && Chat.instance.HasFocus())
            || (TextViewer.instance != null && TextViewer.instance.IsVisible())
            || (ZNet.instance != null && ZNet.instance.InPasswordDialog())
            || Hud.InRadial();
    }

    internal static bool ConsumeForceAttach(Vagon vagon)
    {
        if (_forceTarget != vagon || Time.time > _forceExpiresAt)
        {
            return false;
        }

        _forceTarget = null;
        return true;
    }

    internal static void ClearForceAttach(Vagon vagon)
    {
        if (_forceTarget == vagon)
        {
            _forceTarget = null;
        }
    }

    internal static string DescribeShortcut(KeyboardShortcut shortcut)
    {
        if (shortcut.MainKey == KeyCode.None)
        {
            return string.Empty;
        }

        string text = shortcut.MainKey.ToString();
        foreach (KeyCode modifier in shortcut.Modifiers)
        {
            text = modifier + "+" + text;
        }

        return text;
    }
}
