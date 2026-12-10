using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Camp lessons that start on the Camp menu itself (GG-T539): a vendor who just joined the caravan (the join table in
    /// bible §25.0.1.1) gets a popup and a box on their row, so the player walks in, where the station's own lesson
    /// (<see cref="CampTipOverlay"/>) takes over; and the first piece of gear in the bag that fits an empty slot walks
    /// Heroes → Equip → the hero → the slot → the piece → equip, one boxed tap at a time.
    /// </summary>
    public static class CampCoach
    {
        private sealed class Station
        {
            public string Row, Id, Title, Text;
            public System.Func<SaveData, bool> Open;
        }

        private static readonly Station[] Stations =
        {
            new Station { Row = "camp-merchant", Id = "shop", Title = "The Merchant",
                Text = "The Merchant who found you at the vault trades from the caravan: potions, gear and bottles for the gold your battles win.",
                Open = s => CampUnlocks.NpcOpen(s, CampNpcs.Merchant) },
            new Station { Row = "camp-blacksmith", Id = "blacksmith", Title = "The Blacksmith joined",
                Text = "Worn gear shatters in battle. The smith mends it, and later forges weapons and armor from what foes drop.",
                Open = s => CampUnlocks.NpcOpen(s, CampNpcs.Blacksmith) },
            new Station { Row = "camp-alchemist", Id = "alchemist", Title = "The Alchemist joined",
                Text = "Potions brewed from battle drops cost far less than the Merchant's.",
                Open = s => CampUnlocks.NpcOpen(s, CampNpcs.Alchemist) },
            new Station { Row = "camp-enchantress", Id = "enchantress", Title = "The Enchantress joined",
                Text = "Runes bound into worn armor give its wearer a lasting passive.",
                Open = s => Features.Enchanter && CampUnlocks.NpcOpen(s, CampNpcs.Enchantress) },
            new Station { Row = "camp-summon-circle", Id = "summon", Title = "The Summon Circle is open",
                Text = "Draw to call a new hero to the caravan. The odds always show before you pay.",
                Open = CampUnlocks.SummonOpen },
        };

        /// <summary>The one poller per Camp build: a Refresh replaces it rather than stacking another.</summary>
        private static IVisualElementScheduledItem poller;

        public static void OnHub(GameScreen hub)
        {
            poller?.Pause();
            poller = null;
            var s = GameApp.I.Save;
            if (s == null || hub.Root == null) return;
            // Bots, test saves and demos skip the graduation; a skipper (lessons off) still sees its card.
            if (Coach.Suppressed || s.TestMode) { FinishHubIntro(s); return; }
            if (Coach.Off(s) && s.Onboarding?.Step != OnboardingStep.HubIntro) return;
            // After one layout pass (rows have their size) and once any lesson that brought the player here has ended.
            int tries = 0;
            IVisualElementScheduledItem item = null;
            poller = item = hub.Root.schedule.Execute(() =>
            {
                // Save & Quit nulls the save while Camp is still fading out (GG bughunt): stop, don't coach the Title.
                if (GameApp.I.Save != s || GameApp.I.Router.Current != hub) { item.Pause(); return; }
                // GG-T532: a joining hero's look is picked first; a Refresh under the graduation card waits for it.
                if (hub.Root.panel != null && (VariantPicker.Open || GameApp.I.Overlay.Q(GraduationCard) != null)) return;
                if (hub.Root.panel == null || ++tries > 30) { item.Pause(); return; }
                if (Coach.Active) return;
                item.Pause();
                if (s.Onboarding?.Step == OnboardingStep.HubIntro) Graduate(s);
                else Next(s);
            }).StartingIn(120).Every(100);
        }

        /// <summary>GG-T1394: the onboarding ends on Camp's first visit.</summary>
        private static void FinishHubIntro(SaveData s)
        {
            if (s.Onboarding?.Step != OnboardingStep.HubIntro) return;
            Onboarding.Finish(s);
            GameApp.I.Persist();
        }

        /// <summary>GG-T1401: the graduation card's automation name, and the Adventure lesson's id (its save flag is
        /// "lesson:hub-adventure").</summary>
        public const string GraduationCard = "graduation-card", AdventureLesson = "hub-adventure";

        /// <summary>GG-T1401: after the last drill (or a skip) Camp's first visit opens with the heroes telling the Commander
        /// they're ready; then the Adventure lesson boxes the Adventure row, and the onboarding is done when it ends. With
        /// lessons off there is no lesson, so the onboarding is done as the card shows.</summary>
        private static void Graduate(SaveData s)
        {
            bool lesson = !Coach.Off(s);
            if (!lesson) FinishHubIntro(s);
            string text = Drills.Skipped(s)
                ? "We know our work, Commander. The front line holds, the healer mends, and the rest of us hit hard. Say the word and we march."
                : "Drills done, Commander. The front line holds, the healer mends, and the rest of us hit hard. Say the word and we march.";
            Confirm.Notice("Camp", "Your heroes are ready", text, "Lead on", RowKind.Enter, () =>
            {
                if (GameApp.I.Save != s || !lesson) return;
                if (!AdventureNow(s)) FinishHubIntro(s);
            }, GraduationCard);
        }

        /// <summary>GG-T1401: the Adventure lesson; false when it can't show (seen already, or the row isn't on Camp).</summary>
        private static bool AdventureNow(SaveData s)
        {
            const string row = "camp-adventure";
            if (!Coach.Pending(s, AdventureLesson) || CampTipOverlay.Find(row) == null) return false;
            var c = GameApp.I.Content;
            string first = HubScreen.NextStage(c, s) is string id ? c.TryStage(id)?.Name : null;
            return Coach.Run(new CoachLesson
            {
                Id = AdventureLesson, Kicker = "Camp", Title = "Journey",
                Text = (first != null ? $"The campaign starts at {first}. " : "") +
                       "Journey, in the bar at the bottom, opens the road: its battles and towns in order, with spots to explore between them. Fight marches straight to the next battle.",
                Image = "Tutorial/" + AdventureLesson,
                Steps = TapSteps(s, row),
                Finished = _ => { if (GameApp.I.Save == s) FinishHubIntro(s); },
            });
        }

        /// <summary>GG-T2379: the woken-stone lesson's id (its save flag is "lesson:hub-stone") and the fight whose win wakes it.</summary>
        public const string StoneLesson = "hub-stone", WardFight = "prologue-ward";

        /// <summary>GG-T2379: Camp's first visit once the onboarding is done, after the ward win has woken the prologue waystone.</summary>
        public static bool StonePlan(SaveData s) =>
            s != null && Onboarding.IsDone(s) && s.ClearedDrills != null && s.ClearedDrills.Contains(WardFight)
            && WorldSaveAdapter.WokenCount(s.World) > 0;

        private static void Next(SaveData s)
        {
            if (Coach.Pending(s, StoneLesson) && StonePlan(s))
            {
                Coach.Run(new CoachLesson
                {
                    Id = StoneLesson, Kicker = "Camp", Title = "The stone wakes",
                    Text = "The ward is broken and the waystone wakes. Inside its circle the caravan is safe from danger. " +
                           "Every stone you wake eases the Somnolith, and it shrinks a little in the sky.",
                    Image = "Tutorial/" + StoneLesson,
                });
                return;
            }
            foreach (var st in Stations)
            {
                if (!st.Open(s) || CampTips.Pending(s, st.Id) == null || !Coach.Pending(s, "hub-" + st.Id)) continue;
                var row = st.Row;
                if (CampTipOverlay.Find(row) == null) continue;
                var steps = TapSteps(s, row);
                bool shop = st.Id == "shop";
                if (shop) steps.AddRange(PotionBuySteps(GameApp.I.Content, s));
                Coach.Run(new CoachLesson
                {
                    Id = "hub-" + st.Id, Kicker = "Camp", Title = st.Title, Text = st.Text, Image = "Tutorial/hub-" + st.Id,
                    Steps = steps,
                    // GG-T2372: the purchase is taught: the Buy list's own + / Buy tip would only repeat it.
                    Finished = !shop ? (System.Action<CoachEnd>)null : how =>
                    {
                        if (how != CoachEnd.Completed || GameApp.I.Save != s) return;
                        CampTips.MarkSeen(s, st.Id);
                        GameApp.I.Persist();
                    },
                });
                return;
            }
            // GG-T2372: a Healing Potion in the bag and on no party hero's bar: walk Heroes > Abilities > the hero > a slot > Items > the potion.
            if (Coach.Pending(s, PotionLesson) && PotionPlan(s) is (HeroSave holder, int barSlot) && CampTipOverlay.Find("camp-heroes") != null)
            {
                Coach.Run(PotionLessonFor(GameApp.I.Content, holder, barSlot));
                return;
            }
            // GG-T2351 (§25.0.4): once a Collector fight has worn the gear, the Blacksmith's repair lesson rings Repair all,
            // even before he joins the caravan after The Tithe Moors III.
            if (Coach.Pending(s, RepairLesson) && RepairPlan(GameApp.I.Content, s))
            {
                Coach.Run(RepairLessonFor(GameApp.I.Content, s));
                return;
            }
            if (Coach.Pending(s, "equip") && EquipPlan(GameApp.I.Content, s) is (HeroSave h, EquipmentSlot slot, ItemDef item))
            {
                Coach.Run(EquipLesson(GameApp.I.Content, s, h, slot, item));
                return;
            }
            // GG-T1045: the first time a party hero holds a skill point, walk Heroes > Abilities > the hero > Board.
            if (Coach.Pending(s, BoardLesson) && BoardPlan(s) is HeroSave earner && CampTipOverlay.Find("camp-heroes") != null)
            {
                Codex.Unlock(s, CodexKinds.Keyword, BoardKeyword);
                Coach.Run(BoardLessonFor(GameApp.I.Content, earner));
                return;
            }
            // GG-T926: once a stage is cleared and the Codex holds an unread entry, one lesson points at its row.
            if (Coach.Pending(s, CodexLesson) && s.ClearedStages != null && s.ClearedStages.Count > 0
                && Codex.UnreadCount(GameApp.I.Content, s) > 0 && CampTipOverlay.Find("camp-codex") != null)
                Coach.Run(new CoachLesson
                {
                    Id = CodexLesson, Kicker = "Camp", Title = "The Codex",
                    Text = "Places, people, foes and story beats you meet are written into the Codex. A New badge marks the entries you haven't read yet.",
                    Image = "Tutorial/" + CodexLesson,
                    Steps = TapSteps(s, "camp-codex"),
                });
        }

        /// <summary>GG-T2883: the road lesson's id (its save flag is "lesson:road").</summary>
        public const string RoadLesson = "road";

        /// <summary>The one poller per road build: a rebuild replaces it.</summary>
        private static IVisualElementScheduledItem roadPoller;

        /// <summary>GG-T2883: the first time a road shows once the onboarding is done, a one-time lesson boxes the next stop's
        /// bar (<see cref="Objectives.NextStop"/>) and, when the party stands where a Camp Kit can make camp, that spot and then
        /// its Make camp / Camp here button. Waits for an open sheet, a note or a walk to end, and for any other lesson.</summary>
        public static void OnRoad(RegionTravelScreen road)
        {
            roadPoller?.Pause();
            roadPoller = null;
            var s = GameApp.I.Save;
            if (s == null || road?.Root == null || Coach.Suppressed || Coach.Off(s) || Coach.Seen(s, RoadLesson)) return;
            int tries = 0;
            IVisualElementScheduledItem item = null;
            roadPoller = item = road.Root.schedule.Execute(() =>
            {
                if (GameApp.I.Save != s || GameApp.I.Router.Current != road || road.Root.panel == null || ++tries > 40) { item.Pause(); return; }
                if (Coach.Active || road.Walking || GameApp.I.Overlay.Q(Ui.ModalVeil) != null) return;
                item.Pause();
                if (!Onboarding.IsDone(s) || !Coach.Pending(s, RoadLesson)) return;
                Coach.Run(RoadLessonFor(road, s));
            }).StartingIn(150).Every(100);
        }

        /// <summary>An element on a road sheet (sheets live on the Overlay, outside the screens CampTipOverlay.Find reads).</summary>
        private static VisualElement InSheet(string name) =>
            GameApp.I.Overlay.Q(name) is VisualElement e && e.resolvedStyle.display != DisplayStyle.None && e.worldBound.height > 0 ? e : null;

        private static CoachLesson RoadLessonFor(RegionTravelScreen road, SaveData s)
        {
            var c = GameApp.I.Content;
            string rid = road.RegionId;
            var region = Progression.Region(c, rid);
            var model = RegionRoad.Build(c, s, rid);
            var st = RegionRoad.State(s, rid);
            bool OnRoad() => GameApp.I.Router.Current == road;
            var steps = new List<CoachStep>();

            var next = Objectives.NextStop(c, s);
            if (next?.RoadKey != null && string.Equals(next.RegionId, rid, System.StringComparison.OrdinalIgnoreCase))
            {
                string bar = "travel-major-" + next.RoadKey, key = next.RoadKey;
                steps.Add(new CoachStep
                {
                    Caption = $"Next stop: {next.Text}. Tap its bar any time to see what waits there and travel to it.",
                    Element = () => OnRoad() ? CampTipOverlay.Find(bar) : null,
                    Enter = () => road.ScrollToStop(key), Info = true,
                });
            }

            bool camp = false;
            if (region != null && CampKits.Count(s) > 0 && !string.IsNullOrEmpty(st.At))
            {
                string at = st.At;
                var m = model.Majors.FirstOrDefault(x => x != null && string.Equals(x.Key, at, System.StringComparison.OrdinalIgnoreCase));
                int index = m?.Entry == null ? -1 : region.Entries.IndexOf(m.Entry);
                var d = m == null ? model.Dot(at) : null;
                if (m != null && m.Kind == RoadNodeKind.Battle && m.Camp == null && index >= 0 && Progression.IsPassed(c, s, region, index))
                {
                    camp = true;
                    string bar = "travel-major-" + m.Key;
                    steps.Add(new CoachStep
                    {
                        Caption = "Your party stands here. Tap this battle.",
                        Element = () => OnRoad() ? CampTipOverlay.Find(bar) : null,
                        Enter = () => road.ScrollToStop(at), Done = () => road.BarSheetOpen,
                    });
                    steps.Add(new CoachStep
                    {
                        Caption = "Make camp spends a Camp Kit: the party rests to full, and a wipe brings you back here.",
                        Element = () => road.BarSheetOpen ? InSheet("travel-bar-camp") : null, Info = true,
                    });
                }
                else if (d != null && d.CanCamp && !d.HasCamp && !string.Equals(st.Camp ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(st.Checkpoint ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase))
                {
                    camp = true;
                    string dot = "travel-dot-" + d.Id;
                    steps.Add(new CoachStep
                    {
                        Caption = "Your party stands here. Tap this spot.",
                        Element = () => OnRoad() ? CampTipOverlay.Find(dot) : null,
                        Enter = () => road.ScrollToStop(at), Done = () => road.DotSheetOpen,
                    });
                    steps.Add(new CoachStep
                    {
                        Caption = "Camp here spends a Camp Kit: the party rests to full, and a wipe brings you back here.",
                        Element = () => road.DotSheetOpen ? InSheet("travel-dot-camp") : null, Info = true,
                    });
                }
            }

            return new CoachLesson
            {
                Id = RoadLesson, Kicker = "Journey", Title = "The road",
                Text = "The road runs top to bottom. The dark bars are its battles and towns; the dots between them are spots to explore. Tap any of them to see what's there and travel to it." +
                       (camp ? " You carry a Camp Kit: make camp where you stand to rest, and a wipe brings you back there." : ""),
                Image = "Tutorial/" + RoadLesson,
                Steps = steps,
            };
        }

        /// <summary>GG-T1616: the taps that reach a hub destination. A Craft or Journal member (GG-T1613) sits inside its
        /// group, so the coach rings the group tile first, then the member's tile on that group's page.</summary>
        private static List<CoachStep> TapSteps(SaveData s, string row)
        {
            var group = CampMenu.Build(GameApp.I.Content, s, GameApp.I.Settings).FirstOrDefault(d => HubScreen.TileName(d) == row)?.Group;
            if (group != CampGroup.Craft && group != CampGroup.Journal)
                return new List<CoachStep> { new CoachStep { Caption = $"Tap {NavLabel(row) ?? Label(row)}.", Element = () => CampTipOverlay.Find(row) } };
            string name = group == CampGroup.Craft ? "Craft" : "Journal", page = "camp-group-" + name.ToLowerInvariant();
            bool OnGroup() => GameApp.I.Router.Current is CampGroupScreen g && g.Id == page;
            return new List<CoachStep>
            {
                new CoachStep { Caption = $"Tap {name}.", Element = () => CampTipOverlay.Find("camp-" + name.ToLowerInvariant()), Done = OnGroup },
                new CoachStep { Caption = $"Tap {Label(row)}.", Element = () => OnGroup() ? CampTipOverlay.Find(row) : null },
            };
        }

        /// <summary>GG-T1045: the Skill Board lesson's id (its save flag is "lesson:hub-board") and its Codex keyword entry.</summary>
        public const string BoardLesson = "hub-board", BoardKeyword = "skill_board";

        /// <summary>GG-T1045: the first party hero with a skill point to spend, or null.</summary>
        public static HeroSave BoardPlan(SaveData s) =>
            s?.Party?.Select(s.Hero).FirstOrDefault(h => h != null && h.SkillPoints > 0);

        private static CoachLesson BoardLessonFor(ContentDb c, HeroSave h)
        {
            string hero = c.TryClass(h.ClassId)?.Name ?? h.ClassId;
            string id = h.ClassId;
            bool OnAbilities() => GameApp.I.Router.Current is HeroScreen hs && hs.Id == "abilities" || GameApp.I.Router.Current is SkillHexScreen;
            return new CoachLesson
            {
                Id = BoardLesson, Kicker = "Camp", Title = "Skill points",
                Text = $"The {hero} earned a skill point. Every level gives 1 SP, and every node in Talents costs 1. " +
                       "Buy nodes next to the ones the hero owns: passives add stats, ability nodes teach the ability. The Codex explains Talents and its six families.",
                Image = "Tutorial/" + BoardLesson,
                Steps = new List<CoachStep>
                {
                    new CoachStep { Caption = "Tap Heroes.", Element = () => CampTipOverlay.Find("camp-heroes"),
                        Done = () => GameApp.I.Router.Current is HeroScreen },
                    new CoachStep { Caption = "Tap Abilities.", Element = () => CampTipOverlay.Find("tab-abilities"), Done = OnAbilities },
                    new CoachStep { Caption = $"Tap the {hero}.", Element = () => CampTipOverlay.Find("hero-pick-" + id),
                        Done = () => GameApp.I.Router.Current is HeroScreen hs && hs.Id == "abilities" && hs.HeroId == id || GameApp.I.Router.Current is SkillHexScreen sx && sx.HeroId == id },
                    new CoachStep { Caption = "Tap Skill Hex.", Element = () => CampTipOverlay.Find("abilities-skillhex"),
                        Done = () => GameApp.I.Router.Current is SkillHexScreen },
                    new CoachStep { Caption = "Tap a node next to your trail to see its route and cost, then Buy route.",
                        Element = () => CampTipOverlay.Find("hex-board"), Info = true },
                },
            };
        }

        /// <summary>GG-T2351: the repair lesson's id (its save flag is "lesson:hub-repair") and the Collector fights that wear gear.</summary>
        public const string RepairLesson = "hub-repair";
        private static readonly string[] CollectorFights = { "prologue-bridge-a", "prologue-bridge-b" };

        /// <summary>GG-T2351: a Collector fight is behind the party, gear is mended here, and Repair all can mend a due piece.</summary>
        public static bool RepairPlan(ContentDb c, SaveData s) =>
            s?.ClearedDrills != null && CollectorFights.Any(s.ClearedDrills.Contains) && Repair.CanRepairHere(c, s)
            && Repair.DuePieces(c, s).Any(p => Repair.Cost(c, s, p) <= s.Gold);

        private static CoachLesson RepairLessonFor(ContentDb c, SaveData s)
        {
            bool joined = CampNpcs.Joined(s, CampNpcs.Blacksmith);
            bool OnRepair() => GameApp.I.Router.Current is BlacksmithScreen b && b.Id == "blacksmith";
            var steps = joined && CampTipOverlay.Find("camp-blacksmith") != null
                ? TapSteps(s, "camp-blacksmith")
                : new List<CoachStep>();
            if (steps.Count > 0)
                steps.Add(new CoachStep { Caption = "Tap Repair.", Element = () => CampTipOverlay.Find("vendor-" + BlacksmithPage.RepairRow), Done = OnRepair });
            steps.Add(new CoachStep
            {
                Caption = "Tap Repair all to mend every worn piece.",
                Element = () => OnRepair() ? CampTipOverlay.Find(BlacksmithScreen.RepairAllButton) : null,
                // Not joined yet: Edric comes to the party himself, so his Repair tab opens without a Camp row.
                Enter = steps.Count > 0 ? null : () => { if (!OnRepair()) GameApp.I.Router.Push(new BlacksmithScreen()); },
            });
            return new CoachLesson
            {
                Id = RepairLesson, Kicker = "Camp", Title = "Repair",
                Text = "The Collector's blows wore your gear down. Edric Vane, the smith who forged that plate, offers to mend it. Worn gear shatters in battle, so repair it while camped or at a settlement.",
                Image = "Tutorial/" + RepairLesson,
                Steps = steps,
                // The repair is taught: the Blacksmith's own Repair tip would only repeat it.
                Finished = how =>
                {
                    if (how != CoachEnd.Completed || GameApp.I.Save != s) return;
                    CampTips.MarkSeen(s, CampNpcs.Blacksmith);
                    GameApp.I.Persist();
                },
            };
        }

        /// <summary>GG-T2372: the potion the Merchant lesson buys, and the lesson that puts it on a hero's bar (its save flag is
        /// "lesson:hub-equip-potion").</summary>
        public const string PotionId = "healing_potion_basic", PotionLesson = "hub-equip-potion";

        /// <summary>GG-T2372: after the Merchant's row, his Buy row, then + on a Healing Potion, then Buy.</summary>
        private static List<CoachStep> PotionBuySteps(ContentDb c, SaveData s)
        {
            var potion = c.TryItem(PotionId);
            bool OnBuy() => GameApp.I.Router.Current is ShopScreen sh && sh.Id == "shop";
            int before = 0;
            return new List<CoachStep>
            {
                new CoachStep { Caption = "Tap Buy.", Element = () => GameApp.I.Router.Current is MerchantPage ? CampTipOverlay.Find("vendor-" + VendorMenu.Buy) : null,
                    Done = OnBuy },
                new CoachStep { Caption = "Tap + to put a Healing Potion in your cart.", Element = () => OnBuy() ? CampTipOverlay.Find("cart-plus-" + PotionId) : null,
                    Valid = () => potion != null && s.Gold >= potion.BaseCost && Shop.MaxBuy(s, potion) > 0 },
                new CoachStep { Caption = "Tap Buy.", Element = () => OnBuy() ? CampTipOverlay.Find("shop-commit") : null,
                    Enter = () => before = s.Count(PotionId), Done = () => s.Count(PotionId) > before },
            };
        }

        /// <summary>GG-T2372: the first party hero with an empty open bar slot, while a Healing Potion is in the bag and no party
        /// hero carries one on its bar; null otherwise.</summary>
        public static (HeroSave, int)? PotionPlan(SaveData s)
        {
            if (s?.Party == null || s.Count(PotionId) <= 0) return null;
            var heroes = s.Party.Select(s.Hero).Where(h => h != null).ToList();
            if (heroes.Any(h => h.Bar.Contains("item:" + PotionId))) return null;
            int open = System.Math.Min(Progression.UnlockedSlots(s), Progression.MaxBarSlots);
            foreach (var h in heroes)
                for (int i = 0; i < open && i < h.Bar.Count; i++)
                    if (h.Bar[i] == null) return (h, i);
            return null;
        }

        private static CoachLesson PotionLessonFor(ContentDb c, HeroSave h, int barSlot)
        {
            string hero = c.TryClass(h.ClassId)?.Name ?? h.ClassId;
            string id = h.ClassId;
            bool OnAbilities() => GameApp.I.Router.Current is HeroScreen hs && hs.Id == "abilities";
            bool OnHero() => OnAbilities() && GameApp.I.Router.Current is HeroScreen hs && hs.HeroId == id;
            return new CoachLesson
            {
                Id = PotionLesson, Kicker = "Camp", Title = "Battle items",
                Text = $"A potion in the bag can't be drunk in battle until it sits on a hero's battle bar. Put the Healing Potion on the {hero}'s bar.",
                Image = "Tutorial/" + PotionLesson,
                Steps = new List<CoachStep>
                {
                    new CoachStep { Caption = "Tap Heroes.", Element = () => CampTipOverlay.Find("camp-heroes"),
                        Done = () => GameApp.I.Router.Current is HeroScreen },
                    new CoachStep { Caption = "Tap Abilities.", Element = () => CampTipOverlay.Find("tab-abilities"), Done = OnAbilities },
                    new CoachStep { Caption = $"Tap the {hero}.", Element = () => CampTipOverlay.Find("hero-pick-" + id), Done = OnHero },
                    new CoachStep { Caption = $"Tap slot {barSlot + 1}.", Element = () => OnHero() ? CampTipOverlay.Find("bar-slot-" + barSlot) : null },
                    new CoachStep { Caption = "Tap Items.", Element = () => OnHero() ? CampTipOverlay.Find("tab-items") : null },
                    new CoachStep { Caption = "Tap the Healing Potion.", Element = () => OnHero() ? CampTipOverlay.Find("item-" + PotionId) : null,
                        Done = () => h.Bar.Contains("item:" + PotionId) },
                },
            };
        }

        /// <summary>GG-T926: the Codex lesson's id (its save flag is "lesson:hub-codex").</summary>
        public const string CodexLesson = "hub-codex";

        private static string Label(string row) =>
            row == "camp-summon-circle" ? "Summon Circle" : char.ToUpperInvariant(row[5]) + row.Substring(6);

        /// <summary>The label of the nav tab a destination's hidden marker sits over on the hub (Heroes, Summon, Shop), or null
        /// for a destination on a tile.</summary>
        private static string NavLabel(string row) =>
            CampTipOverlay.Find(row)?.parent is VisualElement tab && tab.ClassListContains("kit-navtab") && tab.Q<Label>(className: "kit-navtab-label") is Label l
                ? TextFit.SourceOf(l) : null;

        /// <summary>The first party hero with an empty slot that a piece in the bag fits (and that the hero may wear).</summary>
        public static (HeroSave, EquipmentSlot, ItemDef)? EquipPlan(ContentDb c, SaveData s)
        {
            var slots = new[] { EquipmentSlot.Weapon }.Concat(BattleEngine.ArmorSlots).Concat(Equipment.JewelrySlots).ToList();
            foreach (var h in s.Party.Select(s.Hero).Where(x => x != null))
                foreach (var slot in slots)
                {
                    if (Equipment.Equipped(h, slot) != null) continue;
                    var item = Equipment.Candidates(c, s, slot).FirstOrDefault(i => Equipment.ProficiencyGate(c, h, i) == null);
                    if (item != null) return (h, slot, item);
                }
            return null;
        }

        private static CoachLesson EquipLesson(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot, ItemDef item)
        {
            string hero = c.TryClass(h.ClassId)?.Name ?? h.ClassId;
            string slotName = ItemUi.SlotName(slot);
            string id = h.ClassId;
            bool OnEquip() => GameApp.I.Router.Current is HeroScreen hs && hs.Id == "equip";
            return new CoachLesson
            {
                Id = "equip", Kicker = "Camp", Title = "Equip gear",
                Text = $"Your {item.Name} fits the {hero}'s empty {slotName} slot. Gear in the bag does nothing until a hero wears it.",
                Image = "Tutorial/equip",
                Steps = new List<CoachStep>
                {
                    new CoachStep { Caption = "Tap Heroes.", Element = () => CampTipOverlay.Find("camp-heroes"),
                        Done = () => GameApp.I.Router.Current is HeroScreen },
                    new CoachStep { Caption = "Tap Equip.", Element = () => CampTipOverlay.Find("tab-equip"), Done = OnEquip },
                    new CoachStep { Caption = $"Tap the {hero}.", Element = () => CampTipOverlay.Find("hero-pick-" + id),
                        Done = () => OnEquip() && GameApp.I.Router.Current is HeroScreen hs && hs.HeroId == id },
                    new CoachStep { Caption = $"Tap the {slotName} slot.", Element = () => CampTipOverlay.Find("equip-slot-" + slot) },
                    new CoachStep { Caption = $"Tap the {item.Name} to compare it.", Element = () => CampTipOverlay.Find("equip-ok-" + item.Id) },
                    new CoachStep { Caption = "Tap it again to put it on.", Element = () => CampTipOverlay.Find("equip-ok-" + item.Id),
                        Done = () => Equipment.Equipped(h, slot) == item.Id },
                },
            };
        }
    }
}
