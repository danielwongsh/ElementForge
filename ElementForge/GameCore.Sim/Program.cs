using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GameCore;

namespace GameCore.Sim
{
    /// <summary>
    /// Usage: dotnet run --project GameCore.Sim -c Release -- [--elements 6|8] [--duration 60] [--class Warrior] [--out results.csv]
    ///
    /// Runs every loadout in Boss, Pack and Survival, each with a Simple (floor) and an Expert (ceiling) rotation.
    /// Balance rules from the design doc:
    ///   Floor:      simple rotation keeps every build within +/-15% in its best scenario; none leads all three.
    ///   Ceiling:    expert rotation adds +10% to +40% over the floor.
    ///   Directions: each build direction leads at least one scenario (expert); none leads all three.
    /// </summary>
    public static class Program
    {
        private const float FloorThreshold = 1.15f;
        private const float MinGain = 1.10f, MaxGain = 1.40f;
        private static readonly int ScenarioCount = Scenario.All.Length;

        private sealed class Row
        {
            public ClassDef Class;
            public WeaponDef Main;
            public WeaponDef Sub;
            public Slot SubSlot;
            public ElementSet Elements;
            public BuildDirection Direction;
            public ScenarioResult[] Simple;   // index = Scenario.All
            public ScenarioResult[] Expert;
            public float[] SimpleRatio;       // value / scenario mean (simple)
            public float[] ExpertRatio;       // value / scenario mean (expert)
            public float[] Gain;              // expert / simple per scenario

            public float FloorBest => SimpleRatio.Max();
            public string FloorBestScenario => Scenario.All[Array.IndexOf(SimpleRatio, FloorBest)].Name;
            public float AvgGain => Gain.Average();
        }

        public static int Main(string[] args)
        {
            int elementCount = IntArg(args, "--elements", 8);
            var cfg = new SimConfig { Duration = IntArg(args, "--duration", 60) };
            string classFilter = StringArg(args, "--class", null);
            string outPath = StringArg(args, "--out", "results.csv");

            var sets = ElementSet.AllSets(ElementSet.MaxElements, elementCount).ToList();
            var weapons = GameData.AllWeapons.ToList();
            var classes = GameData.Classes.Where(c => classFilter == null || c.Id == classFilter).ToList();
            var jobs = (from c in classes from m in c.Weapons from s in weapons select (c, m, s)).ToList();

            Console.WriteLine($"Elements: {elementCount}, picks: {sets.Count}, loadouts: {jobs.Count * sets.Count:N0}, scenarios: {ScenarioCount} x 2 play styles");
            var sw = Stopwatch.StartNew();

            var bag = new ConcurrentBag<Row>();
            Parallel.ForEach(jobs, job =>
            {
                foreach (var set in sets)
                    bag.Add(new Row
                    {
                        Class = job.c,
                        Main = job.m,
                        Sub = job.s,
                        SubSlot = SkillGenerator.SubSlotFor(job.c, job.s),
                        Elements = set,
                        Direction = BuildDirections.Classify(job.c, job.m, set),
                        Simple = Scenario.All.Select(sc => ScenarioSimulator.Run(job.c, job.m, job.s, set, sc, PlayStyle.Simple, cfg)).ToArray(),
                        Expert = Scenario.All.Select(sc => ScenarioSimulator.Run(job.c, job.m, job.s, set, sc, PlayStyle.Expert, cfg)).ToArray()
                    });
            });

            var rows = bag.ToList();
            Console.WriteLine($"Simulated in {sw.Elapsed.TotalSeconds:F1}s\n");

            var simpleMeans = Means(rows, r => r.Simple);
            var expertMeans = Means(rows, r => r.Expert);
            foreach (var r in rows)
            {
                r.SimpleRatio = r.Simple.Select((x, i) => x.ValuePerSecond / simpleMeans[i]).ToArray();
                r.ExpertRatio = r.Expert.Select((x, i) => x.ValuePerSecond / expertMeans[i]).ToArray();
                r.Gain = r.Expert.Select((x, i) => x.ValuePerSecond / Math.Max(r.Simple[i].ValuePerSecond, 1e-3f)).ToArray();
            }

            WriteCsv(rows, outPath);
            Report(rows, simpleMeans, expertMeans);
            return 0;
        }

        private static float[] Means(List<Row> rows, Func<Row, ScenarioResult[]> pick) =>
            Enumerable.Range(0, ScenarioCount).Select(i => rows.Average(r => pick(r)[i].ValuePerSecond)).ToArray();

