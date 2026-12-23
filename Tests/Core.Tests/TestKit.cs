using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    public static class TestKit
    {
        public static string RepoRoot
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Convergence"))) dir = dir.Parent;
                if (dir == null) throw new DirectoryNotFoundException("Repo root not found");
                return dir.FullName;
            }
        }

        public static string ContentDir => Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Content");

        /// <summary>GG-T2270: reads a CONVERGENCE_* soak variable, falling back to its old GRIDGAME_* name so shells and
        /// scheduled jobs that still set the old one keep working.</summary>
        public static string Env(string name)
        {
            var v = Environment.GetEnvironmentVariable(name);
            const string prefix = "CONVERGENCE_";
            if (v == null && name.StartsWith(prefix, StringComparison.Ordinal))
                v = Environment.GetEnvironmentVariable("GRIDGAME_" + name.Substring(prefix.Length));
            return v;
        }

        private static ContentDb real;
        public static ContentDb Real => real ??= FreshReal();

        /// <summary>A private load of the real content, for a test that registers a stage or def: <see cref="Real"/> is shared by
        /// fixtures running side by side, so nothing may write to it (GG-T527).</summary>
        public static ContentDb FreshReal() => ContentLoader.Load(name =>
        {
            // GG-T276: a balance experiment can point CONVERGENCE_CONTENT_OVERRIDE_DIR at scratch copies of some content files
            // (e.g. an abilities.json with other costs); any file there wins over the repo's, the rest load as usual.
            var o = TestKit.Env("CONVERGENCE_CONTENT_OVERRIDE_DIR");
            var op = string.IsNullOrEmpty(o) ? null : Path.Combine(o, name + ".json");
            if (op != null && File.Exists(op)) return File.ReadAllText(op);
            var p = Path.Combine(ContentDir, name + ".json");
            return File.Exists(p) ? File.ReadAllText(p) : null;
        });

        /// <summary>
        /// GG-T777 (bible §2.13): the turn mode every bot soak plays — CONVERGENCE_TURN_MODE names a <see cref="TurnMode"/>
        /// (any case); unset is <see cref="TurnModes.Default"/>, the one mode the game plays (GG-T2445). An unknown or not-yet-built mode throws
        /// (<see cref="TurnModeSetting.TryParseBuilt"/>) so a typo never silently measures PartyWindow.
        /// </summary>
        public static TurnMode SoakTurnMode
        {
            get
            {
                var v = TestKit.Env("CONVERGENCE_TURN_MODE");
                if (string.IsNullOrWhiteSpace(v)) return TurnModes.Default;
                if (!TurnModeSetting.TryParseBuilt(v, out var mode, out var error)) throw new ArgumentException("CONVERGENCE_TURN_MODE: " + error);
                return mode;
            }
        }

        /// <summary>
        /// GG-T3339: the action economy every bot soak plays — CONVERGENCE_ACTION_ECONOMY names an <see cref="ActionEconomy"/>
        /// (any case); unset is <see cref="ActionEconomy.Today"/>. An unknown name throws so a typo never silently measures Today.
        /// </summary>
        public static ActionEconomy SoakActionEconomy
        {
            get
            {
                var v = TestKit.Env("CONVERGENCE_ACTION_ECONOMY");
                if (string.IsNullOrWhiteSpace(v)) return ActionEconomy.Today;
                if (Enum.TryParse(v.Trim(), true, out ActionEconomy economy) && Enum.IsDefined(typeof(ActionEconomy), economy) && !int.TryParse(v, out _)) return economy;
                throw new ArgumentException("CONVERGENCE_ACTION_ECONOMY: unknown action economy " + v + " (one of " + string.Join(", ", Enum.GetNames(typeof(ActionEconomy))) + ")");
            }
        }

        /// <summary>
        /// GG-T3344: whether the soak's camp prepares for the next stage — CONVERGENCE_SOAK_PREP=off makes
        /// <see cref="CampRoutine.Run"/> skip its stage counters (the A/B's prep-off arm for gate stages); unset or "on" keeps
        /// them. Anything else throws.
        /// </summary>
        public static bool SoakPrep => OnOff("CONVERGENCE_SOAK_PREP", true);

        /// <summary>
        /// GG-T3344: CONVERGENCE_SOAK_PAIRED=on makes the soak's battles line up across arms (tools/turn_modes.py --ab): each
        /// battle's seed depends only on the seed, the stage and the attempt, and only a tallied stage's first attempt is
        /// tallied (later attempts still play, to reach the next stage). Unset or "off" keeps the plain soak. Anything else throws.
        /// </summary>
        public static bool SoakPaired => OnOff("CONVERGENCE_SOAK_PAIRED", false);

        private static bool OnOff(string name, bool unset)
        {
            var v = TestKit.Env(name)?.Trim();
            if (string.IsNullOrEmpty(v)) return unset;
            if (string.Equals(v, "on", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(v, "off", StringComparison.OrdinalIgnoreCase)) return false;
            throw new ArgumentException(name + ": " + v + " is not on or off");
        }

        /// <summary>A tiny, fully controlled content set for rules tests (stats chosen so outcomes are predictable).</summary>
        /// <summary>GG-T3757: walks a campaign harness's party to <paramref name="stageId"/> before it fights there, as BalanceSim
        /// and Test Mode do (<see cref="TestLoop.Walk"/>), so its rests are priced where it really stands instead of reading
        /// every rest after the first camp as free. <paramref name="fight"/> plays and commits one road battle, given its stage id.
        /// A lost road battle takes the bot's rest at a player's price (<see cref="CampRoutine.RestStep"/>, once the Innkeeper has
        /// joined) and walks again, <see cref="TestLoop.LossesBeforeStepBack"/> walks at most; road losses never use up a stage's
        /// tries. A party still short of the stage (beaten back, or a closed road) is stood on it, launched from the list as
        /// Test Mode does, so the harness always goes on. Returns the last walk.</summary>
        public static RoadWalk WalkTo(ContentDb c, SaveData s, string stageId, int seed, Func<string, BattleReport> fight)
        {
            RoadWalk walk = null;
            bool wiped = false;
            for (int n = 0; n < TestLoop.LossesBeforeStepBack; n++)
            {
                walk = TestLoop.Walk(c, s, stageId, b => fight(b.Stage.Id), seed: seed, rightAfterWipe: wiped);
                if (!walk.Lost) break;
                wiped = walk.Wiped;
                if (CampNpcs.Joined(s, CampNpcs.Innkeeper) && s.Roster.Any(h => Inn.MissingHp(c, s, h) > 0)) CampRoutine.RestStep(c, s);
            }
            var region = c.ThemeOf(stageId);
            if (region != null && RegionRoad.Build(c, s, region.Id).Major("Stage:" + stageId) is RoadMajor major) RegionRoad.State(s, region.Id).At = major.Key;
            return walk;
        }

        public static ContentDb Mini()
        {
            var db = new ContentDb();
            Stats S(float str, float vit, float spd, float lck = 0, float intl = 10, float wis = 0) =>
                new Stats { Strength = str, Vitality = vit, Agility = 10, Speed = spd, Luck = lck, Intelligence = intl, Wisdom = wis };
            db.Classes["knight"] = new ClassDef { Id = "knight", Name = "Knight", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = S(20, 10, 10) };
            db.Classes["cleric"] = new ClassDef { Id = "cleric", Name = "Cleric", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = S(20, 10, 10) };
            db.Classes["mage"] = new ClassDef { Id = "mage", Name = "Mage", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = S(10, 10, 10) };
            db.Classes["goblin"] = new ClassDef { Id = "goblin", Name = "Goblin", Team = Team.Enemy, Tags = { "Humanoid", "Sentient" }, BaseStats = S(5, 2, 10), MoveRange = 0, DropTable = "goblin" };
            db.Classes["wolf"] = new ClassDef { Id = "wolf", Name = "Wolf", Team = Team.Enemy, Tags = { "Beast" }, BaseStats = S(5, 2, 10), MoveRange = 1 };
            db.Classes["tank"] = new ClassDef { Id = "tank", Name = "Tank", Team = Team.Enemy, Tags = { "Beast" }, BaseStats = S(1, 200, 1), MoveRange = 0 };
            db.Classes["boss"] = new ClassDef { Id = "boss", Name = "Boss", Team = Team.Enemy, Tags = { "Boss" }, BaseStats = S(5, 50, 5), Footprint = new Footprint { W = 2, H = 2 }, MoveRange = 0 };
            db.Classes["witch"] = new ClassDef { Id = "witch", Name = "Witch", Team = Team.Enemy, Tags = { "Magic" }, BaseStats = S(5, 50, 30, intl: 20), MoveRange = 0, ChargeAbility = "charge_bolt" };
            db.DropTables["goblin"] = new DropTableDef { Id = "goblin", CoinsMin = 3, CoinsMax = 3, Entries = { new DropEntry { Item = "fang", Chance = 1f } } };
            db.Items["fang"] = new ItemDef { Id = "fang", Name = "Fang", Type = ItemType.CraftingMaterial, BaseCost = 4 };
            db.Items["potion"] = new ItemDef { Id = "potion", Name = "Potion", Type = ItemType.Consumable, BaseHealing = 30, MaxStack = 9, BaseCost = 25 };
            db.Items["sword"] = new ItemDef { Id = "sword", Name = "Sword", Type = ItemType.Equipment, Slot = EquipmentSlot.Weapon, Durability = 2, BaseDamage = 3, Stats = new Stats { Strength = 3 } };
            db.Abilities["fireball"] = new AbilityDef { Id = "fireball", Name = "Fireball", Kind = AbilityKind.Spell, Cost = 2, BaseDamage = 18, DamageType = DamageType.Fire, ApplyBuff = "burning", Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Abilities["meteor"] = new AbilityDef { Id = "meteor", Name = "Meteor", Kind = AbilityKind.Spell, Cost = 2, CastTime = 3f, BaseDamage = 22, DamageType = DamageType.Fire, Shape = TargetShape.Diamond, Radius = 2, Mode = TargetMode.PickTile, Filter = TargetFilter.EnemyOnly };
            db.Abilities["heal"] = new AbilityDef { Id = "heal", Name = "Heal", Kind = AbilityKind.Spell, Cost = 1, BaseHeal = 25, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.AllyOnly };
            db.Abilities["frost"] = new AbilityDef { Id = "frost", Name = "Frost", Kind = AbilityKind.Spell, Cost = 2, BaseDamage = 10, DamageType = DamageType.Ice, ApplyBuff = "frozen", Shape = TargetShape.Square, Radius = 1, Mode = TargetMode.PickTile, Filter = TargetFilter.EnemyOnly };
            db.Abilities["teleport"] = new AbilityDef { Id = "teleport", Name = "Teleport", Kind = AbilityKind.Skill, CooldownTurns = 3, IsTeleport = true, Shape = TargetShape.SingleTile, Mode = TargetMode.PickTile, Filter = TargetFilter.EmptyOnly };
            db.Abilities["steal"] = new AbilityDef { Id = "steal", Name = "Steal", Kind = AbilityKind.Skill, CooldownTurns = 3, StealsAbilityCurrency = true, Shape = TargetShape.Cross, Radius = 1, Mode = TargetMode.Auto, Filter = TargetFilter.EnemyOnly };
            db.Abilities["quicken"] = new AbilityDef { Id = "quicken", Name = "Quicken", Kind = AbilityKind.Spell, Cost = 1, HastenU = 0.3f, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.Any };
            db.Abilities["charge_bolt"] = new AbilityDef { Id = "charge_bolt", Name = "Dark Bolt", Kind = AbilityKind.Spell, CastTime = 2.5f, DamageType = DamageType.Dark, Shape = TargetShape.SingleActor };
            db.Abilities["shield_bash"] = new AbilityDef { Id = "shield_bash", Name = "Shield Bash", Kind = AbilityKind.Skill, CooldownTurns = 2, BaseDamage = 12, Knockback = 2, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Buffs["burning"] = new BuffDef { Id = "burning", Name = "Burning", Unit = DurationUnit.Ticks, Duration = 5, DamagePerTick = 4, OnExpireApply = "warm" };
            db.Buffs["warm"] = new BuffDef { Id = "warm", Name = "Warm", Unit = DurationUnit.Ticks, Duration = 3 };
            db.Buffs["frozen"] = new BuffDef { Id = "frozen", Name = "Frozen", Unit = DurationUnit.Turns, Duration = 1, Immobile = true, HaltsTimeline = true, OnExpireApply = "wet" };
            db.Buffs["wet"] = new BuffDef { Id = "wet", Name = "Wet", Unit = DurationUnit.Ticks, Duration = 6 };
            db.Buffs["protection"] = new BuffDef { Id = "protection", Name = "Protection", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 1, IncomingDamageMultiplier = 0.85f };
            db.Buffs["sleep"] = new BuffDef { Id = "sleep", Name = "Sleep", Unit = DurationUnit.Turns, Duration = 3, Immobile = true, BreaksOnDamage = true, BreaksOnMove = true };
            return db;
        }

        public static StageDef Stage(params (string cls, int x, int y)[] enemies) => StageWaves(enemies);

        public static StageDef StageWaves(params (string cls, int x, int y)[][] waves)
        {
            var st = new StageDef { Id = "t", Name = "T", IsTest = true };
            foreach (var w in waves)
            {
                var wave = new WaveDef();
                foreach (var e in w) wave.Enemies.Add(new SpawnDef { Class = e.cls, Level = 1, X = e.x, Y = e.y });
                st.Waves.Add(wave);
            }
            return st;
        }

        public static (BattleState state, List<BattleEvent> events) Battle(ContentDb db, StageDef stage, params (string cls, int x, int y)[] heroes)
        {
            var setup = new BattleSetup { Stage = stage, Seed = 7, UnlockedSlots = 5 };
            foreach (var h in heroes) setup.Party.Add(new HeroSpec { ClassId = h.cls, Start = new Coord(h.x, h.y) });
            var ev = new List<BattleEvent>();
            var s = BattleEngine.Create(db, setup, ev);
            return (s, ev);
        }

        public static Unit At(BattleState s, int x, int y) => s.UnitAt(new Coord(x, y));

        /// <summary>A whole mana grant of <paramref name="orbs"/> x <see cref="BattleConfig.AbilityCurrencyPointsPerCost"/> points into the party pool (§3.1.0), undamped, capped at its capacity.</summary>
        public static void GrantAbilityCurrency(BattleState s, int orbs) => BattleEngine.GainAbilityCurrency(s, orbs * BattleConfig.AbilityCurrencyPointsPerCost, "test");

        /// <summary>The party pool's points (§3.1.0).</summary>
        public static int AbilityCurrencyIn(BattleState s) => s.PartyAbilityCurrency;

        /// <summary>Fills the party pool to <see cref="BattleConfig.PartyAbilityCurrencyCapacity"/> (§3.1.0).</summary>
        public static void AbilityCurrencyFull(BattleState s) => s.SetPartyAbilityCurrency(BattleConfig.PartyAbilityCurrencyCapacity);

        public static Unit Hero(BattleState s, string cls) => s.Units.First(u => u.IsHero && u.Def.Id == cls);

        public static List<Coord> P(params (int x, int y)[] steps) => steps.Select(t => new Coord(t.x, t.y)).ToList();

        /// <summary>
        /// GG-T308: applies <paramref name="cmd"/> as the party's last action of its window — every other hero counts as
        /// having acted — so the clock runs on to the next enemy turn, as one command did before the shared window. For
        /// tests about what happens over enemy turns, not about the window itself.
        /// </summary>
        public static List<BattleEvent> Turn(BattleState s, BattleCommand cmd)
        {
            // One action is the whole party turn when one hero acts per turn; marking the others acted there would mark
            // the party acted and refuse the command ("already-acted").
            if (TurnRules.OneHeroPerTurn(s)) return BattleEngine.Apply(s, cmd);
            int actor = BattleEngine.CommandHeroId(cmd);
            foreach (var u in s.Units) if (u.IsHero && u.Id != actor) u.ActedThisWindow = true;
            var ev = BattleEngine.Apply(s, cmd);
            if (!ev.Exists(e => e is PlayerControlEvent pc && pc.NewWindow) && !s.IsOver)
                foreach (var u in s.Units) if (u.IsHero && u.Id != actor) u.ActedThisWindow = false; // refused: nothing spent
            return ev;
        }

        /// <summary>
        /// GG-T311: puts <paramref name="u"/>'s turn icon as close to the left edge as a hero action still fits in front
        /// of (the longer of a minimum drag and a skill's use time) — the old "Ip = 999, it acts at the end of this
        /// action", now that a gap shorter than an action refuses it. A skill then runs the window out exactly.
        /// </summary>
        public static void ActsAfterAction(BattleState s, Unit u)
        {
            var e = s.TurnEntryOf(u.Id);
            if (e == null) { u.ActedThisWindow = false; return; } // a party-turn mode holds no icon for a hero that has acted: clearing its mark lets it act
            e.StunTicks = 0;
            int need = BattleEngine.NeedTicks(Math.Max(BattleConfig.HeroActionSeconds, BattleEngine.MinDragSeconds));
            e.Ip = Math.Max(0, BattleConfig.BarLength - BattleEngine.TurnRatePerTick(s, u) * need);
        }

        /// <summary>Invariants on one command's event stream (GG-T98): every pincer's formation-time geometry is a legal
        /// line — a single tile thick across its axis, except where a 2×2 foe widens it — and its snapshots line up with its ids.</summary>
        public static void AssertEventInvariants(List<BattleEvent> events)
        {
            if (events == null) return;
            foreach (var p in events.OfType<PincerFormedEvent>())
            {
                Assert.That(p.GeometryError(), Is.Null, $"{p}: {p.GeometryError()}");
                Assert.That(p.OpponentsAt.Select(o => o.UnitId), Is.EqualTo(p.Opponents), $"{p}: opponent snapshots");
                Assert.That(p.SupportersAt.Select(o => o.UnitId), Is.EqualTo(p.Supporters), $"{p}: supporter snapshots");
                Assert.That(p.Attacker1At.UnitId == p.Attacker1 && p.Attacker2At.UnitId == p.Attacker2, Is.True, $"{p}: attacker snapshots");
            }
        }

        /// <summary>Structural invariants that must hold after every command.</summary>
        /// <summary>At most one board item (a pickup or a movable tile) per tile, ever, all on the walkable board (§1.1.3, GG-T129).</summary>
        public static void AssertItemsApart(BattleState s)
        {
            var items = new Dictionary<Coord, string>();
            foreach (var m in s.Movables)
            {
                Assert.That(s.Walkable(m.Pos), Is.True, $"movable off the board at {m.Pos}");
                Assert.That(items.ContainsKey(m.Pos), Is.False, $"two items on {m.Pos}: {(items.TryGetValue(m.Pos, out var o) ? o : null)} and a movable");
                items[m.Pos] = "movable";
            }
            foreach (var p in s.Pickups)
            {
                Assert.That(s.Walkable(p.At), Is.True, $"pickup {p.Id} off the board at {p.At}");
                Assert.That(items.ContainsKey(p.At), Is.False, $"two items on {p.At}: {(items.TryGetValue(p.At, out var o) ? o : null)} and pickup {p.Id}");
                items[p.At] = "pickup " + p.Id;
            }
        }

        public static void AssertInvariants(BattleState s)
        {
            var seen = new Dictionary<Coord, int>();
            foreach (var u in s.Units)
            {
                Assert.That(u.Hp, Is.InRange(0, u.MaxHp));
                if (!u.Alive) continue;
                foreach (var t in u.Tiles())
                {
                    Assert.That(s.WalkableFor(t, u), Is.True, $"{u} out of bounds or on a block at {t}"); // GG-T859: a floater may hover over a hole
                    Assert.That(seen.ContainsKey(t), Is.False, $"Two units on {t}: {u.Id} and {(seen.ContainsKey(t) ? seen[t] : -1)}");
                    seen[t] = u.Id;
                }
            }
            // A movable tile (the Power Amplifier) occupies its tile like an actor: never under a unit (GG-T97).
            foreach (var m in s.Movables)
                Assert.That(seen.ContainsKey(m.Pos), Is.False, $"Movable at {m.Pos} under unit {(seen.ContainsKey(m.Pos) ? seen[m.Pos] : -1)}");
            // Pickups move like actors (GG-T228): never under a unit either.
            foreach (var p in s.Pickups)
                Assert.That(seen.ContainsKey(p.At), Is.False, $"Pickup {p.Id} at {p.At} under unit {(seen.ContainsKey(p.At) ? seen[p.At] : -1)}");
            AssertItemsApart(s);
            Assert.That(s.PartyAbilityCurrency, Is.InRange(0, BattleConfig.PartyAbilityCurrencyCapacity), "the party pool stays within 0..capacity");
            foreach (var e in s.Timeline)
            {
                if (e.Kind == TimelineKind.Hazard) { Assert.That(e.RemainingTicks, Is.GreaterThan(0), $"rule event {e.Id} sits at the edge unresolved"); continue; } // GG-T359: no owner
                var owner = s.UnitById(e.OwnerId);
                Assert.That(owner != null && owner.Alive, Is.True, $"Timeline entry {e.Id} owned by dead/missing unit {e.OwnerId}");
            }
            if (!s.IsOver)
            {
                Assert.That(s.Units.Any(u => u.Alive && u.IsHero), Is.True, "No heroes but battle not over");
                // A reinforcement queued for the current wave (§14.8) legitimately holds the battle open with
                // the board clear — mirrors the same check BattleRunner.CheckEnd makes before ending a wave.
                bool reinforcementPending = s.PendingSpawns.Any(p => !p.Consumed && p.Wave == s.Wave);
                // GG-T901: a foe burrowed under the board (off it, alive) holds the wave open too.
                bool burrowed = s.Units.Any(u => u.Burrowed && u.Hp > 0 && u.Team == Team.Enemy);
                Assert.That(s.Units.Any(u => u.Alive && !u.IsHero) || reinforcementPending || burrowed, Is.True, "No enemies but battle not over");
            }
        }
    }
}
