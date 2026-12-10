using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// Wanderers (§25.11.2, GG-T342; amends the GG-T236 random rescues). Owner, 2026-11-07: "you will sometimes meet a hero
    /// while fighting a monster and they will fight the monsters separately but you are able to complete pincer moves with
    /// them so you fill a trust gauge by pincering, or healing them at the end of the stage and the loot you and the team
    /// member you choose has a conversation with them, if they can come to an understanding they join, if not they go back
    /// into the pool of possible recruits" — and "the point is to gain their trust, tell them what they want to hear, and
    /// then you have a follower — another party member."
    ///
    /// <para>The roll: a campaign battle the player launches may hold one wanderer — a random hero the player doesn't own —
    /// seeded by <see cref="SeedFor"/> from the save's creation time, the stage id and the battle seed. Every campaign stage
    /// rolls, the region stage entries included (<see cref="ContentDb.CampaignStages"/> derives from
    /// <see cref="ThemeDef.Entries"/>), and so does every replay of a cleared stage: the battle seed is
    /// Environment.TickCount at each launch, so each replay is a fresh roll, while one launch (same seed, same stage)
    /// always rolls the same. Only the player's own launches roll (BattleScreen calls <see cref="Apply"/>); the bots'
    /// balance runs, the dotnet soaks, Test Mode and the Crucible never do.</para>
    ///
    /// <para>Joining (GG-T2712, retires the GG-T387 talk): no conversation. A wanderer still standing at a victory with its
    /// trust gauge full (Trust &gt;= TrustNeeded) joins the caravan there and then (<see cref="Settle"/>); below full they
    /// go back to the pool, nothing recorded.</para>
    /// </summary>
    public static class Wanderers
    {
        public const float Chance = 0.25f;

        // ── the roll ────────────────────────────────────────────────────────────────

        /// <summary>Adds the rolled wanderer (if any) to <paramref name="setup"/>.</summary>
        public static void Apply(ContentDb c, SaveData s, BattleSetup setup)
        {
            if (setup?.Stage == null) return;
            setup.Wanderer = Roll(c, s, setup.Stage, setup.Seed);
        }

        public static WandererSpec Roll(ContentDb c, SaveData s, StageDef stage, int battleSeed)
        {
            if (c == null || s == null || stage == null || s.TestMode || stage.IsTest || Crucible.IsStage(stage.Id)) return null;
            if (!c.CampaignStages().Any(x => x.Id == stage.Id) || stage.Waves.Count == 0) return null;
            // A stage still holding an authored guest or recruitable the player hasn't won keeps that meeting to itself; once
            // they've joined, a hunt there (GG-T388) can meet a wanderer like anywhere else.
            if (stage.Waves.Any(w => (w.Guests?.Any(g => s.Hero(g.Class) == null) ?? false) || (w.Recruitables?.Any(r => s.Hero(r.Class) == null) ?? false))) return null;
            var rng = new Random(SeedFor(s, stage.Id, battleSeed));
            if (rng.NextDouble() >= Chance) return null;
            var pool = Local(c, Pool(c, s), stage.Id);
            if (pool.Count == 0) return null;
            // Early in the stage, so there's a real fight to earn their trust in.
            return new WandererSpec { Class = pool[rng.Next(pool.Count)], Wave = rng.Next(Math.Min(2, stage.Waves.Count)) };
        }

        /// <summary>Every hero a wanderer may be — and the Summon Circle's Diamond draw (GG-T343) picks from: unowned, not
        /// lost, and <see cref="ClassDef.Acquire"/> Wanderer or Starter (a custom party can leave a starter unowned) — every
        /// other way in (the gold pool, guests, recruitables, story, mercenaries, the Camp NPC) keeps its own heroes (GG-T1416).
        /// Id order, so a seed always names the same hero. A wanderer who parts ways stays in it: owning the hero is the only
        /// thing that takes them out.</summary>
        public static List<string> Pool(ContentDb c, SaveData s)
        {
            return c.Classes.Values
                .Where(d => d.Team == Team.Hero && (d.Acquire == Acquire.Wanderer || d.Acquire == Acquire.Starter)
                    && !d.IsCut && s.Hero(d.Id) == null && !Permadeath.IsLost(s, d.Id))
                .Select(d => d.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        /// <summary>GG-T387 (owner: "random Hero NPCs from that area"): the heroes of <paramref name="pool"/> whose faction
        /// roams the stage's region (<see cref="FactionDef.Regions"/>), while any are left to meet; else the whole pool, so a
        /// region whose own people have all joined still meets strangers from the road.</summary>
        public static List<string> Local(ContentDb c, List<string> pool, string stageId)
        {
            var theme = c.ThemeOf(stageId)?.Id;
            if (theme == null) return pool;
            var local = pool.Where(id => c.FactionOf(id)?.Regions?.Exists(r => string.Equals(r, theme, StringComparison.OrdinalIgnoreCase)) ?? false).ToList();
            return local.Count > 0 ? local : pool;
        }

        public static int SeedFor(SaveData s, string stageId, int battleSeed)
        {
            unchecked
            {
                long t = s.CreatedUtc.Ticks;
                int h = (int)(t ^ (t >> 32));
                foreach (char ch in stageId) h = h * 31 + ch;
                return h * 7919 + battleSeed;
            }
        }

        // ── after the battle ────────────────────────────────────────────────────────

        /// <summary>What became of the battle's wanderer, onto <paramref name="rep"/> (BattleFactory.Commit): its trust
        /// (<see cref="BattleReport.WandererTrust"/> of <see cref="BattleReport.WandererTrustNeeded"/>) and, standing at a
        /// victory with full trust, unowned, it joins the roster exactly like a freed guest — at its battle level and wounds,
        /// with the Rapport seed, no talk (<see cref="BattleReport.WandererJoined"/>). Anything less (fallen, a defeat, trust
        /// short of full) sends them back to the road: nothing recorded, still in the <see cref="Pool"/>.</summary>
        public static void Settle(ContentDb c, SaveData s, BattleState battle, BattleReport rep)
        {
            if (battle?.Wanderer == null || rep == null) return;
            rep.Wanderer = battle.Wanderer;
            var u = battle.Units.FirstOrDefault(x => x.Wanderer && x.Def.Id == battle.Wanderer);
            if (u == null) return;
            rep.WandererTrust = u.Trust;
            rep.WandererTrustNeeded = u.TrustNeeded;
            if (battle.Phase != BattlePhase.Victory || !u.Alive || !u.IsHero || s.Hero(u.Def.Id) != null) return;
            if (u.Trust < u.TrustNeeded) return;
            BattleFactory.JoinRoster(c, s, u.Def.Id, u.Level, u.Hp, u.MaxHp, JoinRoute.Rapport);
            rep.WandererJoined = true;
        }

        /// <summary>The conversation written for <paramref name="classId"/>: one for that hero, else their faction's, else the
        /// generic one (the talk content GG-T387 wrote; joining no longer runs it, GG-T2712).</summary>
        public static DialogueDef Scene(ContentDb c, string classId)
        {
            var all = c.DialogueOrder.Where(d => d.Trigger?.Kind == DialogueTriggerKind.Wanderer).ToList();
            var faction = c.FactionOf(classId)?.Id;
            return all.FirstOrDefault(d => string.Equals(d.Trigger.Id, classId, StringComparison.OrdinalIgnoreCase))
                ?? (faction == null ? null : all.FirstOrDefault(d => string.Equals(d.Trigger.Id, faction, StringComparison.OrdinalIgnoreCase)))
                ?? all.FirstOrDefault(d => d.Trigger.Id == null);
        }

        /// <summary>The index of the reply that wins the point in each of <paramref name="def"/>'s exchanges, in order.</summary>
        public static List<int> RightAnswers(DialogueDef def) =>
            def == null ? new List<int>() : def.Nodes.Where(n => n != null && n.Choices.Count > 0).Select(n => n.Choices.FindIndex(ch => ch != null && ch.Wit > 0)).ToList();
    }
}