        private static void Report(List<Row> rows, float[] simpleMeans, float[] expertMeans)
        {
            Console.WriteLine($"{"Scenario averages",-20} {"Simple",9} {"Expert",9} {"Gain",8}");
            for (int i = 0; i < ScenarioCount; i++)
                Console.WriteLine($"  {Scenario.All[i].Name,-18} {simpleMeans[i],9:F1} {expertMeans[i],9:F1} {Pct(expertMeans[i] / simpleMeans[i]),8}");
            Console.WriteLine();

            // --- Floor ---
            int floorOut = rows.Count(r => r.FloorBest > FloorThreshold);
            int floorAll = rows.Count(r => r.SimpleRatio.All(x => x > FloorThreshold));
            Console.WriteLine("FLOOR (simple rotation)");
            Console.WriteLine($"  >15% above average in best scenario: {floorOut:N0} of {rows.Count:N0} ({100.0 * floorOut / rows.Count:F1}%)  target < 5%");
            Console.WriteLine($"  >15% above average in all three:     {floorAll:N0}  target 0\n");

            // --- Ceiling ---
            int low = rows.Count(r => r.AvgGain < MinGain), high = rows.Count(r => r.AvgGain > MaxGain);
            Console.WriteLine("CEILING (expert gain over simple, averaged over scenarios)");
            Console.WriteLine($"  Average gain {Pct(rows.Average(r => r.AvgGain))}, min {Pct(rows.Min(r => r.AvgGain))}, max {Pct(rows.Max(r => r.AvgGain))}");
            Console.WriteLine($"  Below +10%: {low:N0} ({100.0 * low / rows.Count:F1}%)   Above +40%: {high:N0} ({100.0 * high / rows.Count:F1}%)\n");

            // --- Directions ---
            Console.WriteLine($"DIRECTIONS (expert ratio vs average)      {"Boss",8} {"Pack",8} {"Surv",8} {"Gain",8} {"Builds",8}");
            var dirs = rows.GroupBy(r => r.Direction).ToList();
            foreach (var g in dirs.OrderBy(g => g.Key))
                Console.WriteLine($"  {g.Key,-38} {Pct(g.Average(r => r.ExpertRatio[0])),8} {Pct(g.Average(r => r.ExpertRatio[1])),8} {Pct(g.Average(r => r.ExpertRatio[2])),8} {Pct(g.Average(r => r.AvgGain)),8} {g.Count(),8:N0}");

            var leaders = Enumerable.Range(0, ScenarioCount)
                .Select(i => dirs.OrderByDescending(g => g.Average(r => r.ExpertRatio[i])).First().Key).ToArray();
            for (int i = 0; i < ScenarioCount; i++)
                Console.WriteLine($"  {Scenario.All[i].Name} leader: {leaders[i]}");
            var mainDirections = new[] { BuildDirection.Rhythm, BuildDirection.CrossBurst, BuildDirection.Weaver, BuildDirection.Warden };
            var leaderless = mainDirections.Where(d => !leaders.Contains(d)).ToList();
            bool oneLeadsAll = leaders.Distinct().Count() == 1;
            Console.WriteLine($"  Directions leading no scenario: {(leaderless.Count == 0 ? "none" : string.Join(", ", leaderless))}");
            Console.WriteLine($"  One direction leads all three: {(oneLeadsAll ? "YES (fix)" : "no")}");
            Console.WriteLine("  Note: with 3 scenarios and 4 directions, at least one direction cannot lead; add scenarios or accept a shared lead.\n");

            Group("By element pattern", rows, r => r.Elements.Pattern);
            Group("By class", rows, r => r.Class.Id);
            Group("By main weapon weight", rows, r => r.Main.Weight.ToString());
            Group("By sub slot", rows, r => r.SubSlot.ToString());

            Group("By main weapon air use", rows, r => r.Main.Air.ToString());

            Console.WriteLine($"AIR (per fight)          {"Style",-7} {"Jumps",7} {"JumpCxl",8} {"AirCast",8} {"AirBonus",9} {"Dodged",8} {"Hit",6}");
            for (int i = 0; i < ScenarioCount; i++)
                foreach (var (name, pick) in new (string, Func<Row, ScenarioResult>)[] { ("Simple", r => r.Simple[i]), ("Expert", r => r.Expert[i]) })
                {
                    double dodged = rows.Average(r => pick(r).Dodges), hit = rows.Average(r => pick(r).HitsTaken);
                    string dodge = dodged + hit > 0 ? $"{100 * dodged / (dodged + hit):F0}%" : "-";
                    Console.WriteLine($"  {Scenario.All[i].Name,-22} {name,-7} {rows.Average(r => pick(r).Jumps),7:F1} {rows.Average(r => pick(r).JumpCancels),8:F1} {rows.Average(r => pick(r).AirCasts),8:F1} {rows.Average(r => pick(r).AirBonusCasts),9:F1} {dodge,8} {hit,6:F2}");
                }
            Console.WriteLine();

            Console.WriteLine($"Averages per Boss fight (expert): swap combos {rows.Average(r => r.Expert[0].SwapCombos):F1}, swap cancels {rows.Average(r => r.Expert[0].SwapCancels):F1}, paths {rows.Average(r => r.Expert[0].PathsCompleted):F1}, specials {rows.Average(r => r.Expert[0].Specials):F1}\n");

            Console.WriteLine("Top 10 builds (floor, best scenario)");
            foreach (var r in rows.OrderByDescending(r => r.FloorBest).Take(10)) Print(r);
            Console.WriteLine("\nBottom 10 builds (floor, best scenario)");
            foreach (var r in rows.OrderBy(r => r.FloorBest).Take(10)) Print(r);
        }

