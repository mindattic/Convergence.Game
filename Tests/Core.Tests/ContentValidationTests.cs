using Convergence.Core.Content;
using System.Linq;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>
    /// Only the happy path (real content validates clean, ContentAndSoakTests) was covered before this
    /// file: a regression in ContentLoader.Validate's cross-reference checks would go unnoticed because
    /// nothing exercised the broken-reference paths. Each test here takes a small, fully valid fixture
    /// and breaks exactly one reference, asserting Validate reports exactly that problem.
    /// </summary>
    public class ContentValidationTests
    {
        private static ContentDb ValidDb()
        {
            var db = new ContentDb();

            db.Buffs["burning"] = new BuffDef { Id = "burning", Name = "Burning" };

            db.Abilities["slash"] = new AbilityDef { Id = "slash", Name = "Slash", Kind = AbilityKind.Skill };
            db.Abilities["bolt"] = new AbilityDef { Id = "bolt", Name = "Bolt", Kind = AbilityKind.Spell, ApplyBuff = "burning" };
            // GG-T3519: a hero class has exactly four Skill/Spell actives of its own, so the knight gets two more.
            db.Abilities["parry"] = new AbilityDef { Id = "parry", Name = "Parry", Kind = AbilityKind.Skill };
            db.Abilities["rally"] = new AbilityDef { Id = "rally", Name = "Rally", Kind = AbilityKind.Skill };

            db.Items["potion"] = new ItemDef { Id = "potion", Name = "Potion", Type = ItemType.Consumable };
            db.Items["ore"] = new ItemDef { Id = "ore", Name = "Ore", Type = ItemType.CraftingMaterial };
            db.Items["blade"] = new ItemDef { Id = "blade", Name = "Blade", Type = ItemType.Equipment };

            db.DropTables["knightdrop"] = new DropTableDef
            {
                Id = "knightdrop",
                Entries = { new DropEntry { Item = "potion", Chance = 1f } },
            };

            db.Recipes["r1"] = new RecipeDef
            {
                Id = "r1",
                Station = CraftStation.Forge,
                BaseItem = "ore",
                Result = "blade",
                Inputs = { new ItemCount { Item = "ore", Count = 1 } },
            };

            db.Traps["spike"] = new TrapDef { Id = "spike", Name = "Spike" };

            db.Pickups["p1"] = new PickupDef { Id = "p1", Name = "Pickup", Weight = 1 };

            // Every class needs a Thumbnail and every enemy its own Support (GG-T306/GG-T307 validator rules).
            db.Classes["goblin"] = new ClassDef { Id = "goblin", Name = "Goblin", Team = Team.Enemy, Thumbnail = new Thumbnail(), Figure = new Figure(), Support = Heal() };

            db.Classes["boss"] = new ClassDef
            {
                Id = "boss",
                Name = "Boss",
                Team = Team.Enemy,
                Thumbnail = new Thumbnail(), Figure = new Figure(),
                Support = Heal(),
                ChargeAbility = "bolt",
                Trap = "spike",
                Trail = "spike",
                BossPhases = { new BossPhaseDef { HpThreshold = 0.5f, OnEnterAbility = "bolt" } },
            };

            db.Classes["knight"] = new ClassDef
            {
                Id = "knight",
                Name = "Knight",
                Team = Team.Hero,
                Acquire = Acquire.Starter,
                Role = "Tank",
                Thumbnail = new Thumbnail(), Figure = new Figure(),
                DropTable = "knightdrop",
                Abilities = { "slash", "bolt", "parry", "rally" },
                DefaultLoadout = { "slash", "bolt", "parry", "item:potion" },
            };

            db.Stages["s1"] = new StageDef
            {
                Id = "s1",
                Name = "S1",
                Waves =
                {
                    new WaveDef
                    {
                        Enemies = { new SpawnDef { Class = "goblin" } },
                        Guests = { new SpawnDef { Class = "goblin" } },
                        SurpriseSpeaker = "goblin",
                    },
                    // GG-T2606: a campaign stage has exactly five waves; no two campaign waves may be the same foes, levels
                    // and tiles (EncounterCatalog), so each one's goblin is a level higher.
                    new WaveDef { Enemies = { new SpawnDef { Class = "goblin", Level = 2 } } },
                    new WaveDef { Enemies = { new SpawnDef { Class = "goblin", Level = 3 } } },
                    new WaveDef { Enemies = { new SpawnDef { Class = "goblin", Level = 4 } } },
                    new WaveDef { Enemies = { new SpawnDef { Class = "goblin", Level = 5 } } },
                },
            };
            db.StageOrder.Add(db.Stages["s1"]);

            db.Campaign.Themes.Add(new ThemeDef { Id = "t1", Name = "T1", Stages = { "s1" } });

            return db;
        }

        private static SupportDef Heal() => new SupportDef { Effect = SupportEffect.Heal, Magnitude = 0.25f, Target = SupportTarget.Attacker, Range = 3 };

        /// <summary>Validates the fixture and asserts it reports exactly one problem, returning it.</summary>
        private static string OneProblem(ContentDb db)
        {
            var problems = ContentLoader.Validate(db);
            Assert.That(problems, Has.Exactly(1).Items);
            return problems.Single();
        }

        [Test]
        public void Baseline_fixture_validates_clean()
        {
            Assert.That(ContentLoader.Validate(ValidDb()), Is.Empty);
        }

        [Test]
        public void Foe_immune_to_physical_and_all_but_one_element_is_reported()
        {
            var db = ValidDb();
            foreach (DamageType t in System.Enum.GetValues(typeof(DamageType)))
                db.Classes["goblin"].Resistances[t] = t == DamageType.Lightning ? 1.5f : 0f;
            Assert.That(OneProblem(db), Does.Contain("immune to Physical"));
            db.Classes["goblin"].Resistances[DamageType.Physical] = 0.25f;
            Assert.That(ContentLoader.Validate(db), Is.Empty);
        }

        [Test]
        public void Unknown_class_in_stage_wave_enemy_is_reported()
        {
            var db = ValidDb();
            db.Stages["s1"].Waves[0].Enemies[0].Class = "missing";
            Assert.That(OneProblem(db), Does.Contain("unknown class 'missing'"));
        }

        [Test]
        public void Unknown_class_in_stage_wave_guest_is_reported()
        {
            var db = ValidDb();
            db.Stages["s1"].Waves[0].Guests[0].Class = "missing";
            Assert.That(OneProblem(db), Does.Contain("unknown class 'missing'"));
        }

        [Test]
        public void Unknown_class_as_surprise_speaker_is_reported()
        {
            var db = ValidDb();
            db.Stages["s1"].Waves[0].SurpriseSpeaker = "missing";
            Assert.That(OneProblem(db), Does.Contain("surprise speaker"));
        }

        [Test]
        public void Unknown_ability_in_loadout_is_reported()
        {
            var db = ValidDb();
            db.Classes["knight"].DefaultLoadout[0] = "missing";
            Assert.That(OneProblem(db), Does.Contain("loadout"));
        }

        [Test]
        public void Unknown_ability_as_charge_ability_is_reported()
        {
            var db = ValidDb();
            db.Classes["boss"].ChargeAbility = "missing";
            Assert.That(OneProblem(db), Does.Contain("charge"));
        }

        [Test]
        public void Unknown_ability_in_boss_phase_is_reported()
        {
            var db = ValidDb();
            db.Classes["boss"].BossPhases[0].OnEnterAbility = "missing";
            Assert.That(OneProblem(db), Does.Contain("boss phase"));
        }

        [Test]
        public void Null_loadout_entry_is_reported()
        {
            var db = ValidDb();
            db.Classes["knight"].DefaultLoadout.Add(null);
            Assert.That(OneProblem(db), Does.Contain("null entry"));
        }

        [Test]
        public void Unknown_item_in_recipe_is_reported()
        {
            var db = ValidDb();
            db.Recipes["r1"].Result = "missing";
            Assert.That(OneProblem(db), Does.Contain("recipe r1: unknown item 'missing'"));
        }

        [Test]
        public void Unknown_item_in_droptable_is_reported()
        {
            var db = ValidDb();
            db.DropTables["knightdrop"].Entries[0].Item = "missing";
            Assert.That(OneProblem(db), Does.Contain("droptable knightdrop: unknown item 'missing'"));
        }

        [Test]
        public void Unknown_buff_is_reported()
        {
            var db = ValidDb();
            db.Abilities["bolt"].ApplyBuff = "missing";
            Assert.That(OneProblem(db), Does.Contain("unknown buff 'missing'"));
        }

        [Test]
        public void Unknown_trap_is_reported()
        {
            var db = ValidDb();
            db.Classes["boss"].Trap = "missing";
            Assert.That(OneProblem(db), Does.Contain("unknown trap 'missing'"));
        }

        [Test]
        public void Unknown_trail_is_reported()
        {
            var db = ValidDb();
            db.Classes["boss"].Trail = "missing";
            Assert.That(OneProblem(db), Does.Contain("unknown trail 'missing'"));
        }

        [Test]
        public void Theme_referencing_unknown_stage_is_reported()
        {
            var db = ValidDb();
            db.Campaign.Themes[0].Stages[0] = "missing";
            Assert.That(OneProblem(db), Does.Contain("theme t1: unknown stage 'missing'"));
        }
        [TestCase(0)]
        [TestCase(-1)]
        public void Pickup_with_nonpositive_weight_is_reported(int weight)
        {
            var db = ValidDb();
            db.Pickups["p1"].Weight = weight;
            Assert.That(OneProblem(db), Does.Contain("weight must be positive"));
        }
        [TestCase(null)]
        [TestCase("Bogus")]
        public void Invalid_role_is_reported(string role)
        {
            var db = ValidDb();
            db.Classes["knight"].Role = role;
            Assert.That(OneProblem(db), Does.Contain("needs a Role"));
        }

        /// <summary>GG-T837: a support's presentation names a vfx.json effect and a sound cue that exist.</summary>
        [Test]
        public void Support_projectile_and_sfx_must_exist()
        {
            var db = ValidDb();
            db.VfxPrefabs.Effects.Add(new VfxPrefabDef { Id = "Shuriken", Mode = VfxMode.Loop, Source = "GridGame2026 (owned)" });
            db.Classes["knight"].Support = new SupportDef { Effect = SupportEffect.Heal, Magnitude = 0.2f, Projectile = "Shuriken", Motion = SupportMotion.Spin, Sfx = "battle.heal" };
            Assert.That(ContentLoader.Validate(db), Is.Empty);

            db.Classes["knight"].Support.Projectile = "NoSuchVfx";
            Assert.That(OneProblem(db), Does.Contain("Projectile 'NoSuchVfx' is not in vfx.json"));

            db.Classes["knight"].Support.Projectile = "Shuriken";
            db.Classes["knight"].Support.Sfx = "battle.kaboom"; // on the taxonomy's prefix, but no such cue
            Assert.That(OneProblem(db), Does.Contain("Sfx 'battle.kaboom'"));
        }

        /// <summary>GG-T837: every hero class's support reads as its own move — a sound authored, and no two heroes sharing
        /// the same projectile, motion and sound. GG-T3134: a support with no projectile lands as the supporter's own blow
        /// (its weapon's or natural attack's hit-fx profile), so its look is its weapon's.</summary>
        [Test]
        public void Every_hero_support_has_its_own_presentation()
        {
            var heroes = TestKit.Real.Classes.Values.Where(c => c.Team == Team.Hero).ToList();
            var bare = heroes.Where(c => c.Support == null || string.IsNullOrEmpty(c.Support.Sfx)).Select(c => c.Id);
            Assert.That(bare, Is.Empty);
            var twins = heroes.Where(c => !string.IsNullOrEmpty(c.Support.Projectile)).GroupBy(c => c.Support.Projectile + "|" + c.Support.Motion + "|" + c.Support.Sfx).Where(g => g.Count() > 1).Select(g => string.Join("+", g.Select(c => c.Id)));
            Assert.That(twins, Is.Empty);
            Assert.That(ContentLoader.Validate(TestKit.Real).Where(p => p.Contains("Projectile") || p.Contains("Sfx")), Is.Empty);
        }

        /// <summary>GG-T907: a content set with a glossary defines every battle keyword the cards print (Heavy, Floating,
        /// Rooted, Shredded, Frightened, Linked, Volley, the tactical tiles).</summary>
        [Test]
        public void A_glossary_missing_a_battle_keyword_is_reported()
        {
            ContentDb Fixture(string leaveOut)
            {
                var db = ValidDb();
                db.GlossaryOrder.Add(new GlossaryEntry { Id = "burning", Term = "Burning", Text = "On fire." });
                db.GlossaryOrder.Add(new GlossaryEntry { Id = "supporter", Term = "Supporter", Text = "Backs a pincer." });
                foreach (var k in Convergence.Core.Rules.KeywordText.Keywords)
                    if (k != leaveOut) db.GlossaryOrder.Add(new GlossaryEntry { Id = k.ToLowerInvariant().Replace(' ', '_'), Term = k, Text = "A keyword." });
                db.UiLines["keyword/heavy-line"] = "[Heavy]: no drag, shove, pull or swap moves it.";
                Glossary.Index(db);
                return db;
            }
            Assert.That(ContentLoader.Validate(Fixture(null)), Is.Empty);
            Assert.That(OneProblem(Fixture("Volley")), Does.Contain("no entry for the keyword 'Volley'"));
            Assert.That(ContentLoader.Validate(Fixture("Heavy")), Has.Some.Contains("no entry for the keyword 'Heavy'"));
            Assert.That(ContentLoader.Validate(Fixture("Heavy")), Has.Some.Contains("keyword line Heavy: unknown glossary term [Heavy]"));
        }

        /// <summary>GG-T838: every enemy class's support names its family's sound (BIBLE 1.2.3 enemy supports), and its
        /// projectile unless it lands as the supporter's own blow (GG-T3134).</summary>
        [Test]
        public void Every_enemy_support_has_a_presentation()
        {
            var enemies = TestKit.Real.Classes.Values.Where(c => c.Team == Team.Enemy).ToList();
            Assert.That(enemies, Is.Not.Empty);
            var bare = enemies.Where(c => c.Support == null || string.IsNullOrEmpty(c.Support.Sfx)).Select(c => c.Id);
            Assert.That(bare, Is.Empty);
        }

        /// <summary>GG-T3260 (epic GG-T3238 decision 15): every hero class in play lends 1..2 supporter passives, and the
        /// validator reports one that names none; an enemy class may name none.</summary>
        [Test]
        public void Every_hero_class_lends_a_passive()
        {
            var heroes = TestKit.Real.Classes.Values.Where(c => c.Team == Team.Hero && !c.IsCut).ToList();
            Assert.That(heroes, Has.Count.EqualTo(70));
            var off = heroes.Where(c => c.Passives == null || c.Passives.Count < 1 || c.Passives.Count > PassiveDef.MaxPerClass).Select(c => c.Id);
            Assert.That(off, Is.Empty);
            foreach (var c in heroes)
                foreach (var id in c.Passives) Assert.That(TestKit.Real.TryPassive(id), Is.Not.Null, $"{c.Id}: {id}");
            Assert.That(ContentLoader.Validate(TestKit.Real).Where(x => x.Contains("a hero class lends")), Is.Empty);

            var db = ValidDb();
            db.Passives.Add(new PassiveDef { Id = "purify", Counters = { "poisoned" }, Support = new SupportDef { Effect = SupportEffect.Cleanse, Magnitude = 0f } });
            Assert.That(ContentLoader.Validate(db), Has.Some.Contains("class knight: a hero class lends 1..2 passives"));
            Assert.That(ContentLoader.Validate(db), Has.None.Contains("class goblin: a hero class lends"));
            db.Classes["knight"].Passives.Add("purify");
            Assert.That(ContentLoader.Validate(db), Has.None.Contains("a hero class lends"));
        }

        /// <summary>GG-T3519 (epic GG-T3496): every hero class in play has exactly four Skill/Spell actives, no active is on
        /// two hero classes, and its DefaultLoadout holds at most four of its own actives or item slots (GG-T3520); the shipped
        /// roster passes, and the validator reports a fifth active, a shared active and a bad loadout, but not an enemy's kit.</summary>
        [Test]
        public void Every_hero_class_has_four_unique_actives()
        {
            var heroes = TestKit.Real.Classes.Values.Where(c => c.Team == Team.Hero && !c.IsCut).ToList();
            Assert.That(heroes, Has.Count.EqualTo(70));
            var mine = ContentLoader.Validate(TestKit.Real).Where(x => x.Contains("GG-T3519")).ToList();
            Assert.That(mine, Is.Empty, string.Join("\n", mine));

            var five = ValidDb();
            five.Abilities["lunge"] = new AbilityDef { Id = "lunge", Name = "Lunge", Kind = AbilityKind.Skill };
            five.Classes["knight"].Abilities.Add("lunge");
            Assert.That(OneProblem(five), Does.Contain("class knight: a hero class has exactly 4 Skill/Spell actives, has 5"));

            var passive = ValidDb();
            passive.Abilities["guard_up"] = new AbilityDef { Id = "guard_up", Name = "Guard Up", Kind = AbilityKind.Passive };
            passive.Classes["knight"].Abilities.Add("guard_up");
            Assert.That(ContentLoader.Validate(passive), Has.None.Contains("GG-T3519"), "a Passive after the four actives is not counted");

            var shared = ValidDb();
            shared.Classes["squire"] = new ClassDef
            {
                Id = "squire", Name = "Squire", Team = Team.Hero, Acquire = Acquire.Starter, Role = "Striker",
                Thumbnail = new Thumbnail(), Figure = new Figure(),
                Abilities = { "slash", "bolt", "parry", "rally" },
                DefaultLoadout = { "slash", "bolt", "parry", "item:potion" },
            };
            var sp = ContentLoader.Validate(shared);
            Assert.That(sp, Has.Some.Contains("active slash is also on hero class"));
            Assert.That(sp.Where(x => x.Contains("is also on hero class")), Has.Exactly(4).Items);
            Assert.That(sp.Where(x => x.Contains("is also on hero class")), Has.All.Contains("knight").And.All.Contains("squire"));

            // GG-T3520 (owner 2026-12-19): the loadout is at most four slots shared by the hero's own actives and item stacks.
            var loadout = ValidDb();
            loadout.Classes["knight"].DefaultLoadout.Add("rally");
            Assert.That(OneProblem(loadout), Does.Contain("class knight: DefaultLoadout holds at most 4 entries"), "five entries");

            var foreign = ValidDb();
            foreign.Abilities["lunge"] = new AbilityDef { Id = "lunge", Name = "Lunge", Kind = AbilityKind.Skill };
            foreign.Classes["knight"].DefaultLoadout[2] = "lunge";
            Assert.That(OneProblem(foreign), Does.Contain("class knight: DefaultLoadout holds at most 4 entries"), "an active that is not the hero's own");

            var allActives = ValidDb();
            allActives.Classes["knight"].DefaultLoadout[3] = "rally";
            Assert.That(ContentLoader.Validate(allActives), Is.Empty, "four actives and no item is fine");

            var threeAndItem = ValidDb();
            Assert.That(threeAndItem.Classes["knight"].DefaultLoadout, Is.EqualTo(new[] { "slash", "bolt", "parry", "item:potion" }));
            Assert.That(ContentLoader.Validate(threeAndItem), Is.Empty, "three actives and one item is fine");

            var enemy = ValidDb();
            enemy.Classes["goblin"].Abilities.Add("slash");
            Assert.That(ContentLoader.Validate(enemy), Has.None.Contains("GG-T3519"), "enemy kits are exempt and may share a hero's active");
        }

        [TestCase("blackninja", "grant_extra_attack")]
        [TestCase("speedster", "grant_extra_attack")]
        [TestCase("warchief", "cheer")]
        [TestCase("swordmaster", "whetstone")]
        [TestCase("assassain", "mark_weakness")]
        [TestCase("barbarian", "crack_armor")]
        [TestCase("cleric", "purify")]
        [TestCase("monk", "steady_nerves")]
        [TestCase("shieldmaiden", "shield_ally")]
        [TestCase("blackwitch", "aura_well")]
        public void A_hero_class_lends_its_assigned_passive(string cls, string passive)
        {
            Assert.That(TestKit.Real.Classes[cls].Passives, Does.Contain(passive));
        }
    }
}
