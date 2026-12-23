using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Training (GG-T180, §25.0.9): onboarding step 7, the last of the chain. Once the first armor enchant is bound, the
    // Abilities screen opens with a guided prompt that trains one new skill (free) and slots it on the bar.
    // GG-T3520: the lesson is one of the hero's own roster actives learned ahead of its level (Progression.ActiveUnlockLevels).
    // GG-T3634: the Skill Hex is cut, so the lesson is taught straight from the roster with no board route.
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Training
    {
        /// <summary>Save flag set by the guided first skill; the onboarding chain is complete once it is set.</summary>
        public const string FirstSkillFlag = "onboard:first-skill";
        /// <summary>The Abilities screen's camp tip while this step is ahead (its plain "abilities" tip otherwise).</summary>
        public const string TipStation = "abilities-learn";
        /// <summary>GG-T2373: the prologue's Learn step teaches this skill to this hero (docs/STORY_SLICE.md beat 17:45).</summary>
        public const string LearnHero = "barbarian", LearnSkill = "sunder";

        /// <summary>The guided first skill: which hero learns which skill, and whether the bar has room for it.</summary>
        public sealed class Plan
        {
            public HeroSave Hero;
            public AbilityDef Skill;
            public int Slot;
        }

        /// <summary>The first skill is behind this save: trained, or a bot's or New Game+ save.</summary>
        public static bool FirstDone(SaveData s) => s == null || s.TestMode || s.NewGamePlus > 0 || s.Flags.Contains(FirstSkillFlag);

        /// <summary>Step 7 is the current onboarding step: the first armor enchant is done (§25.0.8) and the first skill isn't.
        /// With the Enchanter on (<see cref="Features.Enchanter"/>, back on in GG-T2457) step 7 waits for the first enchant
        /// (first armor, then first enchant, then first skill: §25.0.8/§25.0.9); switched off (as GG-T436 shipped it), the
        /// enchant step is skipped and step 7 follows the first armor (step 5), so the chain never stalls on a station the
        /// player can't open.
        /// GG-T2373: the prologue's Learn step (<see cref="OnboardingStep.Learn"/>) is step 7 too, for Sunder on the Barbarian.</summary>
        public static bool Step(SaveData s) => !FirstDone(s) && (Prologue(s) ||
            (Features.Enchanter ? s.Flags.Contains(ArmorEnchanting.FirstEnchantFlag) : Forging.ArmorDone(s)));

        private static bool Prologue(SaveData s) => s.Onboarding?.Step == OnboardingStep.Learn;

        /// <summary>The bar slot a newly trained skill goes into: the first empty unlocked slot, else the last one
        /// holding an ability, so a carried item never leaves the bar unasked (GG-T3724); all items → the last unlocked slot.</summary>
        public static int SlotFor(SaveData s, HeroSave h)
        {
            int unlocked = Math.Min(Progression.UnlockedSlots(s), Progression.MaxBarSlots);
            if (h == null || unlocked <= 0) return -1;
            while (h.Bar.Count < Progression.MaxBarSlots) h.Bar.Add(null);
            for (int i = 0; i < unlocked; i++) if (h.Bar[i] == null) return i;
            for (int i = unlocked - 1; i >= 0; i--) if (!h.Bar[i].StartsWith("item:", StringComparison.Ordinal)) return i;
            return unlocked - 1;
        }

        /// <summary>The guided first skill, or null outside step 7: for the party lead first (then the party, then the
        /// reserve), the first roster active it doesn't know yet, skills before spells (GG-T3520, GG-T3634).</summary>
        public static Plan First(ContentDb c, SaveData s)
        {
            if (c == null || !Step(s)) return null;
            if (Prologue(s)) return ProloguePlan(c, s);
            foreach (var h in s.PartyFirst())
            {
                if (h.Domesticated) continue;
                var skill = Progression.RosterActives(c, c.TryClass(h.ClassId)).Select(c.TryAbility)
                    .Where(a => a != null && !h.Known.Contains(a.Id))
                    .OrderBy(a => a.Kind == AbilityKind.Skill ? 0 : 1).FirstOrDefault();
                if (skill != null) return new Plan { Hero = h, Skill = skill, Slot = SlotFor(s, h) };
            }
            return null;
        }

        /// <summary>GG-T2373: the Learn step's plan, <see cref="LearnSkill"/> for <see cref="LearnHero"/>, or null when the
        /// hero is missing or already knows it.</summary>
        private static Plan ProloguePlan(ContentDb c, SaveData s)
        {
            var h = s.Hero(LearnHero);
            var skill = c.TryAbility(LearnSkill);
            if (h == null || skill == null || h.Known.Contains(LearnSkill)) return null;
            return new Plan { Hero = h, Skill = skill, Slot = SlotFor(s, h) };
        }

        /// <summary>Trains the guided first skill free: learns it, slots it via <see cref="SlotFor"/>, sets
        /// <see cref="FirstSkillFlag"/>.</summary>
        public static Result Teach(ContentDb c, SaveData s)
        {
            var plan = First(c, s);
            if (plan == null) return Result.Fail(c.Ui("result/nothing-to-train"));
            var h = plan.Hero;
            if (!h.Known.Contains(plan.Skill.Id)) h.Known.Add(plan.Skill.Id);
            Codex.Unlock(s, CodexKinds.Ability, plan.Skill.Id);
            int slot = SlotFor(s, h);
            if (slot >= 0) Abilities.Assign(c, s, h, slot, plan.Skill.Id);
            s.Flags.Add(FirstSkillFlag);
            string hero = HeroNames.Short(c, s, h.ClassId);
            return Result.Success(slot >= 0 ? c.Ui("result/hero-learned-slot", ("hero", hero), ("name", plan.Skill.Name), ("n", slot + 1)) : c.Ui("result/hero-learned", ("hero", hero), ("name", plan.Skill.Name)));
        }
    }
}
