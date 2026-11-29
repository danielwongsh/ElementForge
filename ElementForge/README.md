# ElementForge — Phase 1: Combat Math (v3)

Combat-math library, unit tests and a balance simulator, matching the design doc as of 29 Nov 2026:
cast phases and cancels, stage curves by weapon weight, early/late swaps, pure-chain bonus, build directions,
combo paths and special skills, the full 28-pair reaction table, and utility valuation across Boss, Pack and
Survival scenarios, each played with a simple (floor) and an expert (ceiling) rotation.

## Structure

| Project | Target | Purpose |
| --- | --- | --- |
| `GameCore` | netstandard2.1, C# 9 | Pure combat math, no Unity dependency. Copy the `.cs` files into Unity later. |
| `GameCore.Tests` | net10.0, xUnit | Unit tests for every rule in the design doc. |
| `GameCore.Sim` | net10.0 console | Runs every loadout in all three scenarios and checks the balance rule. |

Open `ElementForge.sln` in Visual Studio, Rider or VS Code.

### GameCore files

| File | What it holds |
| --- | --- |
| `Balance.cs` | **Every tuning number.** Items marked TUNING are not in the design doc yet. |
| `Elements.cs` | 8 elements, effect types, direct/effect split per element |
| `ElementSet.cs` | 1–3 element multiset, skill subsets, all picks |
| `Definitions.cs` | `AirUse` (None / Air / AirBonus), `CastPhases`, `WeightProfile` (coeff, phases, stage curve per weight), `WeaponDef`, `ClassDef` (crit, owns-weapon, damage multiplier) |
| `ClassPassive.cs` | Class-unique rules as subclasses: `RagePassive` (Barbarian), `HealConversionPassive` (Priest). Add a class mechanic by adding a subclass |
| `GameData.cs` | `ClassIds` constants; 7 classes × 5 weapons with their passives and air use (every class has at least one air weapon) |
| `Reactions.cs` | Full 8×8 table: 28 reactions with category, bonus, effect |
| `SkillGenerator.cs` | Budget = 100 × WeaponCoeff × SlotTier, split by element share × stack power |
| `ComboTracker.cs` | 3-stage chain, cast phases, combo/swap/perfect cancels, flow rules (wind-up, rear hand, pure chain, rhythm, stagger payoff), early/late swaps, swap bonus, jump / jump cancel, air combos (hang time, air bonus), knockdown |
| `BuildDirection.cs` | Rhythm / Cross burst / Weaver / Warden / Hybrid tags for the crafting window |
| `ComboPath.cs` | Path recipes (slot + element × 3), all paths for a pick |
| `SpecialSkillGenerator.cs` | Special from a completed path: stage-3 weapon, weighted elements, step reactions |
| `SpecialGauge.cs` | Craft gauge, charges, glow window, cooldown, uses per fight |
| `DamageCalculator.cs` | Damage formula; hit broken into direct, multi-hit, DoT, chain, shield, heal, lifesteal, slow |
| `Valuation.cs` | Scenarios and TotalValue = damage + utility × rate; Boss telegraphed ground attacks |

## Run

```bash
dotnet test GameCore.Tests
dotnet run --project GameCore.Sim -c Release
dotnet run --project GameCore.Sim -c Release -- --class Barbarian          # one class, faster
dotnet run --project GameCore.Sim -c Release -- --elements 6 --out results6.csv
```

The full run is 147,000 loadouts × 3 scenarios × 2 play styles, so expect several minutes; use `--class` for quick checks. The report checks the design doc's balance rule:

- **Floor** (simple rotation): builds more than 15% above average in their best scenario (target under ~5%), and in all three (target 0)
- **Ceiling** (expert gain over simple): share of builds below +10% or above +40%
- **Directions**: each direction's ratio per scenario, which direction leads each scenario, and whether one leads all three
- averages by element pattern, class, weapon weight and sub slot, plus the top and bottom 10 builds

Every loadout is written to the CSV for Excel.

## Simulator assumptions

| Area | Assumption |
| --- | --- |
| Fight | 60 s, ATK 100, Barbarian at 30% missing HP |
| Boss | DEF 150, super armour (no stagger), 1 target, defensive utility × 0.25, HP 20,000 for the special cap; ground slam every 10 s from 6 s: airborne = dodged, else knocked down 1.5 s and combo lost |
| Pack | DEF 50, 5 targets; AoE weapon or Area reaction hits 3, both hit 5; chain reaches 2 extra; defensive × 0.5 |
| Survival | DEF 100, 1 target, defensive utility × 1.0 |
| Rotation | Greedy: special when the button glows, else the ready skill with the best scenario value per second of time spent |
| Simple play | No cancels (full recovery every move), perfect timing 30% |
| Expert play | Combo and swap cancels on every chance, perfect timing 80%, perfect cancels 80% |
| Specials | Any completed path can glow (assumes players equip the paths they use) |
| Timing | Crits, perfect timing and perfect cancels use expected values, so runs are deterministic |
| Summons | Deliver their whole budget at cast |
| Jump | Everyone can jump (0.15 s to leave the ground, 0.6 s hang). Air/AirBonus weapons can be cast in the air; each air hit keeps you up 0.35 s more, up to 2 s. AirBonus weapons deal ×1.2 in the air. Jump keeps the combo stage |
| Air play | Simple: jump only after recovery, so one air hit per jump. Expert: jump cancels and chains the ready air skills (jump cost shared over up to 3 air hits). Both jump to dodge a slam when nothing else leaves them airborne or free to jump in time |

Scenario parameters and the TUNING values in `Balance.cs` are first guesses: adjust them and add them to the design doc as they settle.

## Next steps

1. Run the tests, then the full sim.
2. Tune `Balance.cs` until the floor, ceiling and direction checks pass.
   With 3 scenarios and 4 directions, one direction cannot lead outright: add a scenario (e.g. Burst window or Party support) or accept a shared lead.
3. Copy the final values back into the design doc.
