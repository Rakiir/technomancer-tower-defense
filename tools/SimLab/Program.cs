using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Technomancer.Core;

// Usage:
//   dotnet run -- maps <count>            mass-generate maps and print statistics
//   dotnet run -- svg <outDir> <seeds...> write SVG previews
//   dotnet run -- shapes <outDir> <n>     write SVG previews of n variants of every hand-designed shape
static class Program
{
    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        string cmd = args.Length > 0 ? args[0] : "maps";
        switch (cmd)
        {
            case "maps": return Maps(args.Length > 1 ? int.Parse(args[1]) : 2000);
            case "svg": return Svg(args[1], args.Skip(2).Select(int.Parse).ToArray());
            case "sim": return Sim.Run(args.Skip(1).ToArray());
            case "cand": return Cand(args[1], int.Parse(args[2]), int.Parse(args[3]));
            case "shapes": return Shapes(args[1], int.Parse(args[2]));
            default: Console.WriteLine("unknown command"); return 1;
        }
    }

    static int Maps(int count)
    {
        var cfg = DefaultGameConfig.Create();
        var gen = new MapGenerator(cfg.map);
        var patterns = new Dictionary<string, int>();
        var turnCounts = new SortedDictionary<int, int>();
        var combos = new SortedDictionary<string, int>();
        var angleCounts = new SortedDictionary<int, int>();
        var crossingCounts = new SortedDictionary<int, int>();
        var failures = new Dictionary<string, int>();
        int fallback = 0; long attempts = 0; float minBuild = 1, minLen = 999, maxLen = 0; int minSpots = 9999;
        var good = new List<float>(); var lengths = new List<float>(); int goodCount = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // Also gather failure reasons of rejected candidates.
        for (int seed = 1; seed <= count; seed++)
        {
            var m = gen.Generate(seed);
            var v = MapValidator.Validate(m, cfg.map);
            if (!v.IsValid) { Console.WriteLine($"INVALID FINAL seed {seed}: {v}"); return 2; }
            if (m.UsedFallback) fallback++;
            attempts += m.Attempt + 1;
            patterns[m.PatternName] = patterns.GetValueOrDefault(m.PatternName) + 1;
            turnCounts[m.TurnCount] = turnCounts.GetValueOrDefault(m.TurnCount) + 1;
            string combo = m.IsShape ? "shape, " + m.PatternName : m.TurnAngle + " degrees, " + m.PatternName;
            combos[combo] = combos.GetValueOrDefault(combo) + 1;
            angleCounts[m.TurnAngle] = angleCounts.GetValueOrDefault(m.TurnAngle) + 1;
            crossingCounts[m.CrossingCount] = crossingCounts.GetValueOrDefault(m.CrossingCount) + 1;
            minBuild = Math.Min(minBuild, m.BuildableFraction);
            minLen = Math.Min(minLen, m.OnFieldLength); maxLen = Math.Max(maxLen, m.OnFieldLength);
            minSpots = Math.Min(minSpots, m.UsefulBuildSpots);
            good.Add(m.BestSpotCoverage); lengths.Add(m.OnFieldLength);
            if (m.OnFieldLength >= cfg.map.goodRoadLength && m.BestSpotCoverage >= cfg.map.goodSpotCoverage) goodCount++;
        }
        sw.Stop();
        good.Sort(); lengths.Sort();
        Console.WriteLine($"median length={lengths[count / 2]:0.0} median best spot={good[count / 2]:0.0} good maps={goodCount * 100.0 / count:0}%");
        // Candidate rejection reasons per pattern
        var rng = new Rng(99);
        var rejectByPattern = new Dictionary<string, int>();
        for (int i = 0; i < 3000; i++)
        {
            int pi = i % RoadPatterns.Names.Length;
            int angle = RoadShaper.TurnAngles[i / RoadPatterns.Names.Length % RoadShaper.TurnAngles.Length];
            var c = gen.BuildCandidate(pi, angle, Rng.Derive(i, 5), i, 0);
            if (c == null)
            {
                string name = RoadPatterns.Names[pi];
                rejectByPattern[name] = rejectByPattern.GetValueOrDefault(name) + 1;
                continue;
            }
            var v = MapValidator.Validate(c, cfg.map);
            if (!v.IsValid)
            {
                rejectByPattern[c.PatternName] = rejectByPattern.GetValueOrDefault(c.PatternName) + 1;
                foreach (var e in v.Errors)
                {
                    string key = c.PatternName + ": " + new string(e.TakeWhile(ch => !char.IsDigit(ch) && ch != '(').ToArray()).Trim();
                    failures[key] = failures.GetValueOrDefault(key) + 1;
                }
            }
        }
        Console.WriteLine($"maps={count} fallback={fallback} avgAttempts={(double)attempts / count:0.00} time={sw.ElapsedMilliseconds}ms ({sw.ElapsedMilliseconds / (double)count:0.0}ms/map)");
        Console.WriteLine($"minBuildable={minBuild:0.00} minUsefulSpots={minSpots} length=[{minLen:0.0},{maxLen:0.0}]");
        Console.WriteLine("turns: " + string.Join(" ", turnCounts.Select(kv => $"{kv.Key}:{kv.Value}")));
        foreach (var g in combos.OrderBy(k => k.Key)) Console.WriteLine($"  {g.Key}: {g.Value}");
        Console.WriteLine("angles: " + string.Join(" ", angleCounts.Select(kv => $"{kv.Key}:{kv.Value}")));
        Console.WriteLine("crossings: " + string.Join(" ", crossingCounts.Select(kv => $"{kv.Key}:{kv.Value}")));
        foreach (var kv in patterns.OrderBy(k => k.Key)) Console.WriteLine($"  pattern {kv.Key}: {kv.Value}");
        Console.WriteLine($"candidate rejection rate per pattern (of {3000 / RoadPatterns.Names.Length}):");
        foreach (var kv in rejectByPattern.OrderBy(k => k.Key)) Console.WriteLine($"  {kv.Key}: {kv.Value}");
        foreach (var kv in failures.OrderByDescending(k => k.Value).Take(25)) Console.WriteLine($"  {kv.Value,5}  {kv.Key}");
        return 0;
    }

    /// <summary>Writes previews of n variants of every hand-designed shape, and how often each shape fits.</summary>
    static int Shapes(string outDir, int n)
    {
        Directory.CreateDirectory(outDir);
        var cfg = DefaultGameConfig.Create();
        var gen = new MapGenerator(cfg.map);
        for (int shape = 0; shape < RoadShapes.Names.Length; shape++)
        {
            int found = 0, tried = 0;
            var errors = new HashSet<string>();
            for (; tried < 1000 && found < n; tried++)
            {
                var c = gen.BuildCandidate(shape, 0, Rng.Derive(tried, 5), tried, 0);
                if (c == null) continue;
                var v = MapValidator.Validate(c, cfg.map);
                if (v.IsValid) File.WriteAllText(Path.Combine(outDir, $"{shape:00}-{found++:00}.svg"), RenderSvg(c, cfg, null));
                else errors.UnionWith(v.Errors);
            }
            Console.WriteLine($"{RoadShapes.Names[shape]}: {found} of {tried} {string.Join("; ", errors.Take(4))}");
        }
        return 0;
    }

    static int Cand(string outDir, int pattern, int n)
    {
        Directory.CreateDirectory(outDir);
        var cfg = DefaultGameConfig.Create();
        var gen = new MapGenerator(cfg.map);
        for (int i = 0; i < n; i++)
        {
            var c = gen.BuildCandidate(pattern, RoadShaper.TurnAngles[i % RoadShaper.TurnAngles.Length], Rng.Derive(i, 5), i, 0);
            if (c == null) { Console.WriteLine($"{i}: pattern does not fit"); continue; }
            var v = MapValidator.Validate(c, cfg.map);
            Console.WriteLine($"{i}: {v}");
            File.WriteAllText(Path.Combine(outDir, $"cand_{pattern}_{i}.svg"), RenderSvg(c, cfg, null));
        }
        return 0;
    }

    public static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    static int Svg(string outDir, int[] seeds)
    {
        Directory.CreateDirectory(outDir);
        var cfg = DefaultGameConfig.Create();
        var gen = new MapGenerator(cfg.map);
        foreach (int seed in seeds)
        {
            var m = gen.Generate(seed);
            File.WriteAllText(Path.Combine(outDir, $"map_{seed}.svg"), RenderSvg(m, cfg, null));
        }
        return 0;
    }

    public static string RenderSvg(MapData m, GameConfig cfg, GameSession session)
    {
        const float s = 40f;
        float W = m.Field.Width * s, H = m.Field.Height * s;
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{F(W)}' height='{F(H + 30)}' viewBox='0 0 {F(W)} {F(H + 30)}'>");
        sb.Append($"<rect width='{F(W)}' height='{F(H + 30)}' fill='#070a1a'/>");
        // Buildable cells
        var rules = new PlacementRules(m, cfg.map);
        for (float y = 0.125f; y < m.Field.Height; y += 0.25f)
            for (float x = 0.125f; x < m.Field.Width; x += 0.25f)
                if (rules.IsTerrainBuildable(new Vec2(x, y)))
                    sb.Append($"<rect x='{F((x - 0.125f) * s)}' y='{F((m.Field.Height - y - 0.125f) * s)}' width='{F(0.25f * s)}' height='{F(0.25f * s)}' fill='#1d2550'/>");
        var pts = string.Join(" ", m.Road.Points.Select(p => $"{F(p.x * s)},{F((m.Field.Height - p.y) * s)}"));
        sb.Append($"<polyline points='{pts}' fill='none' stroke='#2a1846' stroke-width='{F(cfg.map.roadWidth * s)}' stroke-linejoin='miter'/>");
        sb.Append($"<polyline points='{pts}' fill='none' stroke='#b05cff' stroke-width='2'/>");
        sb.Append($"<circle cx='{F(m.Entrance.x * s)}' cy='{F((m.Field.Height - m.Entrance.y) * s)}' r='{F(cfg.map.portalRadius * s)}' fill='none' stroke='#3cffb4' stroke-width='3'/>");
        sb.Append($"<circle cx='{F(m.Exit.x * s)}' cy='{F((m.Field.Height - m.Exit.y) * s)}' r='{F(cfg.map.portalRadius * s)}' fill='none' stroke='#ff1f4b' stroke-width='3'/>");
        if (session != null)
        {
            foreach (var t in session.Towers)
                sb.Append($"<circle cx='{F(t.Position.x * s)}' cy='{F((m.Field.Height - t.Position.y) * s)}' r='{F(cfg.map.towerRadius * s)}' fill='#00f6ff' opacity='0.8'/>");
        }
        sb.Append($"<text x='6' y='{F(H + 20)}' fill='white' font-family='monospace' font-size='14'>seed {m.Seed} {m.PatternName} len {m.OnFieldLength:0.0} turns {m.TurnCount}x{m.TurnAngle} cross {m.CrossingCount} build {m.BuildableFraction:0.00} spots {m.UsefulBuildSpots}{(m.UsedFallback ? " FALLBACK" : "")}</text>");
        sb.Append("</svg>");
        return sb.ToString();
    }
}
