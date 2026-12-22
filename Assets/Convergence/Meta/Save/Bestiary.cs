using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>What the save knows about one enemy class (§25.11). How much the Bestiary and the battle inspect
    /// reveal is <see cref="BestiaryKnowledge.Tier"/>, earned by <see cref="Defeated"/>.</summary>
    public sealed class BestiaryEntry
    {
        public bool Seen;
        /// <summary>Retired with the Scan ability (GG-T290). Never set any more; an older save that scanned this enemy
        /// keeps at least the stats tier through <see cref="BestiaryKnowledge.Tier"/>.</summary>
        public bool Scanned;
        public int Defeated;
    }

    /// <summary>The Bestiary's knowledge tiers (§25.11, GG-T290): the more of an enemy the party defeats, the more it
    /// learns. Seen gives its name and description; the first defeat of its kind reveals its elemental weaknesses and
    /// resistances (GG-T3497: the lesson a player needs first, e.g. amphibians are weak to Lightning); then Speed, then
    /// HP and every base stat, and last its abilities and how it picks targets. Tiers are computed from
    /// <see cref="BestiaryEntry.Defeated"/>, never stored, so an older save that already felled a kind knows its
    /// weaknesses on load (it learned them at 6 defeats before GG-T3497).</summary>
    public static class BestiaryKnowledge
    {
        public const int None = 0, Description = 1, Elements = 2, Speed = 3, Stats = 4, Abilities = 5;
        public const int DefeatsForElements = 1, DefeatsForSpeed = 2, DefeatsForStats = 3, DefeatsForAbilities = 10;

        /// <summary>The highest tier <paramref name="e"/> has reached. A pre-GG-T290 Scanned entry counts as at least Stats.</summary>
        public static int Tier(BestiaryEntry e)
        {
            if (e == null) return None;
            int d = Math.Max(0, e.Defeated);
            int t = d >= DefeatsForAbilities ? Abilities : d >= DefeatsForStats ? Stats : d >= DefeatsForSpeed ? Speed
                : d >= DefeatsForElements ? Elements : e.Seen ? Description : None;
            if (e.Scanned && t < Stats) t = Stats;
            return t;
        }

        public static int Tier(SaveData s, string classId) =>
            s?.Bestiary != null && classId != null && s.Bestiary.TryGetValue(classId, out var e) ? Tier(e) : None;

        /// <summary>GG-T3506: the tier counting this battle's kills as well. The save's Bestiary is credited only when the
        /// battle commits (<c>BattleFactory</c> adds <c>BattleResults.Kills</c> to <see cref="BestiaryEntry.Defeated"/>), so a
        /// first kill made mid-battle reads through <paramref name="pendingKills"/> until then; the save is never written
        /// here, so nothing is counted twice.</summary>
        public static int Tier(SaveData s, string classId, IReadOnlyDictionary<string, int> pendingKills)
        {
            if (classId == null) return None;
            BestiaryEntry saved = null;
            if (s?.Bestiary != null) s.Bestiary.TryGetValue(classId, out saved);
            int pending = pendingKills != null && pendingKills.TryGetValue(classId, out var n) ? Math.Max(0, n) : 0;
            if (pending == 0) return Tier(saved);
            return Tier(new BestiaryEntry
            {
                Seen = true,
                Scanned = saved?.Scanned ?? false,
                Defeated = Math.Max(0, saved?.Defeated ?? 0) + pending,
            });
        }

        public static bool Knows(BestiaryEntry e, int tier) => Tier(e) >= tier;
        public static bool Knows(SaveData s, string classId, int tier) => Tier(s, classId) >= tier;

        /// <summary>GG-T3497: whether the party has learned this kind's elemental weaknesses and resistances (one defeat of
        /// it). Info mode (GG-T3506) and the inspect cards gate the element chips on this.</summary>
        public static bool KnowsWeaknesses(BestiaryEntry e) => Knows(e, Elements);
        public static bool KnowsWeaknesses(SaveData s, string classId) => Knows(s, classId, Elements);

        /// <summary>As <see cref="KnowsWeaknesses(SaveData, string)"/>, but a class that always shows its resistances
        /// (<see cref="ClassDef.RevealResistances"/>) counts as known before any defeat.</summary>
        public static bool KnowsWeaknesses(SaveData s, ClassDef d) =>
            d != null && (d.RevealResistances || KnowsWeaknesses(s, d.Id));

        /// <summary>GG-T3506: as <see cref="KnowsWeaknesses(SaveData, ClassDef)"/>, also counting the running battle's kills
        /// (<c>BattleResults.Kills</c>), so the first kill of a kind reveals its weaknesses at once, not at the battle's end.</summary>
        public static bool KnowsWeaknesses(SaveData s, ClassDef d, IReadOnlyDictionary<string, int> pendingKills) =>
            d != null && (d.RevealResistances || Tier(s, d.Id, pendingKills) >= Elements);

        /// <summary>The defeat count that unlocks <paramref name="tier"/> (0 for Description and below).</summary>
        public static int DefeatsFor(int tier) =>
            tier >= Abilities ? DefeatsForAbilities : tier == Stats ? DefeatsForStats : tier == Speed ? DefeatsForSpeed : tier == Elements ? DefeatsForElements : 0;

        /// <summary>The next tier still to learn, or -1 when everything is known.</summary>
        public static int NextTier(BestiaryEntry e)
        {
            int t = Tier(e);
            return t >= Abilities ? -1 : Math.Max(Elements, t + 1);
        }

        /// <summary>Defeats still needed for the next tier (0 when everything is known).</summary>
        public static int DefeatsToNext(BestiaryEntry e)
        {
            int next = NextTier(e);
            return next < 0 ? 0 : Math.Max(0, DefeatsFor(next) - Math.Max(0, e?.Defeated ?? 0));
        }

        /// <summary>What a tier reveals, as the Bestiary's "Defeat N more to learn …" phrase.</summary>
        public static string Label(ContentDb c, int tier) => c.Ui(tier switch
        {
            Speed => "bestiary/learn/speed",
            Stats => "bestiary/learn/stats",
            Elements => "bestiary/learn/elements",
            Abilities => "bestiary/learn/abilities",
            _ => "bestiary/learn/about",
        });

        /// <summary>Its elemental weaknesses and resistances from the class's multipliers, e.g. "Immune to Poison ·
        /// weak to Fire (×1.5)", "Immune to all but Lightning" for an element-locked foe (§3.3.1, GG-T2071), or "No elemental
        /// weakness or resistance".</summary>
        public static string ElementLine(ContentDb c, ClassDef d)
        {
            var parts = ElementParts(c, d);
            if (parts.Count == 0) return c.Ui("bestiary/element/none");
            var s = string.Join(" · ", parts.ConvertAll(p => p.Text));
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary><see cref="ElementLine"/>'s parts, each with the element it names (lower case, e.g. "weak to Fire
        /// (×1.5)"), for a row of element chips (GG-T2052). Empty when the class has no weakness or resistance.</summary>
        public static List<(DamageType Type, string Text)> ElementParts(ContentDb c, ClassDef d)
        {
            var parts = new List<(DamageType, string)>();
            var open = new List<DamageType>();
            foreach (DamageType t in Enum.GetValues(typeof(DamageType)))
                if (d?.Resistances == null || !d.Resistances.TryGetValue(t, out var m) || m > 0f) open.Add(t);
            bool locked = open.Count == 1;
            if (locked) parts.Add((open[0], c.Ui("bestiary/element/only", ("element", open[0]))));
            if (d?.Resistances != null)
                foreach (var kv in d.Resistances)
                {
                    if (Math.Abs(kv.Value - 1f) < 0.001f || (locked && kv.Value <= 0f)) continue;
                    string mult = kv.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                    parts.Add((kv.Key, kv.Value <= 0f ? c.Ui("bestiary/element/immune", ("element", kv.Key))
                        : c.Ui(kv.Value > 1f ? "bestiary/element/weak" : "bestiary/element/resists", ("element", kv.Key), ("x", mult))));
                }
            return parts;
        }

        /// <summary>GG-T3745: the elements <paramref name="d"/> takes extra damage from, or the one element that can hurt it at all.</summary>
        public static List<DamageType> Weaknesses(ClassDef d)
        {
            var weak = new List<DamageType>();
            if (d?.Resistances == null) return weak;
            var open = new List<DamageType>();
            foreach (DamageType t in Enum.GetValues(typeof(DamageType)))
            {
                float m = d.Resistances.TryGetValue(t, out var x) ? x : 1f;
                if (m > 0f) open.Add(t);
                if (m > 1f) weak.Add(t);
            }
            return weak.Count == 0 && open.Count == 1 ? open : weak;
        }

        /// <summary>GG-T3735: a foe's card (<see cref="ClassDef.Card"/>: what it does and what beats it), told as soon as the foe is
        /// met. A sentence naming an element the foe is weak or resistant to waits for <paramref name="weaknesses"/>
        /// (<see cref="KnowsWeaknesses(SaveData, ClassDef)"/>), so the first kill still teaches it. A status in [brackets] is no
        /// element. Empty when nothing may be said yet.</summary>
        public static string CardText(ClassDef d, bool weaknesses)
        {
            if (string.IsNullOrEmpty(d?.Card) || weaknesses || d.Resistances == null) return d?.Card ?? "";
            var hidden = d.Resistances.Where(r => Math.Abs(r.Value - 1f) >= 0.001f).Select(r => new Regex(@"(?<!\[)\b" + r.Key + @"\b")).ToList();
            return string.Join(" ", Regex.Split(d.Card, @"(?<=[.!?])\s+").Where(line => !hidden.Exists(e => e.IsMatch(line))));
        }

        /// <summary>"Defeat 2 more to learn its HP and stats", or null when everything is known.</summary>
        public static string Hint(ContentDb c, BestiaryEntry e)
        {
            int next = NextTier(e);
            if (next < 0) return null;
            return c.Ui("bestiary/hint", ("n", DefeatsToNext(e)), ("what", Label(c, next)));
        }
    }

    /// <summary>GG-T1975: the Bestiary's regions, read from content: each campaign theme, in campaign order, holds the enemy
    /// classes its stages spawn and its road battles field (the battle library's battles of that region), each foe in the first
    /// region that fields it. Foes no region fields (summons, hatchlings, Crucible-only) close the list under a null theme.</summary>
    public static class BestiaryRegions
    {
        public static List<(ThemeDef Theme, List<ClassDef> Foes)> Group(ContentDb c)
        {
            var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<(ThemeDef, List<ClassDef>)>();
            void Take(string id, List<ClassDef> into)
            {
                if (c.TryClass(id) is ClassDef d && d.Team == Team.Enemy && placed.Add(d.Id)) into.Add(d);
            }
            foreach (var t in c.Campaign.Themes)
            {
                var foes = new List<ClassDef>();
                foreach (var st in t.Stages.Select(c.TryStage).Where(x => x != null))
                    foreach (var sp in st.Waves.SelectMany(w => w.Enemies)) Take(sp.Class, foes);
                foreach (var b in c.Battles.Where(b => b?.Stage != null && IdMatch.Same(b.Region, t.Id)))
                    foreach (var sp in b.Stage.Waves.SelectMany(w => w.Enemies)) Take(sp.Class, foes);
                if (foes.Count > 0) list.Add((t, foes.OrderBy(f => f.Name).ToList()));
            }
            var rest = c.Classes.Values.Where(d => d.Team == Team.Enemy && !placed.Contains(d.Id)).OrderBy(d => d.Name).ToList();
            if (rest.Count > 0) list.Add((null, rest));
            return list;
        }

        /// <summary>Records a cleared stage's foes as a played clear would: each seen, and defeated once per spawn (a
        /// generated mid-game save, so its Bestiary is not empty).</summary>
        public static void RecordStage(SaveData s, StageDef stage)
        {
            foreach (var sp in stage.Waves.SelectMany(w => w.Enemies))
            {
                if (string.IsNullOrEmpty(sp.Class)) continue;
                if (!s.Bestiary.TryGetValue(sp.Class, out var e)) { e = new BestiaryEntry(); s.Bestiary[sp.Class] = e; }
                e.Seen = true;
                e.Defeated++;
            }
        }
    }
}
