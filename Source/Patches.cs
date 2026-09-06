using HarmonyLib;
using UnityEngine;

// ============================================================
//  BloodmoonStorm v2.0  –  Patches.cs
//
//  All Harmony patches. State and helpers live in BloodmoonStorm.cs.
// ============================================================

// ─── PATCH 1 – AIDirectorBloodMoonComponent.Tick ─────────────────────────────
//
//  Runs every game tick. On the storm BM day, watches for the
//  (dusk - PaddingMinutes) threshold and fires ForceWeather early so the
//  padding before dusk is covered. Skips entirely once the BM is live or the
//  storm has already been triggered.
// ─────────────────────────────────────────────────────────────────────────────
[HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "Tick")]
public class Patch_Tick
{
    [HarmonyPostfix]
    public static void Postfix(AIDirectorBloodMoonComponent __instance)
    {
        if (BloodmoonStormMod.bloodmoonActive ||
            BloodmoonStormMod.stormActive     ||
            !BloodmoonStormMod.IsNextBMStorm())
            return;

        World world = GameManager.Instance?.World;
        if (world == null) return;

        int bmDay = __instance.bmDay;
        if (bmDay <= 0) return;

        float triggerHour = world.DuskHour - (BloodmoonStormMod.PaddingMinutes / 60f);
        if (triggerHour < 0f) triggerHour = 0f;

        // worldTime = day * 24000 + hour * 1000
        ulong triggerTime = (ulong)(bmDay * 24000 + triggerHour * 1000);

        if (world.worldTime >= triggerTime)
            BloodmoonStormMod.TriggerStorm($"(pre-dusk, {BloodmoonStormMod.PaddingMinutes} min early)");
    }
}

// ─── PATCH 2 – AIDirectorBloodMoonComponent.StartBloodMoon ───────────────────
//
//  Increments counter, marks the BM window as open.
//  Fires a fallback storm trigger in case the pre-dusk window was missed
//  (e.g. the player loaded into a save already inside a bloodmoon).
// ─────────────────────────────────────────────────────────────────────────────
[HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "StartBloodMoon")]
public class Patch_StartBloodMoon
{
    // Prevents duplicate fires within a single BM window.
    public static bool fired = false;

    [HarmonyPostfix]
    public static void Postfix()
    {
        if (fired) return;
        fired = true;

        BloodmoonStormMod.bloodmoonCounter++;
        BloodmoonStormMod.SaveCounter(BloodmoonStormMod.bloodmoonCounter);
        BloodmoonStormMod.bloodmoonActive = true;

        Debug.Log($"[BloodmoonStorm] BM #{BloodmoonStormMod.bloodmoonCounter} started. " +
                  $"IsStormBM={BloodmoonStormMod.IsCurrentBMStorm()} | " +
                  $"StormAlreadyActive={BloodmoonStormMod.stormActive}");

        // Fallback in case Tick's pre-dusk trigger was never reached.
        if (BloodmoonStormMod.IsCurrentBMStorm() && !BloodmoonStormMod.stormActive)
            BloodmoonStormMod.TriggerStorm("(fallback at dusk)");
    }
}

// ─── PATCH 3 – AIDirectorBloodMoonComponent.EndBloodMoon ─────────────────────
//
//  Clears all per-BM flags. The ForceWeather timer in WeatherManager keeps
//  running independently, covering the post-dawn padding on its own.
// ─────────────────────────────────────────────────────────────────────────────
[HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "EndBloodMoon")]
public class Patch_EndBloodMoon
{
    [HarmonyPostfix]
    public static void Postfix()
    {
        BloodmoonStormMod.bloodmoonActive   = false;
        BloodmoonStormMod.stormActive       = false;
        Patch_StartBloodMoon.fired          = false;
        Debug.Log("[BloodmoonStorm] BM ended – flags reset.");
    }
}

// ─── PATCH 4 – AIDirectorGameStagePartySpawner.SetPartyLevel ─────────────────
//
//  Boosts gamestage by GameStageMultiplier, but only when both stormActive
//  AND bloodmoonActive are true — no bleed into normal nights.
// ─────────────────────────────────────────────────────────────────────────────
[HarmonyPatch(typeof(AIDirectorGameStagePartySpawner), "SetPartyLevel")]
public class Patch_SetPartyLevel
{
    [HarmonyPostfix]
    public static void Postfix(AIDirectorGameStagePartySpawner __instance)
    {
        if (!BloodmoonStormMod.stormActive || !BloodmoonStormMod.bloodmoonActive)
            return;

        int original = __instance.partyLevel;
        int boosted  = Mathf.FloorToInt(original * BloodmoonStormMod.GameStageMultiplier);
        Debug.Log($"[BloodmoonStorm] GS boost: {original} → {boosted} (x{BloodmoonStormMod.GameStageMultiplier})");
        __instance.partyLevel = boosted;
    }
}