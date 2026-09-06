# BloodmoonStorm — 7 Days to Die Mod

Triggers a biome storm on every Nth bloodmoon. Storm starts 10 minutes before
dusk and ends 10 minutes after dawn. Also boosts gamestage by 20% during that night.
All values are configurable via Config.xml — no recompiling needed.

---

## Configuration

Edit `Config.xml` in the mod folder:

```xml
<BloodmoonStorm>
    <StormEveryNBloodmoons value="5" />  <!-- every 5th bloodmoon gets a storm -->
    <PaddingMinutes value="10" />        <!-- storm starts 10 min before dusk, ends 10 min after dawn -->
    <GameStageMultiplier value="1.2" />  <!-- 1.2 = +20% gamestage boost -->
</BloodmoonStorm>
```

---

## Building the DLL

### Requirements
- Visual Studio 2022 Community (free) or Rider
- .NET Framework 4.8

### Steps
1. Create a new **Class Library (.NET Framework 4.8)** project
2. Add references from `7 Days To Die/7DaysToDie_Data/Managed/`:
   - `Assembly-CSharp.dll`
   - `0Harmony.dll`
   - `UnityEngine.dll`
   - `UnityEngine.CoreModule.dll`
3. Paste `BloodmoonStormMod.cs` into the project
4. Build → Release
5. Grab the `.dll` from `bin/Release/`

---

## Installation

```
Mods/
└── BloodmoonStorm/
    ├── BloodmoonStorm.dll
    ├── ModInfo.xml
    └── Config.xml
```

---

## How it works

- Bloodmoon counter is saved via `GameStats` so it **persists across restarts**
- Storm duration is calculated dynamically from the server's dusk/dawn hours and day length setting
- Gamestage boost **only** applies when both the storm flag AND the bloodmoon flag are active — random natural storms are never affected
- Check the output log for `[BloodmoonStorm]` entries to verify everything is working

---

## Notes

- The storm weather key is `"storm"` — if your biome uses a different storm key, update `ForceWeather("storm", duration)` in the code
- `GameStageMultiplier` of `1.0` disables the boost entirely
- `PaddingMinutes` of `0` makes the storm match the bloodmoon window exactly
