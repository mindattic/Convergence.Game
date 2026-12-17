#if CONVERGENCE_DEV || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Automation
{
    /// <summary>Battle routes: start a battle, autoplay, speed, turn mode, commands, the bot's suggestion, combo and banner reads.</summary>
    public sealed partial class AutomationServer
    {
        private object BattleRoutes(string path, System.Collections.Specialized.NameValueCollection q, Action<object> reply, GameApp app)
        {
            switch (path)
            {
                case "battle":
                {
                    if (app.Save == null) { app.Save = Progression.NewGame(app.Content, "Bot"); app.Slot = 2; }
                    var stage = q["stage"] ?? app.Content.CampaignStages()[0].Id;
                    app.Router.Push(new BattleScreen(stage));
                    return new { ok = true, stage };
                }
                case "randombattle":
                {
                    // Battle-clip demo: picks a random real stage (any theme, main or postgame) and a
                    // random wave from it — one enemy family grouping, per the house "never mix families
                    // in a wave" convention — as a single-wave skirmish. Registers a throwaway synthetic
                    // StageDef in the in-memory ContentDb (never touches the JSON on disk) so the normal
                    // BattleFactory.Build path — party, LevelOverride-aware recommended level, everything —
                    // works exactly like a real stage. Launch with -capture-config pointing at
                    // capture.json (its "enabled" still true) to turn each one into its own short
                    // clip via its battle-start/battle-end rules — MindAttic.Media.Capture only reads that
                    // file when told to with -capture-config, never just because it sits in
                    // StreamingAssets (see tools/harness.py's battle_clips()).
                    // Earlier calls' throwaway stages must not re-enter the pool — a prior run of this
                    // same endpoint, left running, fed itself its own synthetic stages as "random real"
                    // sources within a few dozen calls, compounding (skirmish of a skirmish of a...) and
                    // collapsing variety toward whatever got picked early. Prune them before picking.
                    // Safe while the last skirmish's level-up/results screens are still up (GG-T127): those read the
                    // stage's name and theme from the BattleReport, and LevelUpScreen stops its fanfare when popped.
                    const string SynthPrefix = "skirmish-";
                    foreach (var oldId in app.Content.Stages.Keys.Where(k => k.StartsWith(SynthPrefix)).ToList())
                        app.Content.Stages.Remove(oldId);
                    var realStages = app.Content.Stages.Values.Where(s => !s.IsTest && s.Waves.Count > 0).ToList();
                    if (realStages.Count == 0) return new { error = "no stages available" };
                    // stage=/wave= (GG-T241) pin the pick, e.g. a biome finale's boss wave.
                    var src = q["stage"] != null ? app.Content.TryStage(q["stage"]) : realStages[UnityEngine.Random.Range(0, realStages.Count)];
                    if (src == null || src.Waves.Count == 0) return new { error = "unknown stage" };
                    var wave = q["wave"] != null ? src.Waves[Mathf.Clamp(I(q, "wave"), 0, src.Waves.Count - 1)] : src.Waves[UnityEngine.Random.Range(0, src.Waves.Count)];
                    // GG-T3121: enemies=N repeats the wave's foes (fixed tiles dropped) until it fields N, and waves=N fights
                    // it N times over (level=N sets the foes' level), e.g. to fill the recovery tray past its four slots and keep it filled.
                    if (q["enemies"] != null && wave.Enemies.Count > 0)
                    {
                        int want = Mathf.Max(1, I(q, "enemies"));
                        wave = new WaveDef
                        {
                            Enemies = Enumerable.Range(0, want).Select(i => wave.Enemies[i % wave.Enemies.Count])
                                .Select(e => new SpawnDef { Class = e.Class, Level = e.Level, DelayTicks = e.DelayTicks, RuleBreak = e.RuleBreak }).ToList(),
                        };
                    }
                    int srcIndex = app.Content.CampaignStages().FindIndex(x => x.Id == src.Id);
                    int level = q["level"] != null ? Mathf.Max(1, I(q, "level")) : src.LevelOverride ?? (srcIndex >= 0 ? Progression.RecommendedLevel(srcIndex) : 5);
                    var synthId = SynthPrefix + Guid.NewGuid().ToString("N").Substring(0, 8);
                    app.Content.Stages[synthId] = new StageDef
                    {
                        // keepname=1 (GG-T487 store screenshots): the source stage's own name in the HUD, no "Skirmish".
                        Id = synthId, Name = q["keepname"] == "1" ? src.Name : $"{src.Name} Skirmish", Theme = src.Theme, Background = src.Background,
                        Music = src.Music, IsTest = false, LevelOverride = level, Waves = Enumerable.Repeat(wave, Mathf.Max(1, I(q, "waves", 1))).ToList(),
                    };
                    if (app.Save == null) { app.Save = Progression.NewGame(app.Content, "Bot"); app.Slot = 2; }
                    // ResetTo, not Push: this is meant to be called over and over for "tons of clips" —
                    // Push would grow the screen stack by two (battle, then its postbattle) every time.
                    app.Router.ResetTo(new BattleScreen(synthId));
                    return new { ok = true, stage = synthId, source = src.Id, level, enemies = wave.Enemies.Select(e => e.Class).ToList() };
                }
                case "draftbattle": // GG-T1710: draft a library battle from tags (EncounterGenerator), launch it for preview, save=1 commits it
                {
                    string region = q["region"];
                    if (string.IsNullOrWhiteSpace(region)) return new { error = "region required" };
                    if (!Enum.TryParse(q["kind"], true, out BattleKind kind) || kind == BattleKind.Story)
                        return new { error = $"kind must be one of {string.Join("|", Enum.GetNames(typeof(BattleKind)).Where(n => n != nameof(BattleKind.Story)))}" };
                    var families = (q["families"] ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                    if (families.Count == 0) return new { error = "families required (comma-separated DropTable ids)" };
                    int tier = Mathf.Clamp(I(q, "tier", BattleLibrary.MinTier), BattleLibrary.MinTier, BattleLibrary.MaxTier);
                    string biome = q["biome"];
                    string id = q["id"];

                    var donor = q["stage"] != null ? app.Content.TryStage(q["stage"])
                        : app.Content.Stages.Values.Where(s => !s.IsTest && s.Waves.Count > 0 && string.Equals(s.Theme, region, StringComparison.OrdinalIgnoreCase))
                            .OrderBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (donor == null) return new { error = $"no donor stage found for region '{region}' (or pass stage=<id>)" };

                    int level = I(q, "level", 0);
                    if (level <= 0)
                    {
                        int donorIndex = app.Content.CampaignStages().FindIndex(s => s.Id == donor.Id);
                        level = donor.LevelOverride ?? (donorIndex >= 0 ? Progression.RecommendedLevel(donorIndex) : 5);
                    }
                    int seed = I(q, "seed", 0);
                    if (seed == 0) seed = UnityEngine.Random.Range(1, int.MaxValue);

                    // EncounterPlan.Biome documents the donor's own Theme, not the library tag below -- Generate() doesn't read it either way.
                    var plan = new EncounterPlan { Seed = seed, Biome = donor.Theme, StageId = donor.Id, Families = families, Level = level };
                    StageDef stage;
                    try { stage = EncounterGenerator.Generate(app.Content, plan); }
                    catch (Exception ex) { return new { error = ex.Message }; }
                    if (!string.IsNullOrWhiteSpace(id)) stage.Id = id;

                    // Register in the live ContentDb and launch it, same trick randombattle uses, so the harness/dev
                    // tool can screenshot or play the draft before anyone commits it to disk.
                    app.Content.Stages[stage.Id] = stage;
                    if (app.Save == null) { app.Save = Progression.NewGame(app.Content, "Bot"); app.Slot = 2; }
                    app.Router.ResetTo(new BattleScreen(stage.Id));

                    string saved = null;
                    if (q["save"] == "1")
                    {
                        if (string.IsNullOrWhiteSpace(id)) return new { error = "id required to save" };
#if UNITY_EDITOR
                        var battle = new LibraryBattle { Id = stage.Id, Region = region, Biome = biome, Kind = kind, Tier = tier, Stage = stage };
                        string fileName = q["file"] ?? id;
                        var dir = Path.Combine(Application.dataPath, "Convergence/Resources/Content/battles", region);
                        Directory.CreateDirectory(dir);
                        var filePath = Path.Combine(dir, $"{fileName}.json");
                        var battles = File.Exists(filePath)
                            ? JsonConvert.DeserializeObject<List<LibraryBattle>>(File.ReadAllText(filePath), ContentLoader.Settings) ?? new List<LibraryBattle>()
                            : new List<LibraryBattle>();
                        battles.RemoveAll(b => string.Equals(b.Id, battle.Id, StringComparison.OrdinalIgnoreCase));
                        battles.Add(battle);
                        File.WriteAllText(filePath, JsonConvert.SerializeObject(battles, Formatting.Indented, ContentLoader.Settings));

                        var indexPath = Path.Combine(Application.dataPath, "Convergence/Resources/Content/battles/index.json");
                        var entries = File.Exists(indexPath) ? JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(indexPath)) ?? new List<string>() : new List<string>();
                        var entry = $"{region}/{fileName}";
                        if (!entries.Any(e => string.Equals(e, entry, StringComparison.OrdinalIgnoreCase)))
                        {
                            entries.Add(entry);
                            entries.Sort(StringComparer.OrdinalIgnoreCase);
                            File.WriteAllText(indexPath, JsonConvert.SerializeObject(entries, Formatting.Indented));
                        }
                        UnityEditor.AssetDatabase.Refresh();
                        saved = $"battles/{entry}.json";
#else
                        return new { error = "save only works from the Unity Editor" };
#endif
                    }

                    return new { ok = true, draft = stage.Id, region, kind = kind.ToString(), tier, level, seed, families, saved,
                                 waves = stage.Waves.Count, enemies = stage.Waves.SelectMany(w => w.Enemies).Select(e => e.Class).Distinct().ToList() };
                }
                case "tilt": // GG-T682: stand in for the accelerometer (gravity x,y,z in device axes); off=1 hands it back
                    StageTilt.Simulated = q["off"] == "1" ? (Vector3?)null : new Vector3(F(q["x"], 0), F(q["y"], -1), F(q["z"], 0));
                    return new { ok = true, simulated = StageTilt.Simulated.HasValue, tilt = new[] { StageTilt.Last.x, StageTilt.Last.y } };
                case "autoplay":
                    if (InBattle(app, out var bs)) { bs.AutoPlay = q["on"] != "0"; return new { ok = true }; }
                    return NotInBattle;
                case "speed":
                    Tween.Speed = F(q["x"], 1);
                    app.Settings.BattleSpeed = Tween.Speed;
                    return new { ok = true, Tween.Speed };
                case "turnmode": // GG-T775: mode=<TurnMode name> sets the profile's mode in memory (never saved); no mode reads it back
                {
                    if (!string.IsNullOrEmpty(q["mode"]))
                    {
                        if (!TurnModeSetting.TryParseBuilt(q["mode"], out var tm, out var tmError)) return new { error = tmError };
                        app.Settings.TurnMode = tm;
                    }
                    return new { ok = true, turn_mode = app.Settings.TurnMode.ToString(), built = TurnModes.Available.Select(m => m.ToString()).ToList(), save_lock = app.Save?.TurnModeLock?.ToString() };
                }
                case "economy": // GG-T3339: economy=<ActionEconomy name> sets the dev "Action economy" the lab rooms read; no economy reads it back
                {
                    if (!string.IsNullOrEmpty(q["economy"]))
                    {
                        if (!Enum.TryParse(q["economy"], true, out ActionEconomy ae) || !Enum.IsDefined(typeof(ActionEconomy), ae) || int.TryParse(q["economy"], out _))
                            return new { error = "unknown action economy " + q["economy"] };
                        Dev.DevOptions.SetActionEconomy(ae);
                    }
                    return new { ok = true, action_economy = Dev.DevOptions.ActionEconomy.ToString(), economies = Enum.GetNames(typeof(ActionEconomy)) };
                }
                case "cmd":
                {
                    if (!InBattle(app, out var b)) return NotInBattle;
                    if (!b.CanCommand()) return new { error = "busy" };
                    BattleCommand cmd = null;
                    switch (q["type"])
                    {
                        case "shield": cmd = new ForfeitTurnForAbilityCurrencyCommand(); break;
                        case "dev": cmd = Enum.TryParse<DevCheat>(q["cheat"], true, out var dc) ? new DevCheatCommand { Cheat = dc } : null; break; // GG-T3145: cheat=<DevCheat>, e.g. ShardComboRig
                        case "move": cmd = new MoveCommand { HeroId = I(q, "hero"), Path = ParseTiles(q["path"]) }; break;
                        case "order": cmd = new OrderCommand { OrderId = q["id"], Targets = (q["targets"] ?? "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).Select(t => (int)F(t)).ToList() }; break; // GG-T1466: id=<order> targets=<unit>[,<unit>]
                        case "use": cmd = new UseSlotCommand { HeroId = I(q, "hero"), Slot = I(q, "slot"), Target = At(q), Targets = q["targets"] != null ? ParseTiles(q["targets"]) : new List<Coord>() }; break;
                    }
                    if (cmd == null) return new { error = "bad type" };
                    b.Commit(cmd);
                    StartCoroutine(WaitIdle(0, reply));
                    return Pending;
                }
                case "replay": return ReplayRoute(q, reply, app); // GG-T3350: tools/feel_capture.py plays one record twice
                case "suggest":
                {
                    if (!InBattle(app, out var sb2)) return NotInBattle;
                    var cmd = new Convergence.Core.Bot.HeroBot(5).BestMove(sb2.State);
                    if (cmd == null) return new { error = "no move" };
                    var pv = BattleEngine.PreviewMove(sb2.State, cmd.HeroId, cmd.Path);
                    var hero = sb2.State.UnitById(cmd.HeroId);
                    return new { hero = cmd.HeroId, from = new[] { hero.Pos.X, hero.Pos.Y }, path = cmd.Path.Select(c => new[] { c.X, c.Y }).ToList(), pincers = pv.Pincers.Count,
                                 moved = pv.Positions.Where(kv => kv.Key != cmd.HeroId && sb2.State.UnitById(kv.Key).Pos != kv.Value).Select(kv => new { id = kv.Key, x = kv.Value.X, y = kv.Value.Y }).ToList() };
                }
                case "combo": // GG-T852: the combo meter (shown and model), best combo and top supporter
                    if (InBattle(app, out var cbs)) return cbs.ComboReport();
                    return NotInBattle;
                case "banner":
                {
                    // GG-T358: "shown" is every banner/billboard line this battle has put up, so an opening announcement
                    // the billboard already dropped is still readable. "hint" is the hint or tip in the description panel (GG-T1824).
                    var bnr = app.Router.Current as BattleScreen;
                    return new { text = bnr?.BannerText, hint = bnr?.AdviceText, shown = bnr?.ShownLines?.ToList() };
                }
            }
            return Unrouted;
        }

        /// <summary>GG-T3350: the dials <c>replay&amp;op=start</c> turned, with the value each held before, so <c>op=end</c> puts
        /// the device's own tuning back.</summary>
        private static readonly Dictionary<string, float> replayDialsBefore = new Dictionary<string, float>();

        /// <summary>
        /// GG-T3350: replay a recorded battle, one command at a time, for tools/feel_capture.py (docs/FEEL_LAB.md).
        /// <c>op=start&amp;stage=&amp;seed=[&amp;economy=][&amp;turnmode=][&amp;difficulty=][&amp;dials=id:v,id:v]</c> builds the stage
        /// on the loaded save with the record's seed, action economy and turn mode, turns the named feel dials (Core dials
        /// reach BattleConfig until op=end) and pushes the battle; it replies once the opening has played.
        /// <c>op=cmd&amp;json=</c> commits one recorded command (the record's "command" object, CommandCodec's shape) and
        /// replies with the state once it has played out. <c>op=end</c> puts the dials back and leaves the battle.
        /// The party is the loaded save's, not the record's, so both arms of a comparison fight with the same heroes.
        /// </summary>
        private object ReplayRoute(System.Collections.Specialized.NameValueCollection q, Action<object> reply, GameApp app)
        {
            switch (q["op"])
            {
                case "start":
                {
                    if (app.Save == null) { app.Save = Progression.NewGame(app.Content, "Bot"); app.Slot = 2; }
                    var stage = app.Content.TryStage(q["stage"] ?? "");
                    if (stage == null) return new { error = "unknown stage " + q["stage"] };
                    if (!int.TryParse(q["seed"], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var seed)) return new { error = "seed is a whole number" };
                    var mode = app.Settings?.TurnMode ?? TurnModes.Default;
                    if (!string.IsNullOrEmpty(q["turnmode"]) && !TurnModeSetting.TryParseBuilt(q["turnmode"], out mode, out var tmError)) return new { error = tmError };
                    var economy = ActionEconomy.Today;
                    if (!string.IsNullOrEmpty(q["economy"]))
                    {
                        try { economy = CodecEconomy(q["economy"]); }
                        catch (NotSupportedException e) { return new { error = e.Message }; }
                    }
                    var dials = new Dictionary<string, float>();
                    foreach (var pair in (q["dials"] ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var kv = pair.Split(':');
                        if (kv.Length != 2 || Dev.FeelDials.Find(kv[0]) == null) return new { error = "bad dial " + pair };
                        dials[kv[0]] = F(kv[1]);
                    }
                    RestoreReplayDials();
                    foreach (var kv in dials)
                    {
                        replayDialsBefore[kv.Key] = Dev.FeelDials.Value(Dev.FeelDials.Find(kv.Key));
                        Dev.FeelDials.Set(kv.Key, kv.Value);
                    }
                    if (dials.Count > 0) Dev.FeelDials.ApplyCore(); // a dial-set arm reaches BattleConfig as a lab does; a plain replay plays shipped numbers
                    var setup = BattleFactory.Build(app.Content, app.Save, stage, seed,
                        q["difficulty"] != null ? I(q, "difficulty") : app.Settings?.Difficulty?.Level ?? DifficultyTable.Default, mode);
                    setup.ActionEconomy = economy;
                    app.Router.Push(new BattleScreen(setup));
                    StartCoroutine(WaitIdle(1.5f, reply));
                    return Pending;
                }
                case "cmd":
                {
                    if (!InBattle(app, out var b)) return NotInBattle;
                    if (!b.CanCommand()) return new { error = "busy" };
                    BattleCommand cmd;
                    try { cmd = CommandCodec.FromJson(q["json"] ?? ""); }
                    catch (Exception e) { return new { error = "bad command: " + e.Message }; }
                    b.Commit(cmd);
                    StartCoroutine(WaitIdle(0, reply));
                    return Pending;
                }
                case "end":
                    RestoreReplayDials();
                    if (InBattle(app, out _)) app.Router.Back();
                    return new { ok = true };
            }
            return new { error = "op is start, cmd or end" };
        }

        private static ActionEconomy CodecEconomy(string name) =>
            CommandCodec.ReadActionEconomy(new Newtonsoft.Json.Linq.JObject { [CommandCodec.ActionEconomyKey] = name });

        private static void RestoreReplayDials()
        {
            foreach (var kv in replayDialsBefore) Dev.FeelDials.Set(kv.Key, kv.Value);
            replayDialsBefore.Clear();
            Dev.FeelDials.RestoreCore();
        }

        /// <summary>The party mana pool (§3.1.0): its points, its capacity, and the living heroes' costed spells it can pay for now.</summary>
        private static object AbilityCurrencyDump(BattleState s) => new
        {
            points = s.PartyAbilityCurrency, capacity = BattleConfig.PartyAbilityCurrencyCapacity,
            affordable = s.Units.Where(u => u.IsHero && u.Alive).SelectMany(u => Enumerable.Range(0, u.Bar.Count).Where(i => s.SpellPrice(u, i) > 0 && s.SpellReady(u, i)).Select(i => new { hero = u.Id, slot = i, ability = u.Bar[i].AbilityId, price = s.SpellPrice(u, i) })).ToList()
        };
    }
}
#endif
