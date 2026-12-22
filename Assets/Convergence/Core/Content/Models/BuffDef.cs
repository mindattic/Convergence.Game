using System.Collections.Generic;

namespace Convergence.Core.Content
{
    public enum BuffKind { Buff, Debuff }

    /// <summary>What happens when a buff is applied to a unit that already has it (bible §8.6).</summary>
    public enum BuffStacking { Refresh, Stack, Ignore, Upgrade }

    public enum DurationUnit { Turns, Ticks }

    public sealed class BuffDef
    {
        public string Id;
        public string Name;
        public BuffKind Kind = BuffKind.Debuff;
        public DurationUnit Unit = DurationUnit.Turns;
        public int Duration = 1;
        public int DamagePerTick;
        public int HealPerTick;
        public bool Immobile;
        /// <summary>Rooted (GG-T856): the bearer can't step or be displaced (drag swaps, shoves, knockback, pull, swap, rule
        /// moves all stop at it) but still acts, strikes and casts. Unlike <see cref="Immobile"/> it never skips a turn.</summary>
        public bool Roots;
        /// <summary>Grounded (GG-T3526): a flier is down; it steps 1 tile at most and its Agile tag slips no pincer.</summary>
        public bool Grounds;
        /// <summary>GG-T3528: this boon takes the true wound of one enemy blow (<see cref="AbilityDef.TrueWound"/>) in its
        /// bearer's place, then breaks. The blow's damage still lands, cut as usual.</summary>
        public bool TakesTrueWound;
        /// <summary>Heavy (GG-T882): while the bearer carries this it is Heavy (<c>Unit.IsHeavy</c>) as a Heavy class is -
        /// no shove, pull, swap or rule drag moves it, unless it floats. The buff-based path to a temporary Heavy (the
        /// Warden's Anchor Stance); the class flag (<see cref="ClassDef.Heavy"/>) stays the permanent one.</summary>
        public bool Heavy;
        /// <summary>Braces (GG-T882, the Warden's Anchor Stance): every ally cardinally beside the bearer is braced - no foe's
        /// shove, pull, swap or body-shove and no rule drag (the anchor's heave, §14.20.3) moves it (<c>Battle.AnchorStance</c>).
        /// An ally's own drag swap still does.</summary>
        public bool Braces;
        /// <summary>Lasts until the bearer's next action (GG-T882): removed ("acted") as its next command starts, and never
        /// counted down by turns (<see cref="Duration"/> is ignored for it).</summary>
        public bool EndsOnAction;
        /// <summary>Frightened (GG-T916): the bearer flees its fear source. A frightened foe spends its next turn stepping
        /// directly away (no attack) and the fear is spent; a frightened hero can't end a drag beside the source. Bosses
        /// and Heavy units shrug it off (Immune!).</summary>
        public bool Frightens;
        /// <summary>Raging (GG-T897, §14.18 the Herd): the bearer counts as Heavy (<see cref="Battle.Unit.IsHeavy"/>: no
        /// shove, pull, swap or drag moves it, and it shrugs Frightened), Pushback can't set its icon back, a fear it
        /// carries breaks when the rage lands, and a raging Gorer's Bull Rush carries it down its marked line.</summary>
        public bool Rages;
        public bool HaltsTimeline;
        public bool BreaksOnDamage;
        public bool BreaksOnMove;
        public float IncomingDamageMultiplier = 1f;
        /// <summary>Shredded (GG-T857, §8.1): each instance (so each stack) adds this to the bearer's incoming
        /// <see cref="DamageType.Physical"/> damage, additively (3 stacks of 0.10 = ×1.3). Spells of other elements ignore it.</summary>
        public float PhysicalDamageTakenBonus;
        /// <summary>Shredded (GG-T857, §13.5): each application knocks this many pips off the bearer's armor plate, whatever side
        /// the plate faces (a <c>PlateHitEvent</c>, breaking it at 0). Nothing on an unplated unit.</summary>
        public int PlateChip;
        public float TimelineSpeedMultiplier = 1f;
        /// <summary>Signed party tempo this buff adds while it sits on a hero (GG-T268): Slow on heroes is negative, so enemy icons speed up.</summary>
        public int Tempo;
        public float AccuracyMultiplier = 1f;
        /// <summary>Evasion points (GG-T297, §13.1.0) the bearer gains while this sits on it (Blur's +15); -40..40.</summary>
        public float EvasionBonus;
        public bool BlocksSpells;
        /// <summary>Taunt (§14.1.1): while any hero carries this, enemies may only pick taunting heroes.</summary>
        public bool Taunts;
        /// <summary>Prone (GG-T2440, the stealthy kits' Prone): the bearer lies face down, hidden from its foes. No foe's
        /// ability picks it or catches it in an area, no pincer traps it (a line holding it is broken), and no enemy picks it
        /// as a target; it flanks and supports no pincer of its own while it lies there. It can still be shoved, pulled or
        /// swapped (moving it is not targeting it). Authored with <see cref="EndsOnAction"/>: it lifts as the bearer's next
        /// command starts.</summary>
        public bool Hides;
        /// <summary>Guard (GG-T533, the Warden's Stand Guard): while the bearer carries this, the next foe's blow or hostile
        /// ability that lands on it is taken by whoever applied the buff (<c>BuffInstance.SourceId</c>) instead, if that
        /// guardian is alive, free to move and within <c>BattleConfig.GuardReach</c> tiles. The buff is spent on that blow.</summary>
        public bool Intercepts;
        /// <summary>Linked (GG-T873, the Hexer's Curse Link): lands on two foes at once, each instance naming the other
        /// (<c>BuffInstance.LinkedTo</c>). While both still carry it, damage dealt to one echoes
        /// <c>BattleConfig.LinkEchoFraction</c> of itself to the other; the echo never echoes back.</summary>
        public bool Links;
        /// <summary>Damage the bearer deals is scaled by this (War Cry / Might pickup → Empowered).</summary>
        public float OutgoingDamageMultiplier = 1f;
        public string OnExpireApply;
        /// <summary>GG-T667: buffs this one removes from the bearer when it lands, so the newest wins (Burning and Frozen
        /// cancel each other). A plain removal: the cancelled buff's OnExpireApply chain doesn't run.</summary>
        public List<string> Cancels = new List<string>();
        /// <summary>GG-T3259 (Whetstone): a debuff that fouls the bearer's weapon (acid Corroded, GG-T3239). The Hone passive
        /// strips every such status from the attacker it supports. Debuffs only.</summary>
        public bool WeaponDebuff;
        /// <summary>GG-T3239: it never runs out by itself; only what answers it takes it off (a cleanse, a cure, a snuff).
        /// <see cref="Duration"/> is ignored.</summary>
        public bool Lasts;
        /// <summary>GG-T3239 (Corroded): it gets one stack worse as each of the bearer's own turns ends, up to
        /// <see cref="MaxStacks"/>. Needs <see cref="Lasts"/> and Stack stacking.</summary>
        public bool Festers;
        /// <summary>GG-T3296 (Flame Cloak): a foe that strikes the bearer up close loses this share of its own maximum Life
        /// (0.06 = 6%), and gains <see cref="ScorchBuff"/>. Above 0 makes the buff a cloak (<c>Battle.FlameCloak</c>).</summary>
        public float ScorchShare;
        public string ScorchBuff;
        /// <summary>GG-T3296: what puts the cloak out for good: damage of these types, these statuses landing on the bearer, and
        /// standing on these tile states when a foe's turn starts. An ability with <see cref="AbilityDef.Snuffs"/> does too.</summary>
        public List<DamageType> SnuffedByTypes = new List<DamageType>();
        public List<string> SnuffedByBuffs = new List<string>();
        public List<string> SnuffedByTiles = new List<string>();
        /// <summary>The status a snuffed bearer is left with (Wet).</summary>
        public string SnuffLeaves;
        /// <summary>GG-T3259 (honed): physical damage the bearer deals is raised by this fraction (0.15 = +15%), 0..1. On a
        /// debuff (GG-T3239, Corroded) it is negative, -1..0, and every stack adds.
        /// Read by Formulas.PhysicalDealtMultiplier on every physical blow (GG-T3265).</summary>
        public float PhysicalDamageDealtBonus;
        /// <summary>GG-T3259 (steadfast): buff ids this one shields the bearer from while it lasts (a warded status is not
        /// applied). Buffs only; validated now, read by the battle from the Steady Nerves task.</summary>
        public List<string> Wards = new List<string>();
        public BuffStacking Stacking = BuffStacking.Refresh;
        /// <summary>Cap for Stack buffs (0 = unlimited). Burning stacks to 3.</summary>
        public int MaxStacks;
        public string Letter;
        public string Color;
    }
}
