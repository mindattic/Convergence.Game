using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    public sealed class BuffInstance
    {
        public BuffDef Def;
        public int Remaining;
        /// <summary>Tick-unit buffs accumulate timeline ticks here; one duration step per BattleConfig.BuffTickInterval.</summary>
        public int TickAccumulator;
        /// <summary>Set on application; a halting (Frozen) buff skips the turn boundary of the action that applied it.</summary>
        public bool Fresh;
        /// <summary>The unit that applied it, or -1 (GG-T533: the guardian an Intercepts buff hands the blow to).</summary>
        public int SourceId = -1;
        /// <summary>GG-T873: a Links buff's partner (the other foe of a Curse Link), or -1.</summary>
        public int LinkedTo = -1;

        public BuffInstance Clone() => (BuffInstance)MemberwiseClone();
    }

    /// <summary>One armor piece worn in battle (§24.2, GG-T89): mirrors the save's per-piece durability/mastery.</summary>
    public sealed class EquippedPiece
    {
        public string ItemId;
        public int Durability;
        public float Mastery = 1f;
        /// <summary>Armor enchant id (GG-T179): grants its passive while this piece is worn (a broken piece leaves Gear).</summary>
        public string Enchant;

        public EquippedPiece Clone() => (EquippedPiece)MemberwiseClone();
    }

    /// <summary>One AbilityBar slot: an ability (skill/spell) or a consumable item stack.</summary>
    public sealed class AbilitySlot
    {
        public string AbilityId;
        public string ItemId;
        public int Charges;
        public int MaxCharges;
        /// <summary>True when the stack came from the player's inventory (use also consumes the item).</summary>
        public bool FromInventory;
        /// <summary>GG-T3656: the uses this owned stack had at battle start ("item:&lt;id&gt;:&lt;n&gt;:&lt;max&gt;"), so the result
        /// spends it from this to <see cref="Charges"/>; 0 for any other slot.</summary>
        public int StackUses;
        /// <summary>GG-T3229: a gear move, not a bar slot: the worn pieces that grant <see cref="AbilityId"/> (fixed at setup,
        /// after the bar's <see cref="BattleRunner.MaxSlots"/>); null for a bar slot.</summary>
        public List<string> GrantedBy;

        public bool IsEmpty => AbilityId == null && ItemId == null;
        public bool IsItem => ItemId != null;
        public bool IsGranted => GrantedBy != null;

        public AbilitySlot Clone() => (AbilitySlot)MemberwiseClone();
    }

    public sealed class Unit
    {
        public int Id;
        /// <summary>The seat that commands this hero (GG-LAW-13). Seat 0 (the default) in the single-player game;
        /// only a hero's owner may move it or use its bar. Meaningless for enemies.</summary>
        public PlayerId Owner;
        public ClassDef Def;
        public Team Team;
        /// <summary>GG-T1774: the breed this foe rolled (a breeds.json id such as <c>red</c> or <c>shadow</c>), or null for the
        /// art as drawn. Looks only: the App recolours its art; no rule reads it.</summary>
        public string Breed;
        public int Level = 1;
        /// <summary>Enemy turns this unit has started (brains with a rhythm: sluggish, blinkers, burrowers).</summary>
        public int TurnsTaken;
        /// <summary>GG-T3834: turns in a row this coil's head has neither moved nor had a hero beside it.</summary>
        public int CoilIdleTurns;
        /// <summary>GG-T3834: own turns this foe has spent in retreat as the last foe standing.</summary>
        public int LoneRetreats;
        /// <summary>Steps taken toward the next <see cref="ClassDef.TrailRule"/> drop (GG-T370).</summary>
        public int TrailSteps;

        /// <summary>Level-derived stats before equipment.</summary>
        public Stats LevelStats = new Stats();
        /// <summary>Summed equipment stat bonuses.</summary>
        public Stats GearStats = new Stats();

        public int MaxHp;
        public int Hp;

        /// <summary>GG-T3788: a foe's authored strength on this stage (<see cref="BattleEngine.FoeStrikeScale"/>), set at spawn; 1 for
        /// everyone else. It scales the blow before the target's armor takes its share, so a strong foe hurts a tank too: scaled
        /// after armor, only the lightly armored felt it and a stage was a massacre that could not be lost.</summary>
        public float StrikeScale = 1f;

        public Coord Pos;
        public int W = 1;
        public int H = 1;
        public bool OnBoard = true;
        /// <summary>GG-T901 (§14.23): gone under the board in a burrow ambush. <see cref="OnBoard"/> is false meanwhile (so it
        /// is not <see cref="Alive"/>: untargetable, on no tile, its timeline icon off the bar), but it lives and holds its
        /// wave open; <see cref="Pos"/> is its burrow mark's tile. It surfaces when its queued ambush lands or is forced up.</summary>
        public bool Burrowed;
        /// <summary>GG-T901: the ability that sent it under, the blow it strikes as it surfaces.</summary>
        public string BurrowAbility;
        /// <summary>GG-T1916: gone in a Smokebomb's smoke. <see cref="OnBoard"/> is false meanwhile (not <see cref="Alive"/>:
        /// untargetable, on no tile), but it lives, keeps its turn on the timeline and holds the party in the fight;
        /// <see cref="Pos"/> is the tile it left. It reappears on its next turn (<c>BattleRunner.Reappear</c>).</summary>
        public bool Vanished;

        public List<BuffInstance> Buffs = new List<BuffInstance>();
        public Dictionary<string, int> Cooldowns = new Dictionary<string, int>();
        /// <summary>GG-T3627: skill id -> ticks of recharge held (<see cref="LifeRules"/>); full at <see cref="LifeRules.RechargeTicks"/>.</summary>
        public Dictionary<string, int> SkillCharge = new Dictionary<string, int>();
        /// <summary>GG-T3672: skills plus spells this hero has used this battle, against <see cref="BattleConfig.HeroCastsPerBattle"/>.</summary>
        public int AbilityCasts;
        /// <summary>Passive/Reactive ability ids this hero learned (skill-tree nodes, rewards), from <see cref="HeroSpec.Passives"/>
        /// (GG-T296). One of the trigger sources (<see cref="Convergence.Core.Rules.Triggers.Sources"/>).</summary>
        public List<string> Passives = new List<string>();
        /// <summary>Trigger ability id → own turns before it may fire again (<see cref="TriggerDef.Cooldown"/>).</summary>
        public Dictionary<string, int> TriggerCooldowns = new Dictionary<string, int>();
        public List<AbilitySlot> Bar = new List<AbilitySlot>();
        public int UnlockedSlots = 2;
        /// <summary>GG-T1917: the hero's own arrangement of its Abilities sheet (<see cref="Convergence.Core.Rules.ActionTree.For"/>),
        /// or null for the default tree. Never mutated in battle, so Clone()'s shallow copy may share it.</summary>
        public Convergence.Core.Rules.ActionLayout Layout;

        // Equipment (heroes)
        public string WeaponId;
        public float WeaponPower;
        public int WeaponDurability;
        /// <summary>Masterwork stat multiplier for the current weapon (1 = normal, §24.6.2, GG-T46).</summary>
        public float WeaponMastery = 1f;
        /// <summary>Armor pieces currently worn (Head/Torso/Legs/Gloves/Boots), each with its own durability
        /// and Masterwork multiplier; a piece is removed from here the instant it breaks (§24.2, GG-T89).</summary>
        public Dictionary<EquipmentSlot, EquippedPiece> Gear = new Dictionary<EquipmentSlot, EquippedPiece>();
        public float PincerDamageBonus;
        /// <summary>Crit chance (0.2 = +20 points) a Crit supporter lent this unit for the pincer resolving now (GG-T298);
        /// set as the pincer forms, cleared once its attackers have struck.</summary>
        public float SupportCritBonus;
        /// <summary>GG-T3262 (epic GG-T3238 decision 8): extra strikes Grant Extra Attack lent this unit for the pincer
        /// resolving now, one per stack up to <see cref="BattleConfig.PassiveMaxExtraStrikes"/>; lent in Prep, cleared with
        /// <see cref="SupportCritBonus"/> once its attackers have struck.</summary>
        public int SupportExtraStrikes;
        /// <summary>GG-T3262: the damage fraction each lent extra strike lands at (the passive's Magnitude, 0..1).</summary>
        public float SupportExtraStrikeDamage;
        /// <summary>GG-T3262: the PlateHitEvent.AbilityId an extra strike's pip carries ("passive:grant_extra_attack").</summary>
        public string SupportExtraStrikeSource;
        /// <summary>GG-T3264 (epic GG-T3238 decision 9): accuracy points an Accuracy passive (Cheer!) lent this unit for the
        /// pincer resolving now, summed and capped at <see cref="BattleConfig.PassiveMaxAccuracy"/>. Each point adds to its
        /// hit% (still capped at 95) and comes off the defender's Evasion band (Formulas.RollHit);
        /// lent in Prep, cleared with <see cref="SupportCritBonus"/> once its attackers have struck.</summary>
        public float SupportAccuracy;
        public int RegenPerTurn;
        /// <summary>GG-T2983: the meal the hero fights fed on (null = none); its strike buff rides each landed blow.</summary>
        public Convergence.Core.Content.MealDef Meal;
        public Dictionary<DamageType, float> GearResist = new Dictionary<DamageType, float>();
        /// <summary>Armor set bonus tiers currently folded into GearStats/GearResist/PincerDamageBonus/RegenPerTurn
        /// (GG-T182) — kept so a piece breaking mid-battle can take back exactly the tiers it switches off.</summary>
        public List<SetBonusDef> SetBonuses = new List<SetBonusDef>();

        // Snake chain (segmented boss): head has SnakeIndex 0; segments 1..n follow.
        public int SnakeHeadId = -1;
        public int SnakeIndex;

        public int BossPhase = -1;
        /// <summary>A finale boss's rule-break (§14.9, GG-T234).</summary>
        public RuleBreak RuleBreak;
        /// <summary>Rule-break bookkeeping: AxisWard cracks taken; Undying 1 once it has risen.</summary>
        public int RuleBreakCount;
        /// <summary>Damage this hero has dealt this battle (enemy threat targeting, US-080).</summary>
        public int DamageDealt;
        /// <summary>GG-T1581: the hero's Trust tier (§25.20) — +<see cref="BattleConfig.CritPerTrustTier"/> crit and
        /// +<see cref="BattleConfig.EvasionPerTrustTier"/> evasion per tier; Resolve from <see cref="BattleConfig.ResolveTier"/>.</summary>
        public int TrustTier;
        /// <summary>GG-T1581: this battle's Resolve (survive one lethal blow) has been spent.</summary>
        public bool ResolveUsed;
        /// <summary>GG-T3296: its flame cloak was put out this battle; the token stays damp and dull.</summary>
        public bool CloakSnuffed;

        public bool Alive => Hp > 0 && OnBoard;
        public bool IsHero => Team == Team.Hero;
        /// <summary>A hero the player commands (drags, bar, the window): every hero-team unit except an <see cref="IsIndependent"/> one.</summary>
        public bool IsCommandable => Team == Team.Hero && !IsIndependent;
        public bool IsMultiTile => W > 1 || H > 1;
        /// <summary>GG-T891 (§1.1.3, §14.2): a Heavy class (<see cref="ClassDef.Heavy"/>) is never displaced by anyone
        /// else - a drag step into it is refused, a shove, pull, swap or rule drag fizzles - unless it is <see cref="IsFloating"/>.
        /// GG-T882: a <see cref="BuffDef.Heavy"/> buff (the Warden's Anchor Stance) makes any unit Heavy for as long as it lasts.</summary>
        public bool IsHeavy => (Def != null && (Def.Heavy || IsRaging) || HasHeavyBuff) && !IsFloating;
        /// <summary>GG-T882: a buff made it Heavy for a while (<see cref="BuffDef.Heavy"/>, the Warden's Anchor Stance).</summary>
        public bool HasHeavyBuff
        {
            get { foreach (var b in Buffs) if (b.Def.Heavy) return true; return false; }
        }
        /// <summary>GG-T882: wears a <see cref="BuffDef.Braces"/> buff (Anchor Stance): the allies beside it can't be displaced.</summary>
        public bool IsAnchoring
        {
            get { foreach (var b in Buffs) if (b.Def.Braces) return true; return false; }
        }
        /// <summary>GG-T897 (§14.18): carries a Rages buff (the Herd's Raging): Heavy, unpushable, unafraid.</summary>
        public bool IsRaging
        {
            get { foreach (var b in Buffs) if (b.Def.Rages) return true; return false; }
        }
        /// <summary>The buff id that lifts a unit off the ground (buffs.json <c>floating</c>, GG-T859).</summary>
        public const string FloatingBuffId = "floating";
        /// <summary>Hovers (GG-T859, §8.1 Floating): Heavy no longer anchors it, it sets off no ground tile state
        /// (<see cref="RegionBoard.HoversOver"/>), and Rooted can't take hold (<see cref="IsRooted"/>).</summary>
        public bool IsFloating => HasBuff(FloatingBuffId);
        /// <summary>Nothing but its own legs ever moves it: a 2×2 boss, a snake member, remains, or a Heavy unit (GG-T891).</summary>
        public bool WontBudge => IsMultiTile || IsSnakeMember || IsRemains || IsHeavy;
        /// <summary>A grave marker left by an undead (§14.5): solid, never acts except to raise its owner.</summary>
        public bool IsRemains => Def != null && Def.HasTag("Remains");
        /// <summary>An egg laid mid-battle (§14.8): solid, never acts except to hatch.</summary>
        public bool IsEgg => Def != null && Def.HasTag("Egg");
        /// <summary>A body left on the board (§14.7): blocks its tile, never rises, doesn't hold up a wave, rots away.</summary>
        public bool IsCorpse => Def != null && Def.HasTag("Corpse");
        /// <summary>GG-T3412: a board marker, not a fighter: a corpse, remains or an egg. Rules that mean "a real unit" skip
        /// these; a rule that treats one of them differently (fire burns remains) spells out its own test.</summary>
        public bool IsMarker => IsCorpse || IsRemains || IsEgg;
        /// <summary>Class id of the fallen unit a corpse came from (its art, its name).</summary>
        public string CorpseOf;
        /// <summary>Player actions until a corpse rots away.</summary>
        public int DecayIn;
        /// <summary>Armor plate walls (§13.5, GG-T3286), each on a side relative to <see cref="Facing"/>; empty = no plate.
        /// Each blow that lands on a standing wall's edge knocks one pip off it, whatever its damage.</summary>
        public List<ArmorWall> Walls = new List<ArmorWall>();
        /// <summary>The side the unit faces (a cardinal unit vector): its walls turn with it.</summary>
        public Coord Facing = new Coord(0, 1);
        /// <summary>Does any wall still stand?</summary>
        public bool HasPlate => Walls.Exists(w => w.Standing);
        /// <summary>Pips left over every wall, and their full count (0 = no plate).</summary>
        public int PlatePips => Walls.Sum(w => w.Pips);
        public int PlatePipsMax => Walls.Sum(w => w.Max);
        /// <summary>The absolute edge <paramref name="side"/> is on today (GG-T3286).</summary>
        public Coord EdgeOf(PlateSide side) => ArmorWalls.Edge(Facing, side);
        /// <summary>The standing wall on absolute <paramref name="edge"/>, or null when that side is open or broken.</summary>
        public ArmorWall WallOn(Coord edge) => Walls.Find(w => w.Standing && EdgeOf(w.Side) == edge);
        /// <summary>Puts a whole wall on <paramref name="side"/> (setup from the class, or a runtime wall such as Raise
        /// Shield), replacing any wall already there.</summary>
        public ArmorWall AddWall(PlateSide side, int pips, bool unyielding)
        {
            Walls.RemoveAll(w => w.Side == side);
            var wall = new ArmorWall { Side = side, Pips = pips, Max = pips, Unyielding = unyielding };
            Walls.Add(wall);
            return wall;
        }
        /// <summary>For remains: the class and level that rise when its turn arrives.</summary>
        public string RisesAs;
        public int RisesLevel;
        /// <summary>Remains: turns still to pass before the owner rises (§14.5, GG-T261); 0 = rise on the next turn.</summary>
        public int RisesInTurns;
        /// <summary>A guest ally (§25.11), hero-team and player-controlled for this battle only.</summary>
        public bool IsGuest;
        /// <summary>GG-T308 (§2.0): this hero has already acted in the current window (each hero acts once per window).</summary>
        public bool ActedThisWindow;
        /// <summary>GG-T794 (§2.13.2, UnmovedThisRound): this hero has acted in the current round; cleared when the round
        /// resets (<c>TurnRules.ResetTurn</c>) or it joins the party (<c>TurnRules.ClearActed</c>). Never set in other modes.</summary>
        public bool ActedThisRound;
        /// <summary>A neutral recruitable's terms (§25.11.1, GG-T132); kept after it joins. Null for everyone else.</summary>
        public RecruitableDef Recruitable;
        /// <summary>What heroes have done for a recruitable so far: "healed", "healed:&lt;class&gt;", "pincer", "pincer:&lt;class&gt;".</summary>
        public HashSet<string> RecruitMarks = new HashSet<string>();
        public bool IsNeutral => Team == Team.Neutral;
        /// <summary>A risen undead drops nothing the second time.</summary>
        public bool NoLoot;
        /// <summary>
        /// GG-T566: this enemy has died once and paid out (loot, pickup roll, kill tally, bounty credit, remains). The flag
        /// lives on the unit, so it survives a revive (an echoed revive raises the caster's own fallen ally on the same Unit):
        /// its second death drops nothing, credits nothing and leaves no remains that would rise again.
        /// </summary>
        public bool AlreadyLooted;
        public bool IsSnakeSegment => SnakeHeadId >= 0 && SnakeIndex > 0;
        public bool IsSnakeMember => SnakeHeadId >= 0;
        /// <summary>The bounty this unit is the marked target of (§22.4, GG-T431), or null.</summary>
        public string BountyId;
        /// <summary>A bounty target's own title ("Grimjaw the Mauler"); null = the class name.</summary>
        public string Title;
        public bool IsBountyTarget => BountyId != null;
        /// <summary>GG-T3755 (BIBLE 25.6.8): the player's own name and class title for this hero, from <see cref="HeroSpec"/>; null on
        /// every other unit and on a hero not renamed. Words only: rules, saves and records go by <see cref="Def"/>'s id.</summary>
        public string CustomName, CustomTitle;
        /// <summary>The name on screen. Never compare it or use it as a key: two units can share one.</summary>
        public string Name => Title ?? CustomName ?? Def.Name;
        /// <summary>A boss for every rule that asks (immunities, taming's too-mighty refusal, the battle's boss bar and BOSS tag,
        /// GG-T1952): a Boss tag, a rule break, or boss phases.</summary>
        public bool IsBossLike => Def.HasTag("Boss") || RuleBreak != RuleBreak.None || (Def.BossPhases != null && Def.BossPhases.Count > 0);
        /// <summary>Pincer eligibility (bible §1.2, GG-LAW-2): heroes always; enemies only with a society (tag Sentient, GG-T289);
        /// anything carrying the Pincer keyword (a tamed or domesticated monster, or a class tagged Pincer — GG-T303).</summary>
        public bool CanPincer => Team == Team.Hero || Def.HasTag("Sentient") || HasPincerKeyword;

        // ── Taming (§25.11.3, GG-T303) ──
        /// <summary>A wild monster tamed this battle: hero team, acting on its own AI against the party's foes.</summary>
        public bool Tamed;
        /// <summary>Own turns left before a tame wears off (ignored once <see cref="Bonded"/>).</summary>
        public int TameTurnsLeft;
        /// <summary>Bond earned this battle (one per own turn fought while tamed) and what this monster needs to want to join.</summary>
        public int Bond, BondNeeded;
        /// <summary>The bond is full: the tame no longer wears off, and standing at a victory it asks to join (GG-T303).</summary>
        public bool Bonded => Tamed && BondNeeded > 0 && Bond >= BondNeeded;
        /// <summary>A domesticated monster from the roster (HeroSave.Domesticated): always the party's, still on its own AI.</summary>
        public bool Domesticated;
        /// <summary>A hero-team unit the player never commands: it keeps its own timeline icon and acts on its own turn (Umaro, FF VI).</summary>
        public bool IsIndependent => Team == Team.Hero && (Tamed || Domesticated || Wanderer);
        /// <summary>The Pincer keyword (GG-T303): tamed and domesticated monsters may end or support a pincer though not Sentient.</summary>
        public bool HasPincerKeyword => Tamed || Domesticated || (Def != null && Def.HasTag("Pincer"));
        /// <summary>A wild monster fighting for the party only for this battle (not a roster member).</summary>
        public bool IsWildTamed => Tamed && !Domesticated;

        // ── Wanderers (§25.11.2, GG-T342) ──
        /// <summary>A wandering hero met this battle: hero team, fighting on its own AI, earning trust; not a roster member.</summary>
        public bool Wanderer;
        /// <summary>Trust earned this battle (hero pincers that include it, heals from heroes) and its full gauge.</summary>
        public int Trust, TrustNeeded;
        public bool TrustFull => Wanderer && TrustNeeded > 0 && Trust >= TrustNeeded;
        /// <summary>On the party's side for this battle only, never the player's own hero: a wild tamed beast or a wanderer.</summary>
        public bool IsVisitor => IsWildTamed || Wanderer;
        public bool IsRanged => Def.AttackRange > 1;

        // ── Echo (GG-T388): what an Echo copies ──
        /// <summary>The last Active ability (skill or spell, not an item) this unit used this battle, and the unit and tile it
        /// aimed at (-1 = no unit). An Echo (<see cref="Content.AbilityDef.Echoes"/>) picking this unit repeats it.</summary>
        public string LastAbilityId;
        public int LastTargetUnitId = -1;
        public Coord LastAnchor;

        public Stats Effective
        {
            get
            {
                var s = LevelStats + GearStats;
                s.Speed = LevelStats.Speed + GearStats.Speed + GearStats.Agility * 0.5f;
                if (s.Strength < 1) s.Strength = 1;
                if (s.Vitality < 1) s.Vitality = 1;
                if (s.Speed < 1) s.Speed = 1;
                return s;
            }
        }

        public bool Occupies(Coord c) => OnBoard && CoversFrom(Pos, c);

        /// <summary>Would this footprint, anchored at <paramref name="at"/>, cover <paramref name="c"/>?</summary>
        public bool CoversFrom(Coord at, Coord c) => c.X >= at.X && c.X < at.X + W && c.Y >= at.Y && c.Y < at.Y + H;

        /// <summary>
        /// Is <paramref name="tile"/> cardinally next to this unit's footprint were it anchored at <paramref name="at"/>
        /// (and not under it)? The Power Amplifier's alignment rule (§1.2.6), shared by the rule and the bot (GG-T2423).
        /// </summary>
        public bool TouchesTileFrom(Coord at, Coord tile)
        {
            if (CoversFrom(at, tile)) return false;
            foreach (var d in Coord.Cardinals) if (CoversFrom(at, tile + d)) return true;
            return false;
        }

        /// <summary>Does not cover <paramref name="c"/>, and some tile of its footprint is cardinally next to it.</summary>
        public bool IsBesideTile(Coord c)
        {
            if (Occupies(c)) return false;
            foreach (var t in Tiles()) if (t.IsCardinalNeighbor(c)) return true;
            return false;
        }

        public IEnumerable<Coord> Tiles()
        {
            for (int dy = 0; dy < H; dy++)
                for (int dx = 0; dx < W; dx++)
                    yield return new Coord(Pos.X + dx, Pos.Y + dy);
        }

        /// <summary>Cardinal adjacency, footprint-aware (a 2×2 touches any tile beside its body).</summary>
        public bool IsAdjacentTo(Unit o)
        {
            foreach (var a in Tiles())
                foreach (var b in o.Tiles())
                    if (a.IsCardinalNeighbor(b)) return true;
            return false;
        }

        /// <summary>GG-T3412: does this unit's weapon reach <paramref name="o"/> from where both stand: beside it, or within
        /// a ranged weapon's AttackRange? Counters, planners and the bot all ask here.</summary>
        public bool WeaponReaches(Unit o) => IsAdjacentTo(o) || (IsRanged && DistanceTo(o) <= Def.AttackRange);

        public int DistanceTo(Unit o)
        {
            int best = int.MaxValue;
            foreach (var a in Tiles())
                foreach (var b in o.Tiles())
                {
                    int d = a.Manhattan(b);
                    if (d < best) best = d;
                }
            return best;
        }

        /// <summary>Footprint Manhattan distance to <paramref name="c"/> (0 when it stands on it).</summary>
        public int DistanceTo(Coord c)
        {
            int best = int.MaxValue;
            foreach (var t in Tiles()) best = Math.Min(best, t.Manhattan(c));
            return best;
        }

        public bool HasBuff(string id)
        {
            foreach (var b in Buffs) if (b.Def.Id == id) return true;
            return false;
        }

        public bool IsImmobile
        {
            get { foreach (var b in Buffs) if (b.Def.Immobile) return true; return false; }
        }

        /// <summary>Carries a Roots buff (GG-T856): held to its tile, but free to act. Never while <see cref="IsFloating"/>
        /// (GG-T859): roots find no ground to grip.</summary>
        public bool IsRooted
        {
            get { if (IsFloating) return false; foreach (var b in Buffs) if (b.Def.Roots) return true; return false; }
        }

        /// <summary>Carries a Grounds buff (GG-T3526): a flier brought down by a reach shot or a hook.</summary>
        public bool IsGrounded
        {
            get { foreach (var b in Buffs) if (b.Def.Grounds) return true; return false; }
        }

        /// <summary>Tiles this unit steps on its own turn: its class's MoveRange, 1 at most while <see cref="IsGrounded"/>.</summary>
        public int MoveTiles => IsGrounded ? Math.Min(1, Def.MoveRange) : Def.MoveRange;

        /// <summary>Carries a Frightens buff (GG-T916): flees its <see cref="FearSourceId"/>.</summary>
        public bool IsFrightened
        {
            get { foreach (var b in Buffs) if (b.Def.Frightens) return true; return false; }
        }

        /// <summary>The unit the first Frightens buff names as its source, or -1 (GG-T916).</summary>
        public int FearSourceId
        {
            get { foreach (var b in Buffs) if (b.Def.Frightens) return b.SourceId; return -1; }
        }

        public bool IsTimelineHalted
        {
            get { foreach (var b in Buffs) if (b.Def.HaltsTimeline) return true; return false; }
        }

        public bool IsSilenced
        {
            get { foreach (var b in Buffs) if (b.Def.BlocksSpells) return true; return false; }
        }

        /// <summary>Afterimage (GG-T867, the Speedster): the tile its last dash left an afterimage on, until its next turn
        /// (null = none). The afterimage draws foes' attacks (Taunting) and fades when struck or when the turn comes round.</summary>
        public Coord? AfterimageAt;

        /// <summary>GG-T867: true only for the rest of the dash's own action, while <see cref="AfterimageAt"/> stands in as a
        /// pincer end of this unit's (<c>PincerDetector</c>).</summary>
        public bool AfterimagePincers;

        /// <summary>GG-T2440: carries a Hides buff (Prone): its tile is face down and no foe can target, pincer or catch it.</summary>
        public bool IsProne
        {
            get { foreach (var b in Buffs) if (b.Def.Hides) return true; return false; }
        }

        /// <summary>Carries a taunt buff: enemies must come for this hero (§14.1.1).</summary>
        public bool IsTaunting
        {
            get { foreach (var b in Buffs) if (b.Def.Taunts) return true; return false; }
        }

        public float OutgoingDamageMultiplier
        {
            get { float m = 1f; foreach (var b in Buffs) m *= b.Def.OutgoingDamageMultiplier; return m; }
        }

        public float IncomingDamageMultiplier
        {
            get { float m = 1f; foreach (var b in Buffs) m *= b.Def.IncomingDamageMultiplier; return m; }
        }

        public float TimelineSpeedMultiplier
        {
            get { float m = 1f; foreach (var b in Buffs) m *= b.Def.TimelineSpeedMultiplier; return m; }
        }

        public float AccuracyMultiplier
        {
            get { float m = AimMultiplier; foreach (var b in Buffs) m *= b.Def.AccuracyMultiplier; return m; }
        }

        /// <summary>GG-T861: the accuracy a blow aimed into smoke is rolled at (a Blind for that one roll), set by the runner
        /// around a single hit roll and put back to 1 straight after; never saved.</summary>
        public float AimMultiplier = 1f;

        /// <summary>Blind (any accuracy-lowering debuff, today <c>blinded</c>): lower hit and crit chance, and a crit landed
        /// anyway is a Clutch (GG-T566, §13.1.1).</summary>
        public bool IsBlinded => AccuracyMultiplier < 1f;

        /// <summary>Evasion points from equipped gear (GG-T297), summed at spawn; a broken piece takes its share back out.</summary>
        public float GearEvasion;

        /// <summary>Evasion points from gear and buffs (GG-T297); <see cref="Convergence.Core.Rules.Formulas.Evasion"/> adds AGI/Luck and caps it.</summary>
        public float EvasionBonus
        {
            get { float e = GearEvasion; foreach (var b in Buffs) e += b.Def.EvasionBonus; return e; }
        }

        public float ResistanceMultiplier(DamageType type)
        {
            float m = 1f;
            if (Def.Resistances != null && Def.Resistances.TryGetValue(type, out var r)) m *= r;
            if (GearResist != null && GearResist.TryGetValue(type, out var g)) m *= g;
            return m;
        }

        public float HpFraction => MaxHp <= 0 ? 0f : (float)Hp / MaxHp;
        /// <summary>Half its max HP, at least 1.</summary>
        public int HalfMaxHp => Math.Max(1, MaxHp / 2);

        /// <summary>GG-T2362: a copy that shares every list and dictionary with this unit; only for a move preview, whose
        /// walk writes nothing but <see cref="Pos"/>.</summary>
        public Unit ShallowClone() => (Unit)MemberwiseClone();

        public Unit Clone()
        {
            var u = (Unit)MemberwiseClone();
            u.LevelStats = LevelStats.Clone();
            u.GearStats = GearStats.Clone();
            u.Buffs = new List<BuffInstance>(Buffs.Count);
            foreach (var b in Buffs) u.Buffs.Add(b.Clone());
            u.Cooldowns = new Dictionary<string, int>(Cooldowns);
            u.SkillCharge = new Dictionary<string, int>(SkillCharge);
            u.Passives = new List<string>(Passives);
            u.TriggerCooldowns = new Dictionary<string, int>(TriggerCooldowns);
            u.Bar = new List<AbilitySlot>(Bar.Count);
            foreach (var s in Bar) u.Bar.Add(s.Clone());
            u.GearResist = new Dictionary<DamageType, float>(GearResist);
            u.SetBonuses = new List<SetBonusDef>(SetBonuses);
            u.RecruitMarks = new HashSet<string>(RecruitMarks);
            u.Walls = new List<ArmorWall>(Walls.Count);
            foreach (var w in Walls) u.Walls.Add(w.Clone());
            u.Gear = new Dictionary<EquipmentSlot, EquippedPiece>();
            foreach (var kv in Gear) u.Gear[kv.Key] = kv.Value.Clone();
            return u;
        }

        public override string ToString() => $"{Name}#{Id}";
    }
}
