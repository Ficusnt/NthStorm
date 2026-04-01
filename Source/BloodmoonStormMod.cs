using System;
using System.IO;
using System.Xml;
using HarmonyLib;
using UnityEngine;

// ============================================================
//  BloodmoonStorm v1.1
//  Triggers a biome storm on every Nth bloodmoon
//  Storm starts 10 min before dusk, ends 10 min after dawn
//  Boosts gamestage by 20% during that bloodmoon
//
//  Config: Mods/BloodmoonStorm/Config.xml
// ============================================================

public class BloodmoonStormMod : IModApi
{
    // --------------------------------------------------------
    //  Config (loaded from Config.xml, fallback to defaults)
    // --------------------------------------------------------
    public static int   StormEveryNBloodmoons = 5;
    public static int   PaddingMinutes        = 10;
    public static float GameStageMultiplier   = 1.2f;

    // --------------------------------------------------------
    //  Runtime state
    // --------------------------------------------------------
    public static int  bloodmoonCounter     = 0;
    public static bool stormTriggeredThisBM = false;  // storm was triggered for this BM
    public static bool isBloodMoonActive    = false;  // currently inside BM window
    public static bool nextIsStormBM        = false;  // is the NEXT bloodmoon a storm one?

    // --------------------------------------------------------
    //  Counter persistence
    // --------------------------------------------------------
    private const string CounterFileName = "bloodmoon_storm_counter.txt";

    private static string GetCounterFilePath()
    {
        return Path.Combine(GameIO.GetSaveGameDir(), CounterFileName);
    }

    private static int LoadCounter()
    {
        try
        {
            string path = GetCounterFilePath();
            if (!File.Exists(path)) return 0;
            return int.Parse(File.ReadAllText(path).Trim());
        }
        catch (Exception e)
        {
            Debug.LogError($"[BloodmoonStorm] Failed to load counter: {e.Message}");
            return 0;
        }
    }

    private static void SaveCounter(int value)
    {
        try
        {
            File.WriteAllText(GetCounterFilePath(), value.ToString());
        }
        catch (Exception e)
        {
            Debug.LogError($"[BloodmoonStorm] Failed to save counter: {e.Message}");
        }
    }

    // --------------------------------------------------------
    //  Mod entry point
    // --------------------------------------------------------
    public void InitMod(Mod _modInstance)
    {
        LoadConfig(_modInstance.Path);

        var harmony = new Harmony("com.yourname.bloodmoon_storm");
        harmony.PatchAll();

        // Initialize counter and nextIsStormBM from save file on game load
        bloodmoonCounter = LoadCounter();
        nextIsStormBM = ((bloodmoonCounter + 1) % StormEveryNBloodmoons == 0);

        Debug.Log("[BloodmoonStorm] Mod loaded!");
        Debug.Log($"[BloodmoonStorm] Storm every {StormEveryNBloodmoons} bloodmoons | {PaddingMinutes} min padding | {GameStageMultiplier}x GS boost");
        Debug.Log($"[BloodmoonStorm] Resumed at bloodmoon #{bloodmoonCounter}, next BM is storm: {nextIsStormBM}");
    }

