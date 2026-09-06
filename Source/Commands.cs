using System.Collections.Generic;
using UnityEngine;

// ============================================================
//  BloodmoonStorm v2.0  –  Commands.cs
//
//  Single console command "bms" with subcommands:
//
//  bms info              – print current mod state
//  bms set <number>      – manually set the bloodmoon counter
//  bms start             – force a storm right now
//  bms stop              – cancel a running storm mid-BM
// ============================================================
public class cmdBMS : ConsoleCmdAbstract
{
    public override string[] getCommands() => new[] { "bms" };

    public override string getDescription() =>
        "BloodmoonStorm debug commands. Subcommands: info | set <number> | start | stop";

    public override string getHelp() =>
        "Usage:\n" +
        "  bms info          – print current mod state\n" +
        "  bms set <number>  – set the bloodmoon counter to <number>\n" +
        "  bms start         – immediately trigger a storm\n" +
        "  bms stop          – cancel the active storm";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        if (_params.Count == 0)
        {
            SdtdConsole.Instance.Output(getHelp());
            return;
        }

        switch (_params[0].ToLower())
        {
            case "info":  CmdInfo();       break;
            case "set":   CmdSet(_params); break;
            case "start": CmdStart();      break;
            case "stop":  CmdStop();       break;
            default:
                SdtdConsole.Instance.Output($"[BloodmoonStorm] Unknown subcommand \"{_params[0]}\".\n{getHelp()}");
                break;
        }
    }

    // ─── info ────────────────────────────────────────────────────────────────
    private static void CmdInfo()
    {
        int   counter   = BloodmoonStormMod.bloodmoonCounter;
        int   every     = BloodmoonStormMod.StormEveryNBloodmoons;
        int   padding   = BloodmoonStormMod.PaddingMinutes;
        float gsBoost   = BloodmoonStormMod.GameStageMultiplier;
        bool  bmActive  = BloodmoonStormMod.bloodmoonActive;
        bool  stormOn   = BloodmoonStormMod.stormActive;
        bool  nextStorm = BloodmoonStormMod.IsNextBMStorm();
        int   bmsAway   = every - (counter % every);

        SdtdConsole.Instance.Output("[BloodmoonStorm] ══════════════════════════");
        SdtdConsole.Instance.Output($"  Counter         : {counter}");
        SdtdConsole.Instance.Output($"  Storm every     : {every} BMs");
        SdtdConsole.Instance.Output($"  Padding         : {padding} min");
        SdtdConsole.Instance.Output($"  GS multiplier   : x{gsBoost}");
        SdtdConsole.Instance.Output($"  BM active       : {bmActive}");
        SdtdConsole.Instance.Output($"  Storm active    : {stormOn}");
        SdtdConsole.Instance.Output($"  Next BM storm   : {nextStorm} ({bmsAway} BM(s) away)");

        if (WeatherManager.Instance != null)
        {
            SdtdConsole.Instance.Output($"  WM custom time  : {WeatherManager.Instance.CustomWeatherTime:F1}s");
            SdtdConsole.Instance.Output($"  WM custom name  : \"{WeatherManager.Instance.CustomWeatherName}\"");
        }
        else
        {
            SdtdConsole.Instance.Output("  WeatherManager  : NULL");
        }

        SdtdConsole.Instance.Output("[BloodmoonStorm] ══════════════════════════");
    }

    // ─── set ─────────────────────────────────────────────────────────────────
    private static void CmdSet(List<string> _params)
    {
        if (_params.Count < 2 || !int.TryParse(_params[1], out int value) || value < 0)
        {
            SdtdConsole.Instance.Output("[BloodmoonStorm] Usage: bms set <non-negative integer>");
            return;
        }

        BloodmoonStormMod.bloodmoonCounter = value;
        BloodmoonStormMod.SaveCounter(value);

        SdtdConsole.Instance.Output($"[BloodmoonStorm] Counter set to {value}.");
        SdtdConsole.Instance.Output($"[BloodmoonStorm] Next BM is storm: {BloodmoonStormMod.IsNextBMStorm()}");
    }

    // ─── start ───────────────────────────────────────────────────────────────
    private static void CmdStart()
    {
        if (BloodmoonStormMod.stormActive)
        {
            SdtdConsole.Instance.Output("[BloodmoonStorm] Storm is already active. Use \"bms stop\" first if you want to restart it.");
            return;
        }

        BloodmoonStormMod.TriggerStorm("(console: bms start)");

        SdtdConsole.Instance.Output(BloodmoonStormMod.stormActive
            ? "[BloodmoonStorm] Storm triggered successfully."
            : "[BloodmoonStorm] Storm trigger failed – WeatherManager may be null. Check logs.");
    }

    // ─── stop ────────────────────────────────────────────────────────────────
    private static void CmdStop()
    {
        if (!BloodmoonStormMod.stormActive)
        {
            SdtdConsole.Instance.Output("[BloodmoonStorm] No storm is currently active.");
            return;
        }

        BloodmoonStormMod.StopStorm("(console: bms stop)");
        SdtdConsole.Instance.Output("[BloodmoonStorm] Storm stopped.");
    }
}