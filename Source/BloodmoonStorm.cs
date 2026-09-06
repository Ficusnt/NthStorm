using System;
using System.IO;
using System.Xml;
using HarmonyLib;
using UnityEngine;

// ============================================================
//  BloodmoonStorm v2.0  –  BloodmoonStorm.cs
//
//  Entry point, config, runtime state, and shared helpers.
//  Patches  → Patches.cs
//  Commands → Commands.cs
// ============================================================
public class BloodmoonStormMod : IModApi
{
    // ─── Config ─────────────────────────────────────────────────────────────
    public static int   StormEveryNBloodmoons = 5;
    public static int   PaddingMinutes        = 10;
    public static float GameStageMultiplier   = 1.2f;

    // ─── Runtime state ──────────────────────────────────────────────────────
    //  bloodmoonCounter : how many BMs have fully started this save
    //  stormActive      : ForceWeather was called for the current BM cycle
    //  bloodmoonActive  : we are currently inside a BM window
    public static int  bloodmoonCounter = 0;
    public static bool stormActive      = false;
    public static bool bloodmoonActive  = false;

    // ─── Counter persistence ─────────────────────────────────────────────────
    private const string CounterFile = "bloodmoon_storm_counter.txt";

    public static string CounterPath =>
        Path.Combine(GameIO.GetSaveGameDir(), CounterFile);

    public static int LoadCounter()
    {
        try
        {
            if (!File.Exists(CounterPath)) return 0;
            return int.Parse(File.ReadAllText(CounterPath).Trim());
        }
        catch (Exception e)
        {
            Debug.LogError($"[BloodmoonStorm] LoadCounter failed: {e.Message}");
            return 0;
        }
    }

    public static void SaveCounter(int value)
    {
        try { File.WriteAllText(CounterPath, value.ToString()); }
        catch (Exception e) { Debug.LogError($"[BloodmoonStorm] SaveCounter failed: {e.Message}"); }
    }

    // ─── Shared helpers (used by Patches and Commands) ───────────────────────

    /// <summary>True when the NEXT (not yet started) BM should be a storm one.</summary>
    public static bool IsNextBMStorm() =>
        StormEveryNBloodmoons > 0 &&
        ((bloodmoonCounter + 1) % StormEveryNBloodmoons == 0);

    /// <summary>True when the CURRENT (already started) BM is a storm one.</summary>
    public static bool IsCurrentBMStorm() =>
        StormEveryNBloodmoons > 0 &&
        (bloodmoonCounter % StormEveryNBloodmoons == 0);

    /// <summary>
    /// Storm duration in real seconds = padding_before + BM_length + padding_after.
    /// DayNightLength pref = real-time minutes for one full in-game day.
    /// </summary>
    public static float CalcStormDuration()
    {
        World world = GameManager.Instance?.World;
        if (world == null) return 0f;

        float dayLengthMin = GamePrefs.GetInt(EnumGamePrefs.DayNightLength);
        float secPerGameHr = dayLengthMin * 60f / 24f;

        float bmHours = (24f - world.DuskHour) + world.DawnHour;
        float bmSec   = bmHours * secPerGameHr;
        float padSec  = PaddingMinutes * 60f;

        return bmSec + padSec * 2f;
    }

    /// <summary>
    /// Calls WeatherManager.ForceWeather("storm", duration).
    /// ForceWeather sets CustomWeatherTime > 0, which bypasses CalcGlobalWeatherType
    /// (the internal method that would otherwise override us with "bloodMoon").
    /// </summary>
    public static void TriggerStorm(string context = "")
    {
        if (WeatherManager.Instance == null)
        {
            Debug.LogWarning("[BloodmoonStorm] WeatherManager.Instance is null – storm skipped.");
            return;
        }

        float duration = CalcStormDuration();
        if (duration <= 0f)
        {
            Debug.LogWarning("[BloodmoonStorm] Storm duration calculated as 0 – storm skipped.");
            return;
        }

        int displayBM = bloodmoonCounter + (bloodmoonActive ? 0 : 1);
        Debug.Log($"[BloodmoonStorm] Triggering storm {context} for BM #{displayBM} | duration={duration:F1}s");
        WeatherManager.Instance.ForceWeather("storm", duration);
        stormActive = true;
    }

    /// <summary>
    /// Stops a running storm immediately by clearing WeatherManager's custom
    /// weather timer and resetting to default, then clears our stormActive flag.
    /// </summary>
    public static void StopStorm(string context = "")
    {
        if (WeatherManager.Instance != null)
        {
            WeatherManager.Instance.CustomWeatherName = "";
            WeatherManager.Instance.CustomWeatherTime = -1f;
            WeatherManager.Instance.TriggerUpdate();
            Debug.Log($"[BloodmoonStorm] Storm stopped {context}.");
        }
        stormActive = false;
    }

    // ─── Mod entry point ─────────────────────────────────────────────────────
    public void InitMod(Mod _modInstance)
    {
        LoadConfig(_modInstance.Path);
        bloodmoonCounter = LoadCounter();

        new Harmony("com.yourname.bloodmoon_storm").PatchAll();

        Debug.Log($"[BloodmoonStorm] v2.0 loaded.");
        Debug.Log($"[BloodmoonStorm] Storm every {StormEveryNBloodmoons} BMs | {PaddingMinutes} min padding | x{GameStageMultiplier} GS");
        Debug.Log($"[BloodmoonStorm] Resumed at BM #{bloodmoonCounter} | NextIsStorm={IsNextBMStorm()}");
    }

    // ─── Config loader ────────────────────────────────────────────────────────
    private static void LoadConfig(string modPath)
    {
        string configPath = Path.Combine(modPath, "Config.xml");
        if (!File.Exists(configPath))
        {
            Debug.LogWarning("[BloodmoonStorm] Config.xml not found – using defaults.");
            return;
        }
        try
        {
            var doc = new XmlDocument();
            doc.Load(configPath);
            XmlNode root = doc.SelectSingleNode("BloodmoonStorm");
            if (root == null) return;

            ReadInt  (root, "StormEveryNBloodmoons", ref StormEveryNBloodmoons);
            ReadInt  (root, "PaddingMinutes",         ref PaddingMinutes);
            ReadFloat(root, "GameStageMultiplier",    ref GameStageMultiplier);

            Debug.Log("[BloodmoonStorm] Config loaded.");
        }
        catch (Exception e) { Debug.LogError($"[BloodmoonStorm] Config error: {e.Message}"); }
    }

    private static void ReadInt(XmlNode root, string tag, ref int target)
    {
        XmlNode n = root.SelectSingleNode(tag);
        if (n?.Attributes["value"] != null)
            target = int.Parse(n.Attributes["value"].Value);
    }

    private static void ReadFloat(XmlNode root, string tag, ref float target)
    {
        XmlNode n = root.SelectSingleNode(tag);
        if (n?.Attributes["value"] != null)
            target = float.Parse(n.Attributes["value"].Value,
                System.Globalization.CultureInfo.InvariantCulture);
    }
}