    // --------------------------------------------------------
    //  Config loader
    // --------------------------------------------------------
    private static void LoadConfig(string modPath)
    {
        string configPath = Path.Combine(modPath, "Config.xml");

        if (!File.Exists(configPath))
        {
            Debug.LogWarning("[BloodmoonStorm] Config.xml not found, using defaults.");
            return;
        }

        try
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(configPath);

            XmlNode root = doc.SelectSingleNode("BloodmoonStorm");
            if (root == null) return;

            XmlNode n;

            n = root.SelectSingleNode("StormEveryNBloodmoons");
            if (n?.Attributes["value"] != null)
                StormEveryNBloodmoons = int.Parse(n.Attributes["value"].Value);

            n = root.SelectSingleNode("PaddingMinutes");
            if (n?.Attributes["value"] != null)
                PaddingMinutes = int.Parse(n.Attributes["value"].Value);

            n = root.SelectSingleNode("GameStageMultiplier");
            if (n?.Attributes["value"] != null)
                GameStageMultiplier = float.Parse(n.Attributes["value"].Value,
                    System.Globalization.CultureInfo.InvariantCulture);

            Debug.Log("[BloodmoonStorm] Config loaded successfully.");
        }
        catch (Exception e)
        {
            Debug.LogError($"[BloodmoonStorm] Failed to load Config.xml: {e.Message}");
        }
    }

    // --------------------------------------------------------
    //  Helper: convert game day + hour to worldTime units
    // --------------------------------------------------------
    private static ulong DayHourToWorldTime(int day, float hour)
    {
        // worldTime = day * 24000 + hour * 1000
        return (ulong)(day * 24000 + hour * 1000);
    }

    // --------------------------------------------------------
    //  Helper: storm duration in real seconds
    //  = BM duration (dusk to dawn) + padding on both ends
    // --------------------------------------------------------
    private static float CalculateStormDuration(World world)
    {
        float dayLength      = GamePrefs.GetInt(EnumGamePrefs.DayNightLength);
        float secondsPerHour = dayLength / 24f;

        float duskHour = world.DuskHour;
        float dawnHour = world.DawnHour;

        float bmHours    = (24f - duskHour) + dawnHour;
        float bmDuration = bmHours * secondsPerHour;

        // padding on both sides in real seconds
        float padding = PaddingMinutes * 60f * 2f;

        return bmDuration + padding;
    }

    private static bool DuskToDawn(World world)
    {
        float hour = world.worldTime % 24000 / 1000f;
        float duskHour = world.DuskHour;
        float dawnHour = world.DawnHour;

        return (hour > duskHour && hour < dawnHour);

    }

    // --------------------------------------------------------
    //  Patch 1: Tick
    //  - Runs constantly, checks if we're 10 min before the Nth BM
    //  - Triggers storm early so padding is respected
    // --------------------------------------------------------
    [HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "Tick")]
    public class Patch_Tick
    {
        [HarmonyPostfix]
        public static void Postfix(AIDirectorBloodMoonComponent __instance)
        {
            // Don't do anything if we're already in BM or storm already triggered
            if (BloodmoonStormMod.isBloodMoonActive || BloodmoonStormMod.stormTriggeredThisBM || !BloodmoonStormMod.nextIsStormBM)
                return;

            World world    = GameManager.Instance.World;
            ulong now      = world.worldTime;
            float duskHour = world.DuskHour;
            float hour = world.worldTime % 24000 / 1000f;

            // Calculate worldTime of (dusk - padding) on bmDay
            float triggerHour    = duskHour - (PaddingMinutes / 60f);
            ulong triggerTime    = DayHourToWorldTime(__instance.bmDay, triggerHour);

            if (now >= triggerTime)
            {
                Debug.Log($"[BloodmoonStorm] Triggering storm {PaddingMinutes} min before bloodmoon #{bloodmoonCounter + 1}!");

                if (WeatherManager.Instance != null)
                {
                    float duration = CalculateStormDuration(world);
                    Debug.Log($"[BloodmoonStorm] Storm duration: {duration}s");
                    WeatherManager.Instance.ForceWeather("storm", duration);
                    stormTriggeredThisBM = true;
                }
                else
                {
                    Debug.LogWarning("[BloodmoonStorm] WeatherManager.Instance is null, storm skipped!");
                }
            }
        }
    }

    // --------------------------------------------------------
    //  Patch 2: StartBloodMoon
    //  - Set isBloodMoonActive
    //  - Increment and save counter
    //  - Calculate if the NEXT bloodmoon will be a storm one
    // --------------------------------------------------------
    [HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "StartBloodMoon")]
    public class Patch_StartBloodMoon
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            BloodmoonStormMod.isBloodMoonActive = true;

            Debug.Log($"[BloodmoonStorm] Bloodmoon #{BloodmoonStormMod.bloodmoonCounter} started.");
        }

    }

    // --------------------------------------------------------
    //  Patch 3: EndBloodMoon
    //  - Clear active flags
    // --------------------------------------------------------
    [HarmonyPatch(typeof(AIDirectorBloodMoonComponent), "EndBloodMoon")]
    public class Patch_EndBloodMoon
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            BloodmoonStormMod.isBloodMoonActive = false;
            BloodmoonStormMod.stormTriggeredThisBM = false;

            BloodmoonStormMod.bloodmoonCounter = LoadCounter() + 1;
            SaveCounter(BloodmoonStormMod.bloodmoonCounter);

            Debug.Log("[BloodmoonStorm] Bloodmoon ended.");

            BloodmoonStormMod.nextIsStormBM = ((BloodmoonStormMod.bloodmoonCounter + 1) % StormEveryNBloodmoons == 0);

            Debug.Log("[BloodmoonStorm] Next BM is storm? {BloodmoonStormMod.nextIsStormBM}.");
        }
    }

    // --------------------------------------------------------
    //  Patch 4: SetPartyLevel — gamestage boost
    //  - ONLY fires when BOTH stormTriggeredThisBM AND isBloodMoonActive
    // --------------------------------------------------------
    [HarmonyPatch(typeof(AIDirectorGameStagePartySpawner), "SetPartyLevel")]
    public class Patch_SetPartyLevel
    {
        [HarmonyPostfix]
        public static void Postfix(AIDirectorGameStagePartySpawner __instance)
        {
            if (stormTriggeredThisBM && isBloodMoonActive)
            {
                int boosted = Mathf.FloorToInt(__instance.partyLevel * GameStageMultiplier);
                Debug.Log($"[BloodmoonStorm] GS boost applied: {__instance.partyLevel} → {boosted}");
                __instance.partyLevel = boosted;
            }
        }
    }

}