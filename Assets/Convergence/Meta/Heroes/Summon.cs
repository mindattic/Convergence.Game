using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    public static class Summon
    {
        /// <summary>A paywall hook (§25.18, GG-T232): <see cref="Paywall.Cost"/>, no longer rising per recruit.</summary>
        public static int Price(ContentDb c, SaveData s) => Paywall.Cost(PaywallKind.Summon, s);

        /// <summary>The Summon Circle's gold pool: every hero class whose <see cref="ClassDef.Acquire"/> is Summon (GG-T1416).</summary>
        public static List<string> Ids(ContentDb c) =>
            c.Classes.Values.Where(d => d.Team == Team.Hero && d.Acquire == Acquire.Summon).Select(d => d.Id).ToList();

        /// <summary>A hero the player may be offered for the party (GG-T3724): not cut, not a caravan keeper (the Alchemist
        /// sells, never fights) and not a switched-off system's hero (<see cref="Features.Offers"/>).</summary>
        public static bool IsPartyHero(ClassDef d) =>
            d != null && d.Team == Team.Hero && !d.IsCut && d.Acquire != Acquire.CampNpc && Features.Offers(d.Id);

        public static List<ClassDef> Pool(ContentDb c, SaveData s) =>
            c.Classes.Values.Where(d => IsPartyHero(d) && d.Acquire == Acquire.Summon && !Permadeath.IsLost(s, d.Id)).ToList();

        private static Result CanRecruit(ContentDb c, SaveData s, string classId)
        {
            var def = c.TryClass(classId);
            if (!IsPartyHero(def) || def.Acquire != Acquire.Summon) return Result.Fail(c.Ui("result/not-summonable"));
            if (Permadeath.IsLost(s, classId)) return Result.Fail(c.Ui("result/fell-in-battle-for-good"));
            if (s.Hero(classId) != null) return Result.Fail(c.Ui("result/already-in-your-roster"));
            if (Paywall.SummonUnderWay(c, s, out var busy)) return busy;
            if (Purse.CanPay(c, s, Price(c, s)) is var gold && !gold.Ok) return gold;
            return Result.Success();
        }

        /// <summary>The instant path (bots, tests): pays and the recruit arrives at once.</summary>
        public static Result Recruit(ContentDb c, SaveData s, string classId)
        {
            var ok = CanRecruit(c, s, classId);
            if (!ok.Ok) return ok;
            int price = Price(c, s);
            s.Gold -= price;
            BalanceLog.GoldSpent(c, s, price, "summon", classId);
            return Arrive(c, s, classId, "gold", gold: price);
        }

        /// <summary>The player's path: pays and starts the summoning job; <see cref="Paywall.Finish"/> brings the hero.</summary>
        public static Result BeginRecruit(ContentDb c, SaveData s, string classId, DateTime now, out PaywallJob job)
        {
            job = null;
            var ok = CanRecruit(c, s, classId);
            return ok.Ok ? Paywall.Start(c, s, PaywallKind.Summon, classId, now, out job) : ok;
        }

        /// <summary>A summoned hero arrives. GG-T3087: <paramref name="method"/> and the costs go on the balance <c>summon</c>.</summary>
        internal static Result Arrive(ContentDb c, SaveData s, string classId, string method = "gold", int gold = 0, int shards = 0,
            int tickets = 0, int waitSeconds = 0)
        {
            if (c.TryClass(classId) == null || s.Hero(classId) != null) return Result.Fail(c.Ui("result/the-summoning-fizzles"));
            s.Recruits++;
            Join(c, s, classId);
            BalanceLog.Summon(c, s, classId, method, gold, shards, tickets, waitSeconds);
            return Result.Success(c.Ui("variant/joins", ("name", c.Class(classId).Name)));
        }

        /// <summary>Adds a hero to the roster (and the party, if there's room) at the roster's average experience —
        /// shared by the Summon Circle and dialogue's RecruitHero effect (GG-T117). No-op if already owned. It arrives with
        /// the Trust of <paramref name="route"/>.</summary>
        public static HeroSave Join(ContentDb c, SaveData s, string classId, JoinRoute route = JoinRoute.Hire)
        {
            var existing = s.Hero(classId);
            if (existing != null) return existing;
            var h = Progression.NewHero(c, classId);
            int avg = s.Roster.Count == 0 ? 0 : (int)s.Roster.Average(x => x.TotalXp);
            h.TotalXp = avg; // recruits arrive at the roster's average experience
            Progression.TrainTo(c, h); // trained to the level they arrive at (GG-T388)
            Progression.Admit(s, h, route);
            return h;
        }

        /// <summary>Who a story JoinHero (GG-T118) brings into a save: <paramref name="preferred"/> if it's a hero the
        /// player doesn't have; else <paramref name="second"/> on the same terms (GG-T3724); else an unowned hero of <paramref name="role"/>; else one of a role the roster lacks
        /// (<see cref="StoryRoleOrder"/>); else anyone unowned — or null once every hero is owned. The fallbacks skip
        /// the Summon Circle's pool and the stages' guests so those stay worth having; deterministic (name order) so
        /// a beat's speaker and its joiner always agree. <paramref name="exclude"/> holds heroes already promised to
        /// earlier JoinHero effects of the same dialogue.</summary>
        public static string StoryPick(ContentDb c, SaveData s, string preferred, string role, ICollection<string> exclude = null, string second = null)
        {
            bool Free(ClassDef d) => IsPartyHero(d) && s.Hero(d.Id) == null && !Permadeath.IsLost(s, d.Id) && (exclude == null || !exclude.Contains(d.Id));
            if (preferred != null && Free(c.TryClass(preferred))) return preferred;
            if (second != null && Free(c.TryClass(second))) return second;
            var pool = c.Classes.Values.Where(d => Free(d) && d.Acquire != Acquire.Summon && d.Acquire != Acquire.Guest)
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();
            if (role != null && pool.FirstOrDefault(d => d.Role == role) is ClassDef byRole) return byRole.Id;
            var have = new HashSet<string>(s.Roster.Select(h => c.TryClass(h.ClassId)?.Role).Where(r => r != null));
            foreach (var r in StoryRoleOrder)
                if (!have.Contains(r) && pool.FirstOrDefault(d => d.Role == r) is ClassDef missing) return missing.Id;
            return pool.FirstOrDefault()?.Id;
        }

        /// <summary>The order a JoinHero with no usable class or role fills gaps in the roster.</summary>
        public static readonly string[] StoryRoleOrder = { "Healer", "Tank", "Mage", "Support", "Striker", "Ranged" };
    }
}
