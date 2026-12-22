using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Falling Somnolith shards (BIBLE 14.26, GG-T3111): the odds by region and none without one, the telegraph and
    /// the landing a turn later, the nearest free tile when the target is taken, the lifetime, the cap of two, a pincer's
    /// alignment, the Shard Combo (GG-T3122), a landed shard as a wall (GG-T3123), and charges, magic shards and the
    /// combo's mana (GG-T3124), and the shard rain's pace (GG-T3126). Written, not run.</summary>
    public class ShardTests
    {
        private static Unit Enemy(BattleState s, string cls) => s.Units.First(u => u.Def.Id == cls && u.Alive);

        private static (BattleState s, List<BattleEvent> ev) ShardBattle(int region, int seed = 7, bool force = false)
        {
            var setup = new BattleSetup { Stage = Stage(("tank", 5, 0)), Seed = seed, UnlockedSlots = 5, ShardRegion = region, ForceShard = force };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(5, 7) });
            var ev = new List<BattleEvent>();
            var s = BattleEngine.Create(Mini(), setup, ev);
            return (s, ev);
        }

        /// <summary>Guards until one party turn boundary passes; the events of those commands.</summary>
        private static List<BattleEvent> EndTurn(BattleState s)
        {
            var all = new List<BattleEvent>();
            int turns = s.Results.TurnsEnded;
            for (int i = 0; i < 8 && !s.IsOver && s.Results.TurnsEnded == turns; i++)
                all.AddRange(BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand()));
            Assert.That(s.Results.TurnsEnded, Is.GreaterThan(turns), "a party turn passed");
            return all;
        }

        private static Shard Landed(BattleState s, int x, int y, bool magic = false)
        {
            var sh = new Shard { Id = s.NextShardId++, At = new Coord(x, y), Landed = true, TurnsLeft = BattleConfig.ShardLifetime, Seed = 1, Magic = magic, Charges = Shards.Charges(magic) };
            s.Shards.Add(sh);
            return sh;
        }

        // ── spawn ──────────────────────────────────────────────────────────────

        [Test]
        public void The_odds_rise_by_region_and_are_nil_without_one()
        {
            Assert.That(Shards.Chance(0), Is.EqualTo(0f), "a drill or the Crucible");
            Assert.That(Shards.Chance(1), Is.EqualTo(BattleConfig.ShardChanceBase));
            Assert.That(Shards.Chance(8), Is.EqualTo(BattleConfig.ShardChanceBase + 7 * BattleConfig.ShardChancePerRegion).Within(1e-5f));
            for (int r = 1; r < 8; r++) Assert.That(Shards.Chance(r + 1), Is.GreaterThan(Shards.Chance(r)));
            Assert.That(Shards.Chance(12), Is.EqualTo(Shards.Chance(8)), "past the last region plays as the last");
        }

        [Test]
        public void The_shard_rain_behind_the_board_quickens_on_the_same_region_curve()
        {
            var rain = new ShardRainDef();
            Assert.That(rain.GapFor(BattleConfig.ShardRegions), Is.EqualTo(rain.GapSeconds).Within(1e-4f), "the last region waits GapSeconds");
            for (int r = 1; r < BattleConfig.ShardRegions; r++) Assert.That(rain.GapFor(r + 1), Is.LessThan(rain.GapFor(r)));
            Assert.That(rain.GapFor(0), Is.EqualTo(rain.GapFor(1)), "a drill or the Crucible still rains, at region 1's pace");
            var p = new List<string>();
            rain.Validate(new SkyDef { Shards = new ShardsDef { Images = new List<string> { "Sky/somnolith-shard-00" } } }, p);
            Assert.That(p, Is.Empty);
            rain.NearShare = 1.5f;
            rain.Validate(new SkyDef { Shards = new ShardsDef { Images = new List<string> { "Sky/somnolith-shard-00" } } }, p);
            Assert.That(p, Is.Not.Empty, "NearShare is a share");
            p.Clear();
            rain.NearShare = 0.4f;
            rain.Edge = 2f;
            rain.Validate(new SkyDef { Shards = new ShardsDef { Images = new List<string> { "Sky/somnolith-shard-00" } } }, p);
            Assert.That(p, Is.Not.Empty, "Edge is an opacity (GG-T3209)");
            p.Clear();
            rain.Edge = 0.6f;
            rain.Streaks = ShardRainDef.MaxStreaks + 1;
            rain.Validate(new SkyDef(), p);
            Assert.That(p, Is.Not.Empty, "capped, and needs the sky's shard images");
        }

        [Test]
        public void The_magic_odds_rise_by_region_to_their_cap()
        {
            Assert.That(Shards.MagicChance(1), Is.EqualTo(BattleConfig.ShardMagicChanceBase).Within(1e-5f));
            Assert.That(Shards.MagicChance(2), Is.EqualTo(BattleConfig.ShardMagicChanceBase + BattleConfig.ShardMagicChancePerRegion).Within(1e-5f));
            Assert.That(Shards.MagicChance(7), Is.EqualTo(BattleConfig.ShardMagicChanceCap).Within(1e-5f));
            Assert.That(Shards.MagicChance(8), Is.EqualTo(BattleConfig.ShardMagicChanceCap).Within(1e-5f), "capped");
            Assert.That(Shards.MagicChance(0), Is.EqualTo(Shards.MagicChance(1)), "a dev drop rolls region 1's odds");
            Assert.That(Shards.Charges(false), Is.EqualTo(1));
            Assert.That(Shards.Charges(true), Is.EqualTo(BattleConfig.ShardMagicCharges));
        }

        [Test]
        public void A_shard_is_rolled_magic_or_common_at_its_telegraph_and_lands_as_it_was_told()
        {
            int magic = 0, common = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var (s, ev) = ShardBattle(8, seed);
                for (int t = 0; t < 6 && !s.IsOver; t++) ev.AddRange(EndTurn(s));
                foreach (var tg in ev.OfType<ShardTelegraphedEvent>())
                {
                    if (tg.Magic) magic++; else common++;
                    Assert.That(tg.Charges, Is.EqualTo(Shards.Charges(tg.Magic)), $"seed {seed}");
                    var land = ev.OfType<ShardLandedEvent>().FirstOrDefault(l => l.ShardId == tg.ShardId);
                    if (land == null) continue;
                    Assert.That(land.Magic, Is.EqualTo(tg.Magic));
                    Assert.That(land.Charges, Is.EqualTo(tg.Charges));
                }
            }
            Assert.That(magic, Is.GreaterThan(0), "region 8 rolls magic shards");
            Assert.That(common, Is.GreaterThan(magic), "most are common");
        }

        [Test]
        public void No_shard_falls_in_a_battle_without_a_region()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var (s, ev) = ShardBattle(0, seed);
                for (int t = 0; t < 4 && !s.IsOver; t++) ev.AddRange(EndTurn(s));
                Assert.That(ev.OfType<ShardTelegraphedEvent>(), Is.Empty, $"seed {seed}");
                Assert.That(s.Shards, Is.Empty);
            }
        }

        [Test]
        public void A_late_region_drops_shards_on_free_middle_tiles_and_never_more_than_two()
        {
            int dropped = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var (s, ev) = ShardBattle(8, seed);
                for (int t = 0; t < 6 && !s.IsOver; t++)
                {
                    ev.AddRange(EndTurn(s));
                    Assert.That(s.Shards.Count, Is.LessThanOrEqualTo(BattleConfig.ShardMaxOnBoard), $"seed {seed} turn {t}");
                }
                foreach (var tg in ev.OfType<ShardTelegraphedEvent>())
                {
                    dropped++;
                    Assert.That(tg.At.Y, Is.InRange(BattleConfig.ShardMinRow, BattleConfig.ShardMaxRow));
                    Assert.That(tg.LandsInTurns, Is.EqualTo(1));
                }
            }
            Assert.That(dropped, Is.GreaterThan(0));
        }

        [Test]
        public void The_same_seed_drops_the_same_shards()
        {
            List<string> Run()
            {
                var (s, ev) = ShardBattle(8, 11);
                for (int t = 0; t < 5 && !s.IsOver; t++) ev.AddRange(EndTurn(s));
                return ev.Where(e => e is ShardTelegraphedEvent || e is ShardLandedEvent || e is ShardExpiredEvent).Select(e => e.ToString()).ToList();
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void A_full_board_telegraphs_no_new_shard()
        {
            var (s, _) = ShardBattle(8);
            s.Shards.Clear();
            Landed(s, 0, 3); Landed(s, 1, 3);
            for (int t = 0; t < 2 && !s.IsOver; t++)
                Assert.That(EndTurn(s).OfType<ShardTelegraphedEvent>(), Is.Empty, "two on the board is the cap");
        }

        // ── telegraph, land, expire ────────────────────────────────────────────

        [Test]
        public void A_shard_is_telegraphed_then_lands_the_next_party_turn()
        {
            var (s, ev) = ShardBattle(0, force: true);
            var tg = ev.OfType<ShardTelegraphedEvent>().Single();
            Assert.That(Shards.Free(s, tg.At, s.Shards[0]), Is.True);
            Assert.That(tg.At.Y, Is.InRange(BattleConfig.ShardMinRow, BattleConfig.ShardMaxRow));
            Assert.That(s.Shards.Single().Landed, Is.False);
            Assert.That(Shards.At(s, tg.At), Is.Null, "a telegraphed shard is not on the board yet");

            var land = EndTurn(s).OfType<ShardLandedEvent>().Single();
            Assert.That(land.ShardId, Is.EqualTo(tg.ShardId));
            Assert.That(land.TurnsLeft, Is.EqualTo(BattleConfig.ShardLifetime));
            Assert.That(land.Seed, Is.EqualTo(tg.Seed));
            Assert.That(s.Shards.Single().Landed, Is.True);
            Assert.That(Shards.At(s, land.At), Is.Not.Null);
        }

        /// <summary>A shard telegraphed on <paramref name="at"/>, then a party turn: the landing's events.</summary>
        private static List<BattleEvent> LandOn(BattleState s, Coord at)
        {
            s.Shards.Add(new Shard { Id = s.NextShardId++, At = at, Seed = 1 });
            return EndTurn(s);
        }

        [Test]
        public void A_shard_may_be_telegraphed_on_an_occupied_tile_and_always_lands_on_it()
        {
            var (s, _) = ShardBattle(0);
            var knight = Hero(s, "knight");
            knight.Pos = new Coord(2, 4);
            Assert.That(Shards.Free(s, knight.Pos), Is.True, "a unit does not keep a shard off its tile");
            var land = LandOn(s, new Coord(2, 4)).OfType<ShardLandedEvent>().Single();
            Assert.That(land.At, Is.EqualTo(new Coord(2, 4)));
        }

        [Test]
        public void A_hero_under_a_landing_shard_is_crushed_and_shoved_to_the_nearest_free_tile()
        {
            var (s, _) = ShardBattle(0);
            var knight = Hero(s, "knight");
            knight.Pos = new Coord(2, 4);
            knight.Hp = knight.MaxHp;
            s.Blocks.Add(new Coord(2, 3));
            int expect = (int)Math.Round(knight.MaxHp * BattleConfig.ShardCrushDamage);
            var ev = LandOn(s, new Coord(2, 4));
            var crush = ev.OfType<ShardCrushedEvent>().Single();
            Assert.That(crush.VictimId, Is.EqualTo(knight.Id));
            Assert.That(crush.Damage, Is.EqualTo(expect));
            Assert.That(crush.ShovedTo, Is.EqualTo(new Coord(1, 4)), "distance 1: the lower row is a block, so the lower column");
            var hit = ev.OfType<DamagedEvent>().First(d => d.TargetId == knight.Id);
            Assert.That(ev.IndexOf(hit), Is.GreaterThan(ev.IndexOf(crush)));
            Assert.That(hit.NoteId, Is.EqualTo("shard-crush"));
            Assert.That(knight.Pos, Is.EqualTo(new Coord(1, 4)));
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == knight.Id && d.To == new Coord(1, 4)), Is.True);
            Assert.That(Shards.At(s, new Coord(2, 4)), Is.Not.Null, "the shard embeds");
            Assert.That(s.UnitAt(new Coord(2, 4)), Is.Null, "nobody stands on it");
        }

        [Test]
        public void A_foe_under_a_landing_shard_is_crushed()
        {
            var (s, _) = ShardBattle(0);
            var tank = Enemy(s, "tank");
            var at = tank.Pos;
            int hp = tank.Hp;
            var crush = LandOn(s, at).OfType<ShardCrushedEvent>().Single();
            Assert.That(crush.VictimId, Is.EqualTo(tank.Id));
            Assert.That(crush.Damage, Is.EqualTo((int)Math.Round(tank.MaxHp * BattleConfig.ShardCrushDamage)));
        }

        [Test]
        public void A_lethal_crush_kills_and_shoves_nobody()
        {
            var (s, _) = ShardBattle(0);
            var knight = Hero(s, "knight");
            knight.Pos = new Coord(2, 4);
            knight.Hp = 1;
            var ev = LandOn(s, new Coord(2, 4));
            var crush = ev.OfType<ShardCrushedEvent>().Single();
            Assert.That(crush.ShovedTo, Is.Null);
            Assert.That(knight.Alive, Is.False);
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == knight.Id), Is.False);
        }

        [Test]
        public void A_two_by_two_boss_touching_the_tile_takes_the_boss_share_and_is_shoved_to_a_footprint_that_fits()
        {
            var setup = new BattleSetup { Stage = Stage(("boss", 2, 2)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) });
            var s = BattleEngine.Create(Mini(), setup, new List<BattleEvent>());
            var boss = Enemy(s, "boss");
            var at = new Coord(boss.Pos.X + 1, boss.Pos.Y + 1);
            var ev = LandOn(s, at);
            var crush = ev.OfType<ShardCrushedEvent>().Single();
            Assert.That(crush.VictimId, Is.EqualTo(boss.Id));
            Assert.That(crush.Damage, Is.EqualTo((int)Math.Round(boss.MaxHp * BattleConfig.ShardCrushBossDamage)));
            Assert.That(crush.ShovedTo, Is.Not.Null);
            Assert.That(boss.Pos, Is.EqualTo(crush.ShovedTo.Value), "the whole 2x2 moves");
            Assert.That(boss.Occupies(at), Is.False, "off the shard");
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == boss.Id), Is.True);
            Assert.That(Shards.At(s, at), Is.Not.Null, "the shard embeds");
        }

        [Test]
        public void A_boss_with_no_footprint_to_go_to_shatters_the_shard()
        {
            var setup = new BattleSetup { Stage = Stage(("boss", 2, 2)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) });
            var s = BattleEngine.Create(Mini(), setup, new List<BattleEvent>());
            var boss = Enemy(s, "boss");
            var pos = boss.Pos;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                    if (s.UnitAt(new Coord(x, y)) == null) s.Blocks.Add(new Coord(x, y));
            var ev = LandOn(s, new Coord(pos.X + 1, pos.Y + 1));
            var crush = ev.OfType<ShardCrushedEvent>().Single();
            Assert.That(crush.ShovedTo, Is.Null);
            Assert.That(boss.Pos, Is.EqualTo(pos));
            var gone = ev.OfType<ShardExpiredEvent>().Single();
            Assert.That(ev.IndexOf(gone), Is.GreaterThan(ev.IndexOf(crush)), "it shatters on impact");
            Assert.That(s.Shards, Is.Empty, "no tile is shared");
        }

        [Test]
        public void A_body_or_an_egg_under_a_landing_shard_is_destroyed()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 2, 4), ("goblin", 0, 0)), ("knight", 0, 7));
            var tank = Enemy(s, "tank");
            tank.Def.Tags.Add("Corpse");
            try
            {
                tank.DecayIn = 99;
                s.Timeline.RemoveAll(e => e.OwnerId == tank.Id);
                var ev = LandOn(s, new Coord(2, 4));
                Assert.That(ev.OfType<ShardCrushedEvent>(), Is.Empty, "not crushed and shoved: smashed");
                Assert.That(tank.Alive, Is.False);
                Assert.That(ev.OfType<DiedEvent>().Any(d => d.UnitId == tank.Id), Is.True);
                Assert.That(Shards.At(s, new Coord(2, 4)), Is.Not.Null, "the shard embeds");
            }
            finally { tank.Def.Tags.Remove("Corpse"); }
        }

        // ── a wall ─────────────────────────────────────────────────────────────

        [Test]
        public void A_landed_shard_is_a_wall_and_a_telegraphed_one_is_not()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 3, 0)), ("knight", 2, 5), ("cleric", 5, 7));
            var knight = Hero(s, "knight");
            s.Shards.Add(new Shard { Id = s.NextShardId++, At = new Coord(2, 4) });
            Assert.That(s.IsBlock(new Coord(2, 4)), Is.False, "the telegraph is only a warning");
            Assert.That(BattleEngine.PreviewMove(s, knight.Id, P((2, 4))).StepsTaken.Count, Is.EqualTo(1), "a telegraphed tile may be entered");
            s.Shards.Clear();
            Landed(s, 2, 4);
            Assert.That(s.IsBlock(new Coord(2, 4)), Is.True);
            Assert.That(s.Walkable(new Coord(2, 4)), Is.False);
            Assert.That(s.WalkableFor(new Coord(2, 4), knight), Is.False);
            Assert.That(s.FreeToEnter(new Coord(2, 4)), Is.False);
            Assert.That(BattleEngine.PreviewMove(s, knight.Id, P((2, 4))).StepsTaken, Is.Empty, "nobody steps onto it");
            Assert.That(BattleEngine.PreviewMove(s, knight.Id, P((2, 4), (2, 3))).StepsTaken, Is.Empty, "or through it");
            Assert.That(Shards.ShoveTile(s, knight, new Coord(2, 5)), Is.Not.EqualTo(new Coord(2, 4)), "nobody is shoved onto it");
            Assert.That(Shards.At(s, new Coord(2, 4)), Is.Not.Null);
        }

        [Test]
        public void The_bots_keep_heroes_out_from_under_a_telegraphed_shard_and_foes_step_off()
        {
            var (s, _) = ShardBattle(0);
            var knight = Hero(s, "knight");
            s.Shards.Add(new Shard { Id = s.NextShardId++, At = new Coord(2, 4) });
            Assert.That(Shards.StandValue(s, knight, new Coord(2, 4)), Is.EqualTo(-BattleConfig.ShardCrushAvoidValue));
            Assert.That(Shards.TelegraphedUnder(s, knight, new Coord(2, 4)), Is.Not.Null);
            Assert.That(Shards.TelegraphedUnder(s, knight, new Coord(2, 5)), Is.Null);
        }

        [Test]
        public void A_landed_shard_dissolves_after_its_lifetime()
        {
            var (s, _) = ShardBattle(0);
            var sh = Landed(s, 0, 3);
            for (int t = 1; t < BattleConfig.ShardLifetime; t++)
            {
                Assert.That(EndTurn(s).OfType<ShardExpiredEvent>(), Is.Empty);
                Assert.That(s.Shards, Does.Contain(sh));
            }
            var gone = EndTurn(s).OfType<ShardExpiredEvent>().Single();
            Assert.That(gone.ShardId, Is.EqualTo(sh.Id));
            Assert.That(s.Shards, Is.Empty);
        }

        [Test]
        public void A_clone_owns_its_shards()
        {
            var (s, _) = ShardBattle(0);
            Landed(s, 0, 3);
            var copy = s.Clone();
            copy.Shards[0].TurnsLeft = 1;
            Assert.That(s.Shards[0].TurnsLeft, Is.EqualTo(BattleConfig.ShardLifetime));
        }

        // ── alignment ──────────────────────────────────────────────────────────

        private static Shard Align(BattleState s, Unit u, (int x, int y) at, (int x, int y) shard)
        {
            s.Shards.Clear();
            Landed(s, shard.x, shard.y);
            return Shards.AlignedTo(s, u, new Coord(at.x, at.y));
        }

        [Test]
        public void An_attacker_level_with_a_shard_and_clear_of_actors_and_walls_is_aligned_at_any_distance()
        {
            var (s, _) = ShardBattle(0);
            var k = Hero(s, "knight");
            Assert.That(Align(s, k, (1, 3), (2, 3)), Is.Not.Null, "beside it");
            Assert.That(Align(s, k, (0, 3), (5, 3)), Is.Not.Null, "across the row");
            Assert.That(Align(s, k, (1, 2), (1, 5)), Is.Not.Null, "down the column");
            Assert.That(Align(s, k, (1, 3), (2, 4)), Is.Null, "diagonal");
            s.Shards.Clear();
            s.Shards.Add(new Shard { Id = 99, At = new Coord(2, 3) });
            Assert.That(Shards.AlignedTo(s, k, new Coord(1, 3)), Is.Null, "a telegraphed shard never aligns");
        }

        [Test]
        public void A_unit_or_a_body_between_the_attacker_and_the_shard_breaks_the_line()
        {
            var (s, _) = ShardBattle(0);
            var k = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            cleric.Pos = new Coord(2, 3);
            Assert.That(Align(s, k, (0, 3), (4, 3)), Is.Null, "an ally between");
            var tank = Enemy(s, "tank");
            tank.Pos = new Coord(3, 3);
            cleric.Pos = new Coord(5, 7);
            Assert.That(Align(s, k, (0, 3), (4, 3)), Is.Null, "a foe between");
            tank.Hp = 0;
            tank.Def.Tags.Add("Corpse");
            try { Assert.That(Align(s, k, (0, 3), (4, 3)), Is.Null, "a body between"); }
            finally { tank.Def.Tags.Remove("Corpse"); }
        }

        [Test]
        public void A_wall_between_the_attacker_and_the_shard_breaks_the_line_but_floor_things_do_not()
        {
            var (s, _) = ShardBattle(0);
            var k = Hero(s, "knight");
            s.Traps.Add(new Trap { At = new Coord(2, 3) });
            Assert.That(Align(s, k, (0, 3), (4, 3)), Is.Not.Null, "a trap does not block");
            s.Blocks.Add(new Coord(3, 3));
            Assert.That(Align(s, k, (0, 3), (4, 3)), Is.Null, "a wall does");
            s.Blocks.Remove(new Coord(3, 3));
            Align(s, k, (0, 3), (4, 3));
            Landed(s, 2, 3);
            Assert.That(Shards.AlignedTo(s, k, new Coord(0, 3)), Is.SameAs(s.Shards[1]), "another landed shard is a wall: the nearer one aligns, the far one is cut off");
            s.Shards.RemoveAt(1);
            s.Shards.Add(new Shard { Id = 98, At = new Coord(2, 3) });
            Assert.That(Shards.AlignedTo(s, k, new Coord(0, 3)), Is.SameAs(s.Shards[0]), "a telegraphed shard is no wall");
        }

        // ── the Shard Combo ────────────────────────────────────────────────────

        /// <summary>The cleric at (2,3) and the knight walking from (5,3) to (4,3) pincer the tank at (3,3).</summary>
        private static (BattleState s, List<BattleEvent> ev, Unit tank) Pincer(params Coord?[] shards)
        {
            var db = Mini();
            var (s, _) = Battle(db, Stage(("tank", 3, 3), ("goblin", 0, 0)), ("cleric", 2, 3), ("knight", 5, 3));
            foreach (var sh in shards) if (sh is Coord c && Shards.At(s, c) == null) Landed(s, c.X, c.Y);
            var tank = Enemy(s, "tank");
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "knight").Id, Path = P((4, 3)) });
            Assert.That(ev.OfType<PincerFormedEvent>().Count(), Is.EqualTo(1));
            return (s, ev, tank);
        }

        private static int BlowsBy(BattleState s, List<BattleEvent> ev, string cls, Unit target) =>
            ev.OfType<DamagedEvent>().Where(d => d.TargetId == target.Id && d.SourceId == Hero(s, cls).Id).Sum(d => d.Amount);

        [Test]
        public void A_plain_pincer_makes_no_Shard_Combo()
        {
            var (s, ev, _) = Pincer();
            Assert.That(ev.OfType<ShardComboEvent>(), Is.Empty);
            var (s2, ev2, _) = Pincer(new Coord(3, 5));
            Assert.That(ev2.OfType<ShardComboEvent>(), Is.Empty, "a shard level with neither attacker");
            Assert.That(s2.Shards.Count, Is.EqualTo(1), "and it stays");
        }

        [TestCase(4, 1, TestName = "Shard_Combo_from_a_shard_up_the_attackers_column")]
        [TestCase(4, 5, TestName = "Shard_Combo_from_a_shard_down_the_attackers_column")]
        public void An_aligned_end_is_empowered_in_Prep_and_strikes_harder_and_the_shard_is_spent(int x, int y)
        {
            var (s0, ev0, tank0) = Pincer();
            var (s, ev, tank) = Pincer(new Coord(x, y));
            var combo = ev.OfType<ShardComboEvent>().Single();
            Assert.That(combo.At, Is.EqualTo(new Coord(x, y)));
            Assert.That(combo.AttackerIds, Is.EqualTo(new[] { Hero(s, "knight").Id }), "the tank stands between the cleric and the shard");
            Assert.That(combo.Percent, Is.EqualTo(50));
            Assert.That(combo.SupportPercent, Is.EqualTo(50));
            Assert.That(combo.Magic, Is.False);
            Assert.That(combo.ChargesLeft, Is.EqualTo(0), "a common shard holds one combo");
            Assert.That(s.Shards, Is.Empty, "the shard is spent");
            var shattered = ev.OfType<ShardShatteredEvent>().Single();
            Assert.That(shattered.ShardId, Is.EqualTo(combo.ShardId));
            Assert.That(ev.IndexOf(shattered), Is.GreaterThan(ev.IndexOf(combo)));
            int at = ev.IndexOf(combo);
            var prep = ev.OfType<PincerPhaseEvent>().First(p => p.Phase == PincerPhase.Prep && !p.End);
            Assert.That(at, Is.GreaterThan(ev.IndexOf(prep)), "in the Prep phase");
            Assert.That(ev.Take(at).OfType<DamagedEvent>().Any(d => d.TargetId == tank.Id), Is.False, "before any blow");

            // Blow by blow: each of the knight's hits is +50%, give or take the whole-HP rounding of a small hit (3 → 4.5 → 5).
            int[] Blows(BattleState st, List<BattleEvent> e, Unit t) => e.OfType<DamagedEvent>().Where(d => d.TargetId == t.Id && d.SourceId == Hero(st, "knight").Id).Select(d => d.Amount).ToArray();
            var plain = Blows(s0, ev0, tank0); var boosted = Blows(s, ev, tank);
            Assert.That(plain.Length, Is.GreaterThan(0));
            Assert.That(boosted.Length, Is.EqualTo(plain.Length));
            for (int i = 0; i < plain.Length; i++)
                Assert.That(boosted[i], Is.EqualTo(plain[i] * (1f + BattleConfig.ShardAttackBonus)).Within(1f), "the knight's blows +50%");
            Assert.That(BlowsBy(s, ev, "cleric", tank), Is.EqualTo(BlowsBy(s0, ev0, "cleric", tank0)), "the unaligned end is not");
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.Note == "Shard Strike"), Is.False, "no bonus hits");
        }

        [Test]
        public void An_empowered_attackers_supporters_support_harder()
        {
            // The knight (1,3) and the cleric stepping to (3,3) pincer the tank (2,3); the mage (1,4) lends the knight crit.
            SupportActionEvent Crit(bool shard, out ShardComboEvent combo)
            {
                var db = Mini();
                db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1 };
                var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
                setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
                setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
                setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
                var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
                if (shard) Landed(s, 0, 3);
                var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
                combo = ev.OfType<ShardComboEvent>().SingleOrDefault();
                var act = ev.OfType<SupportActionEvent>().Single(e => e.SupporterId == Hero(s, "mage").Id);
                if (combo != null)
                {
                    Assert.That(combo.AttackerIds, Is.EqualTo(new[] { Hero(s, "knight").Id }));
                    Assert.That(combo.SupporterIds, Is.EqualTo(new[] { Hero(s, "mage").Id }));
                    Assert.That(ev.IndexOf(combo), Is.LessThan(ev.IndexOf(act)), "the combo comes before the support");
                }
                return act;
            }
            var plain = Crit(false, out var none);
            var boosted = Crit(true, out var combo);
            Assert.That(none, Is.Null);
            Assert.That(combo, Is.Not.Null);
            Assert.That(plain.Amount, Is.EqualTo(0.3f).Within(1e-4));
            Assert.That(boosted.Amount, Is.EqualTo(0.3f * (1f + BattleConfig.ShardSupportBonus)).Within(1e-4));
        }

        [Test]
        public void Both_ends_on_one_shard_spend_it_once_and_on_two_shards_spend_both()
        {
            var (s1, _) = ShardBattle(0);
            Landed(s1, 0, 4);
            var one = Shards.Empowered(s1, Hero(s1, "knight"), new Coord(0, 3), Hero(s1, "cleric"), new Coord(0, 5));
            Assert.That(one.Count, Is.EqualTo(2), "both ends empowered");
            Assert.That(one.Select(e => e.Shard).Distinct().Count(), Is.EqualTo(1), "by one shard");
            var (s, ev, _) = Pincer(new Coord(2, 5), new Coord(4, 1));
            Assert.That(ev.OfType<ShardComboEvent>().Count(), Is.EqualTo(2), "the cleric's column and the knight's column");
            Assert.That(ev.OfType<ShardComboEvent>().SelectMany(c => c.AttackerIds), Is.EquivalentTo(new[] { Hero(s, "knight").Id, Hero(s, "cleric").Id }));
            Assert.That(s.Shards, Is.Empty, "both are spent");
            var (s3, ev3, _) = Pincer(new Coord(4, 5), new Coord(2, 1));
            Assert.That(ev3.OfType<ShardComboEvent>().Count(), Is.EqualTo(2), "each end level with its own shard");
        }

        [Test]
        public void The_preview_and_the_hero_bot_see_a_Shard_Combo()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 3, 3), ("goblin", 0, 0)), ("cleric", 2, 3), ("knight", 5, 3));
            var knight = Hero(s, "knight");
            var plain = BattleEngine.PreviewMove(s, knight.Id, P((4, 3)));
            Assert.That(Shards.PreviewEmpowered(s, plain), Is.Empty);
            Landed(s, 4, 5);
            var pv = BattleEngine.PreviewMove(s, knight.Id, P((4, 3)));
            Assert.That(Shards.PreviewEmpowered(s, pv).Select(e => e.End.Id), Is.EqualTo(new[] { knight.Id }), "the preview runs on a copy of the battle, so it names the knight by id");
            Assert.That(HeroBot.ShardValue(s, pv, knight), Is.GreaterThan(BattleConfig.ShardComboValue), "the combo and its mana");
            s.SetPartyAbilityCurrency(BattleConfig.PartyAbilityCurrencyCapacity);
            Assert.That(HeroBot.ShardValue(s, pv, knight), Is.EqualTo(BattleConfig.ShardComboValue).Within(1e-4f), "a full pool takes no mana");
            s.SetPartyAbilityCurrency(0);
            float common = HeroBot.ShardValue(s, pv, knight);
            s.Shards[0].Magic = true; s.Shards[0].Charges = Shards.Charges(true);
            Assert.That(HeroBot.ShardValue(s, pv, knight), Is.GreaterThan(common), "a magic shard is worth more, and keeps charges");
        }

        // ── charges, magic, mana (GG-T3124) ────────────────────────────────────

        [Test]
        public void A_magic_shard_empowers_harder_and_holds_three_combos()
        {
            var (s, ev, _) = PincerOn(magic: true, charges: BattleConfig.ShardMagicCharges);
            var combo = ev.OfType<ShardComboEvent>().Single();
            Assert.That(combo.Magic, Is.True);
            Assert.That(combo.Percent, Is.EqualTo(75));
            Assert.That(combo.SupportPercent, Is.EqualTo(75));
            Assert.That(combo.ChargesLeft, Is.EqualTo(BattleConfig.ShardMagicCharges - 1));
            Assert.That(ev.OfType<ShardShatteredEvent>(), Is.Empty);
            Assert.That(s.Shards.Single().Charges, Is.EqualTo(BattleConfig.ShardMagicCharges - 1), "it stays, a wall still");

            var (s2, ev2, _) = PincerOn(magic: true, charges: 1);
            Assert.That(ev2.OfType<ShardComboEvent>().Single().ChargesLeft, Is.EqualTo(0));
            Assert.That(ev2.OfType<ShardShatteredEvent>().Single().Magic, Is.True, "its last charge shatters it");
            Assert.That(s2.Shards, Is.Empty);
        }

        /// <summary><see cref="Pincer"/> with one shard at (4,1), up the knight's column, of the given kind and charges.</summary>
        private static (BattleState s, List<BattleEvent> ev, Unit tank) PincerOn(bool magic, int charges)
        {
            var db = Mini();
            var (s, _) = Battle(db, Stage(("tank", 3, 3), ("goblin", 0, 0)), ("cleric", 2, 3), ("knight", 5, 3));
            Landed(s, 4, 1, magic).Charges = charges;
            s.SetPartyAbilityCurrency(0);
            var tank = Enemy(s, "tank");
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "knight").Id, Path = P((4, 3)) });
            return (s, ev, tank);
        }

        [Test]
        public void A_Shard_Combo_charges_the_pool_and_a_magic_shard_twice_as_much()
        {
            int Charged(bool magic, out ShardComboEvent combo)
            {
                var (_, ev, _) = PincerOn(magic, Shards.Charges(magic));
                combo = ev.OfType<ShardComboEvent>().Single();
                var gains = ev.OfType<AbilityCurrencyGainedEvent>().Where(g => g.Reason == "shard combo").ToList();
                Assert.That(gains.Count, Is.EqualTo(1), "one gain for the one empowered attacker");
                Assert.That(gains[0].Kind, Is.EqualTo(AbilityCurrencyGainKind.Earned), "the earned mana-charge path");
                Assert.That(combo.AbilityCurrency, Is.EqualTo(ev.OfType<AbilityCurrencyGainedEvent>().Where(g => g.Reason.StartsWith("shard")).Sum(g => g.Amount)));
                return gains[0].Amount;
            }
            int common = Charged(false, out var c1), magic = Charged(true, out var c2);
            Assert.That(common, Is.EqualTo(BattleConfig.ShardComboAbilityCurrency).Within(BattleConfig.ShardComboAbilityCurrency / 10), "about half an orb (damped)");
            Assert.That(magic, Is.EqualTo(BattleConfig.ShardComboAbilityCurrency * BattleConfig.ShardMagicAbilityCurrencyFactor).Within(BattleConfig.ShardComboAbilityCurrency / 5));
            Assert.That(c1.AbilityCurrency, Is.GreaterThan(0));
        }

        [Test]
        public void An_empowered_attackers_supporters_add_a_ability_currency_trickle()
        {
            var db = Mini();
            db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1 };
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            Landed(s, 0, 3);
            s.SetPartyAbilityCurrency(0);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            var combo = ev.OfType<ShardComboEvent>().Single();
            Assert.That(combo.SupporterIds, Does.Contain(Hero(s, "mage").Id));
            var trickle = ev.OfType<AbilityCurrencyGainedEvent>().Where(g => g.Reason == "shard trickle").ToList();
            Assert.That(trickle.Count, Is.EqualTo(combo.SupporterIds.Count), "one trickle a chained supporter");
            Assert.That(trickle.Single(g => g.SourceId == Hero(s, "mage").Id).Amount,
                Is.EqualTo(BattleConfig.ShardSupporterAbilityCurrency).Within(BattleConfig.ShardSupporterAbilityCurrency / 5 + 1));
        }

        [Test]
        public void A_full_pool_takes_no_shard_ability_currency_but_the_combo_still_empowers()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 3, 3), ("goblin", 0, 0)), ("cleric", 2, 3), ("knight", 5, 3));
            Landed(s, 4, 1);
            s.SetPartyAbilityCurrency(BattleConfig.PartyAbilityCurrencyCapacity);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "knight").Id, Path = P((4, 3)) });
            var combo = ev.OfType<ShardComboEvent>().Single();
            Assert.That(combo.AbilityCurrency, Is.EqualTo(0));
            Assert.That(combo.Percent, Is.EqualTo(50));
        }

        [Test]
        public void A_magic_shard_empowers_one_pincer_after_another_while_its_charges_last_in_the_preview()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 3, 3), ("goblin", 0, 0)), ("cleric", 2, 3), ("knight", 5, 3));
            var knight = Hero(s, "knight");
            var sh = Landed(s, 4, 5, magic: true);
            var pv = BattleEngine.PreviewMove(s, knight.Id, P((4, 3)));
            var left = new Dictionary<Shard, int>();
            Assert.That(Shards.PreviewEmpowered(s, pv, left).Single().Shard, Is.EqualTo(sh));
            Assert.That(left[sh], Is.EqualTo(BattleConfig.ShardMagicCharges - 1), "one charge spent, the rest kept");
        }

        // ── dev ────────────────────────────────────────────────────────────────

        [Test]
        public void The_dev_cheat_telegraphs_a_shard()
        {
            var (s, _) = ShardBattle(0);
            var ev = BattleEngine.Apply(s, new DevCheatCommand { Cheat = DevCheat.DropShard });
            Assert.That(ev.OfType<ShardTelegraphedEvent>().Count(), Is.EqualTo(1));
            Assert.That(s.Shards.Count, Is.EqualTo(1));
            var magic = BattleEngine.Apply(s, new DevCheatCommand { Cheat = DevCheat.DropMagicShard }).OfType<ShardTelegraphedEvent>().Single();
            Assert.That(magic.Magic, Is.True);
            Assert.That(magic.Charges, Is.EqualTo(BattleConfig.ShardMagicCharges));
        }
    }
}