        private static void Group(string title, IEnumerable<Row> rows, Func<Row, string> key)
        {
            string heading = title + " (simple)";
            Console.WriteLine($"{heading,-32} {"Boss",8} {"Pack",8} {"Surv",8} {"Best",8} {"Gain",8}");
            foreach (var g in rows.GroupBy(key).OrderByDescending(g => g.Average(r => r.FloorBest)))
                Console.WriteLine($"  {g.Key,-30} {Pct(g.Average(r => r.SimpleRatio[0])),8} {Pct(g.Average(r => r.SimpleRatio[1])),8} {Pct(g.Average(r => r.SimpleRatio[2])),8} {Pct(g.Average(r => r.FloorBest)),8} {Pct(g.Average(r => r.AvgGain)),8}");
            Console.WriteLine();
        }

        private static string Pct(float ratio) => ((ratio - 1f) * 100f).ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "%";

        private static void Print(Row r) =>
            Console.WriteLine($"  floor {Pct(r.FloorBest),7} ({r.FloorBestScenario,-8}) gain {Pct(r.AvgGain),7}  {r.Direction,-10} {r.Class.Id,-10} {r.Main.Id,-16} {r.Sub.Id,-16} {r.Elements}");

        private static void WriteCsv(List<Row> rows, string path)
        {
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("F3", ci);
            using var w = new StreamWriter(path);
            w.WriteLine("class,main,sub,sub_slot,elements,pattern,direction," +
                        "simple_boss,simple_pack,simple_survival,expert_boss,expert_pack,expert_survival," +
                        "floor_best,floor_best_scenario,avg_gain,expert_swap_cancels,expert_paths,expert_specials," +
                        "main_air,sub_air,simple_boss_hits,expert_boss_hits,expert_boss_air_casts,expert_pack_air_casts");
            foreach (var r in rows.OrderByDescending(r => r.FloorBest))
                w.WriteLine(string.Join(",",
                    r.Class.Id, r.Main.Id, r.Sub.Id, r.SubSlot, r.Elements, r.Elements.Pattern, r.Direction,
                    F(r.SimpleRatio[0]), F(r.SimpleRatio[1]), F(r.SimpleRatio[2]),
                    F(r.ExpertRatio[0]), F(r.ExpertRatio[1]), F(r.ExpertRatio[2]),
                    F(r.FloorBest), r.FloorBestScenario, F(r.AvgGain),
                    r.Expert[0].SwapCancels, r.Expert[0].PathsCompleted, r.Expert[0].Specials,
                    r.Main.Air, r.Sub.Air, r.Simple[0].HitsTaken, r.Expert[0].HitsTaken, r.Expert[0].AirCasts, r.Expert[1].AirCasts));
            Console.WriteLine($"Wrote {rows.Count:N0} rows to {Path.GetFullPath(path)}\n");
        }

        private static int IntArg(string[] args, string name, int fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var v) ? v : fallback;
        }

        private static string StringArg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
    }
}
