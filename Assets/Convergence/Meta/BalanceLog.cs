using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>GG-T3087: where the balance events of docs/BALANCE_DATA.md go. Pure C#: the App adapter (GG-T3088) forwards them
    /// to MindAttic.Telemetry, BalanceSim (GG-T3089) to its run session. <paramref name="fields"/> is the event's whole payload,
    /// the fields every event carries (BALANCE_DATA.md 3) included.</summary>
    public interface IBalanceLog
    {
        void Record(string name, IReadOnlyDictionary<string, object> fields);
    }

    /// <summary>The default sink: records nothing, so a release player and every test pay only a null check.</summary>
    public sealed class NullBalanceLog : IBalanceLog
    {
        public static readonly NullBalanceLog Instance = new NullBalanceLog();
        public void Record(string name, IReadOnlyDictionary<string, object> fields) { }
    }

    /// <summary>GG-T3087: the one place Meta writes balance events (docs/BALANCE_DATA.md 4), called from the single points
    /// where gold is credited and debited, XP is awarded, a stage resolves, and a purchase, craft or summon happens. Each
    /// helper builds the event's fields plus the ones on every event (n, playSeconds, region, chapter, gold, ng) and hands
    /// them to <see cref="Sink"/>. With the null sink nothing is built at all.</summary>
    public static class BalanceLog
    {
        public const int Schema = 1;

        static IBalanceLog sink = NullBalanceLog.Instance;

        /// <summary>Where events go; null puts the null sink back.</summary>
        public static IBalanceLog Sink
        {
            get => sink;
            set => sink = value ?? NullBalanceLog.Instance;
        }

        /// <summary>True when a real sink is set: callers may skip building anything costly otherwise.</summary>
        public static bool Enabled => !(sink is NullBalanceLog);

        /// <summary>The run-wide counter: the last event's <c>n</c> (BALANCE_DATA.md 3).</summary>
        public static int Count { get; private set; }

        /// <summary>A new play run starts (a save loaded or started, a sim run): <c>n</c> counts from 1 again.</summary>
        public static void BeginRun() => Count = 0;

        // ---- gold ledger ----

        /// <summary><c>gold.earned</c>: call after <paramref name="amount"/> is added to <see cref="SaveData.Gold"/>.
        /// <paramref name="where"/>: a stage id or a region id naming the region it happened in, when that isn't the save's
        /// last stage's.</summary>
        public static void GoldEarned(ContentDb c, SaveData s, int amount, string source, string reference = null, string where = null)
        {
            if (!Enabled || s == null || amount <= 0) return;
            Write("gold.earned", c, s, where, new Dictionary<string, object>
            {
                ["amount"] = amount, ["source"] = source, ["ref"] = reference, ["lifetime"] = s.LifetimeCoins,
            });
        }

        /// <summary><c>gold.spent</c>: call after <paramref name="amount"/> is taken from <see cref="SaveData.Gold"/>.</summary>
        public static void GoldSpent(ContentDb c, SaveData s, int amount, string sinkId, string reference = null, string where = null)
        {
            if (!Enabled || s == null || amount <= 0) return;
            Write("gold.spent", c, s, where, new Dictionary<string, object>
            {
                ["amount"] = amount, ["sink"] = sinkId, ["ref"] = reference,
            });
        }

        // ---- XP ----

        /// <summary>Grants XP through <see cref="Progression.GrantXp"/> and writes <c>xp.earned</c> (and <c>level.up</c> when the
        /// level rose). <paramref name="baseXp"/> is the reward before catch-up and domestication; <paramref name="xp"/> what is
        /// granted after catch-up.</summary>
        public static (int before, int after) GrantXp(ContentDb c, SaveData s, HeroSave h, int baseXp, int xp, string source, string stageId)
        {
            int totalBefore = h.TotalXp;
            var (before, after) = Progression.GrantXp(h, xp);
            if (after > before) Progression.LearnRoster(c, h); // GG-T3520: roster actives unlock by level
            if (!Enabled || s == null) return (before, after);
            Write("xp.earned", c, s, stageId, new Dictionary<string, object>
            {
                ["hero"] = h.ClassId, ["amount"] = h.TotalXp - totalBefore, ["base"] = baseXp, ["source"] = source, ["ref"] = stageId,
                ["levelBefore"] = before, ["levelAfter"] = after, ["totalXp"] = h.TotalXp,
            });
            if (after > before)
                Write("level.up", c, s, stageId, new Dictionary<string, object>
                {
                    ["hero"] = h.ClassId, ["from"] = before, ["to"] = after,
                    ["source"] = source, ["ref"] = stageId, ["partyLevel"] = PartyLevel(s),
                });
            return (before, after);
        }

        // ---- activity ----

        /// <summary><c>stage.result</c>, from <see cref="BattleFactory.Commit"/> once the report is built. GG-T3472: a wipe's
        /// <c>wipe</c> event carries <see cref="BattleReport.SteppedBack"/>.</summary>
        public static void StageResult(ContentDb c, SaveData s, BattleState battle, BattleReport rep, int attempt, int[] partyLevels)
        {
            if (!Enabled || s == null || battle?.Stage == null || rep == null) return;
            string stage = battle.Stage.Id;
            string outcome = rep.Victory ? "win" : rep.Withdrawn ? "withdrawn" : rep.Escaped ? "escape" : rep.Retreated ? "retreat" : "wipe";
            WriteStageResult(c, s, battle, outcome, attempt, rep.FirstClear, rep.Difficulty, partyLevels,
                rep.TrueWounded?.Count ?? 0, rep.Gold, rep.XpEach, new Dictionary<string, int>(rep.Items), rep.WellRestedLeft >= 0, rep.ComboBonus);
            if (outcome == "wipe")
                Write("wipe", c, s, stage, new Dictionary<string, object>
                {
                    ["stage"] = stage, ["attempt"] = attempt, ["wave"] = battle.Wave, ["partyTurns"] = battle.Results.PartyTurns,
                    ["partyLevels"] = partyLevels, ["foeLevel"] = BattleFactory.TopFoeLevelOf(battle),
                    ["xpKept"] = rep.XpEach * partyLevels.Length, ["goldForgone"] = battle.Results.Coins,
                    ["steppedBack"] = rep.SteppedBack, ["trueWounds"] = rep.TrueWounded?.Count ?? 0,
                });
        }

        /// <summary>GG-T3472: <c>stage.result</c> with outcome <c>stalled</c>, for a battle the endless stall guard ended
        /// (<c>BattleScreen.EndStalled</c>): nothing is committed or paid, but the try counts.</summary>
        public static void StageStalled(ContentDb c, SaveData s, BattleState battle)
        {
            if (!Enabled || s == null || battle?.Stage == null) return;
            int attempt = BattleFactory.CountAttempt(s, battle.Stage.Id);
            WriteStageResult(c, s, battle, "stalled", attempt, false, battle.Difficulty, PartyLevels(s), 0, 0, 0,
                new Dictionary<string, int>(), s.WellRested > 0);
        }

        static void WriteStageResult(ContentDb c, SaveData s, BattleState battle, string outcome, int attempt, bool firstClear,
            int difficulty, int[] partyLevels, int trueWounds, int gold, int xpEach, Dictionary<string, int> items, bool wellRested, ComboBonus combo = null)
        {
            string stage = battle.Stage.Id;
            Write("stage.result", c, s, stage, new Dictionary<string, object>
            {
                ["stage"] = stage, ["kind"] = StageKind(c, battle), ["outcome"] = outcome, ["attempt"] = attempt,
                ["firstClear"] = firstClear, ["difficulty"] = difficulty,
                ["partyTurns"] = battle.Results.PartyTurns, ["rounds"] = battle.Results.Rounds, ["seconds"] = null,
                ["partyLevels"] = partyLevels, ["foeLevel"] = BattleFactory.TopFoeLevelOf(battle),
                ["heroesDown"] = battle.Units.Count(u => u.IsHero && !u.IsGuest && !u.IsVisitor && !u.Alive),
                ["trueWounds"] = trueWounds, ["goldPaid"] = gold, ["xpEach"] = xpEach,
                ["items"] = items, ["wellRested"] = wellRested,
                ["comboXpPct"] = combo?.XpPercent ?? 0, ["comboGoldPct"] = combo?.GoldPercent ?? 0,
                ["comboXp"] = combo?.Xp ?? 0, ["comboGold"] = combo?.Gold ?? 0,
            });
        }

        /// <summary><c>shop.purchase</c>: one bought cart. <paramref name="lines"/> are (item, n, price each).</summary>
        public static void ShopPurchase(ContentDb c, SaveData s, string vendor, IEnumerable<(string item, int n, int price)> lines, int total)
        {
            if (!Enabled || s == null) return;
            bool gear = false;
            var rows = new List<Dictionary<string, object>>();
            foreach (var (item, n, price) in lines)
            {
                var def = c?.TryItem(item);
                if (def != null && def.Slot != EquipmentSlot.None) gear = true;
                rows.Add(new Dictionary<string, object> { ["item"] = item, ["n"] = n, ["price"] = price, ["tier"] = def != null ? VendorTiers.ShopTier(def) : 0 });
            }
            Write("shop.purchase", c, s, null, new Dictionary<string, object>
            {
                ["vendor"] = vendor, ["lines"] = rows, ["total"] = total, ["gear"] = gear,
            });
        }

        /// <summary><c>craft</c>: one finished craft, forge, brew or enchant.</summary>
        public static void Craft(ContentDb c, SaveData s, string station, string recipe, string result, int count, int tier,
            IReadOnlyDictionary<string, int> inputs, int gold, int shards = 0, bool potency = false, bool lucky = false, bool masterwork = false)
        {
            if (!Enabled || s == null) return;
            Write("craft", c, s, null, new Dictionary<string, object>
            {
                ["station"] = station, ["recipe"] = recipe, ["result"] = result, ["count"] = count, ["tier"] = tier,
                ["inputs"] = inputs != null ? new Dictionary<string, int>(inputs.ToDictionary(kv => kv.Key, kv => kv.Value)) : new Dictionary<string, int>(),
                ["gold"] = gold, ["shards"] = shards, ["potency"] = potency, ["lucky"] = lucky, ["masterwork"] = masterwork,
            });
        }

        /// <summary><c>summon</c>: one hero joined the roster.</summary>
        public static void Summon(ContentDb c, SaveData s, string hero, string method, int gold = 0, int shards = 0, int tickets = 0, int waitSeconds = 0)
        {
            if (!Enabled || s == null) return;
            var h = s.Hero(hero);
            Write("summon", c, s, null, new Dictionary<string, object>
            {
                ["hero"] = hero, ["method"] = method, ["level"] = h != null ? Progression.Level(h) : 0,
                ["gold"] = gold, ["shards"] = shards, ["tickets"] = tickets, ["waitSeconds"] = waitSeconds,
                ["roster"] = s.Roster.Count, ["inParty"] = s.Party.Exists(id => IdMatch.Same(id, hero)),
            });
        }

        /// <summary>GG-T3472: <c>camp.rest</c>, one rest (BALANCE_DATA.md 4), from <see cref="Checkpoints.Rest(ContentDb, SaveData, string, EntryDef, out string)"/>
        /// and <see cref="Checkpoints.MakeCampOnDot"/>. <paramref name="where"/> is <c>camp</c> or <c>settlement</c>.</summary>
        public static void CampRest(ContentDb c, SaveData s, string regionId, string where, string entry, bool campMade, int hpHealed,
            int trueWoundsHealed, bool wellRested, int relocked, bool ate)
        {
            if (!Enabled || s == null) return;
            Write("camp.rest", c, s, regionId, new Dictionary<string, object>
            {
                ["where"] = where, ["entry"] = entry, ["campMade"] = campMade, ["kitsLeft"] = CampKits.Count(s),
                ["hpHealed"] = hpHealed, ["trueWoundsHealed"] = trueWoundsHealed, ["wellRested"] = wellRested,
                ["relocked"] = relocked, ["ate"] = ate,
            });
        }

        /// <summary>GG-T3396: <c>profile.apply</c>, one loadout profile put on, from <see cref="LoadoutProfiles.Apply"/>.</summary>
        public static void ProfileApply(ContentDb c, SaveData s, string hero, ProfileKind kind, string by, IReadOnlyCollection<ProfileSkip> skipped)
        {
            if (!Enabled || s == null) return;
            Write("profile.apply", c, s, null, new Dictionary<string, object>
            {
                ["hero"] = hero, ["kind"] = kind.ToString(), ["by"] = by, ["skipped"] = skipped.Count,
                ["reasons"] = skipped.GroupBy(k => k.Reason.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            });
        }

        /// <summary>HP the party is missing now (what a full heal restores), for <c>camp.rest</c>'s <c>hpHealed</c>.</summary>
        public static int PartyMissingHp(ContentDb c, SaveData s)
        {
            if (!Enabled || s?.Party == null) return 0;
            int sum = 0;
            foreach (var id in s.Party)
                if (s.Hero(id) is HeroSave h) sum += Inn.MissingHp(c, s, h);
            return sum;
        }

        // ---- shared ----

        /// <summary>The party's own heroes' levels (for <c>partyLevels</c>).</summary>
        public static int[] PartyLevels(SaveData s) =>
            s?.Party == null ? Array.Empty<int>() : s.Party.Select(s.Hero).Where(h => h != null).Select(Progression.Level).ToArray();

        static double PartyLevel(SaveData s)
        {
            var levels = PartyLevels(s);
            return levels.Length == 0 ? 0 : Math.Round(levels.Average(), 1);
        }

        /// <summary>BALANCE_DATA.md <c>stage.result.kind</c>. GG-T3472: a fight carrying a hunted bounty's marked target
        /// (<see cref="BattleState.Bounties"/>) is <c>bounty</c>.</summary>
        static string StageKind(ContentDb c, BattleState battle)
        {
            var stage = battle.Stage;
            if (Drills.IsDrill(stage)) return "drill";
            if (Crucible.IsStage(stage.Id)) return "crucible";
            if (LibraryBattles.IsStage(stage.Id)) return "library";
            if (stage.Id.StartsWith(EncounterGenerator.IdPrefix, StringComparison.Ordinal)) return "endless";
            if (battle.Bounties != null && battle.Bounties.Count > 0) return "bounty";
            return c != null && c.CampaignStages().Exists(x => IdMatch.Same(x.Id, stage.Id)) ? "campaign" : "road";
        }

        static string RegionOf(ContentDb c, string where)
        {
            if (c == null || where == null) return null;
            if (c.ThemeOf(where) is ThemeDef t) return t.Id;
            return c.Campaign?.Themes?.Find(x => x != null && IdMatch.Same(x.Id, where))?.Id;
        }

        static void Write(string name, ContentDb c, SaveData s, string where, Dictionary<string, object> fields)
        {
            fields["n"] = ++Count;
            fields["playSeconds"] = s.PlaySeconds;
            fields["region"] = RegionOf(c, where ?? s.LastStage);
            fields["chapter"] = s.ChapterId;
            fields["gold"] = s.Gold;
            fields["ng"] = s.NewGamePlus;
            try { sink.Record(name, fields); }
            catch (Exception) { /* a broken sink never breaks the game */ }
        }
    }
}
