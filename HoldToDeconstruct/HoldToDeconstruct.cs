using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HoldToDeconstruct;

[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
internal class HoldToDeconstruct : BaseUnityPlugin
{
    public const string PluginGUID = "orax.HoldToDeconstruct";
    public const string PluginName = "HoldToDeconstruct";
    public const string PluginVersion = "0.1.0";

    internal static ManualLogSource Log;

    internal static ConfigEntry<bool> Enable;
    internal static ConfigEntry<float> RepeatDelay;
    internal static ConfigEntry<bool> RequireCursorMovement;
    internal static ConfigEntry<float> CursorMoveThreshold;
    internal static ConfigEntry<bool> RequireExtraKey;
    internal static ConfigEntry<KeyCode> ExtraKey;
    internal static ConfigEntry<bool> Debug;

    private Harmony _harmony;

    private void Awake()
    {
        Log = base.Logger;

        Enable = Config.Bind(
            "General",
            "Enable",
            true,
            "Enable the mod. When off, you must press the Remove button for each piece."
        );
        RepeatDelay = Config.Bind(
            "General",
            "RepeatDelay",
            0.25f,
            new ConfigDescription(
                "Seconds between two deconstructions. The Remove button must also be held "
                    + "this long before the mod repeats. A normal click is not changed.",
                new AcceptableValueRange<float>(0.05f, 3f)
            )
        );
        RequireCursorMovement = Config.Bind(
            "General",
            "RequireCursorMovement",
            true,
            "Deconstruct again only after the cursor moves."
        );
        CursorMoveThreshold = Config.Bind(
            "General",
            "CursorMoveThreshold",
            3f,
            new ConfigDescription(
                "Cursor movement needed before the next deconstruction, in degrees.",
                new AcceptableValueRange<float>(0.1f, 45f)
            )
        );
        RequireExtraKey = Config.Bind(
            "General",
            "RequireExtraKey",
            false,
            "Hold ExtraKey, together with the Remove button, to deconstruct more than one piece."
        );
        ExtraKey = Config.Bind("General", "ExtraKey", KeyCode.LeftAlt, BuildExtraKeyDescription());
        Debug = Config.Bind(
            "General",
            "Debug",
            false,
            "Write the key state to the log while the Remove button is held. "
                + "Use it to find out why a key does not work."
        );

        if (RequireExtraKey.Value && ExtraKey.Value == KeyCode.None)
        {
            Log.LogWarning(
                "RequireExtraKey is on, but ExtraKey is empty. The extra key is ignored."
            );
        }
        string altPlaceKey = GetAltPlaceKeyName();
        if (
            RequireExtraKey.Value
            && altPlaceKey != null
            && string.Equals(
                ExtraKey.Value.ToString(),
                altPlaceKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            Log.LogWarning(
                "ExtraKey "
                    + ExtraKey.Value
                    + " is the game's Alt place key (copy piece). The mod does not repeat with "
                    + "this key. Use another key."
            );
        }

        Log.LogInfo("HoldToDeconstruct has landed");

        _harmony = new Harmony(PluginGUID);
        _harmony.PatchAll();
    }

    private void OnDestroy()
    {
        _harmony?.UnpatchSelf();
    }

    private const string ExtraKeyBaseDescription =
        "The extra key to hold. One key only, written as a KeyCode name, for example LeftAlt or "
        + "Keypad4. The key for Alt place (copy piece) cannot be used, because the game copies the "
        + "piece instead of removing it.";

    /// <summary>
    /// Adds the key that this game uses for Alt place to the description of ExtraKey.
    /// </summary>
    private static string BuildExtraKeyDescription()
    {
        string altPlaceKey = GetAltPlaceKeyName();
        if (altPlaceKey == null)
        {
            return ExtraKeyBaseDescription + " In vanilla, Alt place is Left Shift.";
        }
        return ExtraKeyBaseDescription + " In this game, Alt place is " + altPlaceKey + ".";
    }

    /// <summary>
    /// Reads the key bound to Alt place from the bindings that the game saved. The value looks
    /// like "&lt;Keyboard&gt;/LeftShift". Returns null when the game has no saved binding.
    /// </summary>
    private static string GetAltPlaceKeyName()
    {
        string path = PlayerPrefs.GetString("kbmBinding_AltPlace", string.Empty);
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }
        int slash = path.LastIndexOf('/');
        string keyName = slash >= 0 ? path.Substring(slash + 1) : path;
        if (string.IsNullOrEmpty(keyName) || keyName == "None")
        {
            return null;
        }
        foreach (string name in Enum.GetNames(typeof(KeyCode)))
        {
            if (string.Equals(name, keyName, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }
        return keyName;
    }
}

/// <summary>
/// The game removes one piece when the Remove button is released. While that button is held,
/// this patch keeps the game's remove timer fresh, so the game repeats its own removal (same
/// checks, stamina, tool durability and effects) on the next piece under the crosshair.
/// A click is short, so the patch does nothing: the game removes one piece on release, as
/// before. The patch starts only after the button is held for RepeatDelay.
/// </summary>
[HarmonyPatch(typeof(Player), "UpdatePlacement")]
internal static class PlayerRemoveHoldPatch
{
    private const float VanillaRemoveDelay = 0.25f;
    private const float ConsumedRemoveTime = -9999f;

    private static readonly AccessTools.FieldRef<Player, float> RemovePressedTime =
        AccessTools.FieldRefAccess<Player, float>("m_removePressedTime");

    private static readonly AccessTools.FieldRef<Player, float> LastToolUseTime =
        AccessTools.FieldRefAccess<Player, float>("m_lastToolUseTime");

    private static readonly AccessTools.FieldRef<Player, bool> BlockRemove =
        AccessTools.FieldRefAccess<Player, bool>("m_blockRemove");

    private static float _holdStartTime = -1f;
    private static float _nextRepeatTime;
    private static Vector3 _lastAimDirection;
    private static bool _hasLastAim;
    private static bool _removedDuringHold;
    private static bool _refreshedThisFrame;
    private static float _nextDebugLog;
    private static bool _warnedAltPlaceConflict;

    private static void Prefix(Player __instance, bool takeInput)
    {
        if (!HoldToDeconstruct.Enable.Value)
        {
            // Give the game its own delay back when the mod is off.
            if (__instance == Player.m_localPlayer)
            {
                __instance.m_removeDelay = VanillaRemoveDelay;
            }
            Reset();
            return;
        }
        if (__instance != Player.m_localPlayer)
        {
            Reset();
            return;
        }

        if (!IsRemoveHeld())
        {
            if (IsRemoveReleased() && _removedDuringHold)
            {
                // The hold already removed pieces. Do not remove one more on release.
                BlockRemove(__instance) = true;
                RemovePressedTime(__instance) = ConsumedRemoveTime;
            }
            // A click keeps the game's own delay, so it works as in vanilla.
            __instance.m_removeDelay = VanillaRemoveDelay;
            Reset();
            return;
        }
        if (!takeInput)
        {
            Reset();
            return;
        }
        if (__instance.IsDead() || !__instance.InPlaceMode() || Hud.IsPieceSelectionVisible())
        {
            return;
        }
        // Alt place + Remove copies a piece instead of removing it.
        if (ZInput.GetButton("AltPlace") || ZInput.GetButton("JoyAltKeys"))
        {
            WarnAltPlaceConflict();
            return;
        }

        LogExtraKeyState();

        // The extra key is optional. Without it a click still works, but there is no repeat.
        if (!IsExtraKeyHeld())
        {
            __instance.m_removeDelay = VanillaRemoveDelay;
            _holdStartTime = -1f;
            return;
        }

        if (_holdStartTime < 0f)
        {
            _holdStartTime = Time.time;
        }
        if (Time.time - _holdStartTime < HoldToDeconstruct.RepeatDelay.Value)
        {
            // Still a click: the game removes one piece on release.
            __instance.m_removeDelay = VanillaRemoveDelay;
            return;
        }

        __instance.m_removeDelay = HoldToDeconstruct.RepeatDelay.Value;

        if (Time.time < _nextRepeatTime)
        {
            return;
        }

        Vector3 aimDirection = GetAimDirection();
        if (
            HoldToDeconstruct.RequireCursorMovement.Value
            && _hasLastAim
            && Vector3.Angle(_lastAimDirection, aimDirection)
                < HoldToDeconstruct.CursorMoveThreshold.Value
        )
        {
            return;
        }

        _lastAimDirection = aimDirection;
        _hasLastAim = true;
        _refreshedThisFrame = true;
        _nextRepeatTime = Time.time + HoldToDeconstruct.RepeatDelay.Value;
        RemovePressedTime(__instance) = Time.time;
    }

    private static void Postfix(Player __instance)
    {
        if (!_refreshedThisFrame)
        {
            return;
        }
        _refreshedThisFrame = false;
        // The game sets m_lastToolUseTime when a removal succeeds. Keep the flag for the press.
        if (LastToolUseTime(__instance) >= Time.time - 0.001f)
        {
            _removedDuringHold = true;
        }
    }

    private static void Reset()
    {
        _holdStartTime = -1f;
        _nextRepeatTime = 0f;
        _hasLastAim = false;
        _removedDuringHold = false;
    }

    private static bool IsRemoveHeld()
    {
        return ZInput.GetButton("Remove") || ZInput.GetButton("JoyRemove");
    }

    private static bool IsRemoveReleased()
    {
        return ZInput.GetButtonUp("Remove") || ZInput.GetButtonUp("JoyRemove");
    }

    /// <summary>
    /// Reads the key directly. A BepInEx KeyboardShortcut ignores the key while any other key is
    /// held, which breaks the check when the player also walks.
    /// </summary>
    private static bool IsExtraKeyHeld()
    {
        if (!HoldToDeconstruct.RequireExtraKey.Value)
        {
            return true;
        }
        KeyCode extraKey = HoldToDeconstruct.ExtraKey.Value;
        if (extraKey == KeyCode.None)
        {
            return true;
        }
        return Input.GetKey(extraKey);
    }

    private static void LogExtraKeyState()
    {
        if (!HoldToDeconstruct.Debug.Value || Time.time < _nextDebugLog)
        {
            return;
        }
        _nextDebugLog = Time.time + 0.5f;
        KeyCode extraKey = HoldToDeconstruct.ExtraKey.Value;
        HoldToDeconstruct.Log.LogInfo(
            "Key state: extraKey="
                + extraKey
                + " extraKeyHeld="
                + (extraKey != KeyCode.None && Input.GetKey(extraKey))
                + " requireExtraKey="
                + HoldToDeconstruct.RequireExtraKey.Value
                + " runButton="
                + ZInput.GetButton("Run")
                + " runKey="
                + Input.GetKey(KeyCode.LeftShift)
        );
    }

    /// <summary>
    /// Valheim binds Alt place (copy piece) to Left Shift by default. If the player set the same
    /// key as ExtraKey, the game uses it, so the mod cannot repeat with it.
    /// </summary>
    private static void WarnAltPlaceConflict()
    {
        if (_warnedAltPlaceConflict || !HoldToDeconstruct.RequireExtraKey.Value)
        {
            return;
        }
        if (!IsExtraKeyHeld())
        {
            return;
        }
        _warnedAltPlaceConflict = true;
        HoldToDeconstruct.Log.LogWarning(
            "ExtraKey "
                + HoldToDeconstruct.ExtraKey.Value
                + " is also the game's Alt place key (copy piece). Choose another key."
        );
    }

    private static Vector3 GetAimDirection()
    {
        GameCamera gameCamera = GameCamera.instance;
        return gameCamera ? gameCamera.transform.forward : Vector3.zero;
    }
}
