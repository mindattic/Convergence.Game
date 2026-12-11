using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Results: victory/defeat/retreat, gold, loot, unlocks (bible §22). Level-ups are shown
    /// first, by LevelUpScreen — route through <see cref="RouteFrom"/> rather than constructing this directly.</summary>
    public sealed class PostBattleScreen : GameScreen
    {
        private readonly BattleReport report;
        private readonly string stageId;
        private readonly List<Coroutine> reveals = new List<Coroutine>();
        public PostBattleScreen(BattleReport report, string stageId) { this.report = report; this.stageId = stageId; }
        public override string Id => "postbattle";
        /// <summary>GG-T458: campaign.json MomentMusic.victory (a Crucible run's results too) or .defeat.</summary>
        public override string Music => music ??= report.Victory || report.Crucible || report.Withdrawn
            ? App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.Victory) ?? "heroic-age-00"
            : App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.Defeat) ?? "heartbreaking-00";
        private string music;

        public override void OnHidden()
        {
            foreach (var co in reveals) if (co != null) App.StopCoroutine(co);
            reveals.Clear();
        }

        /// <summary>What the exit button (To Camp, or Continue) does (set by Build): Android Back does the same, so it never pops back past the
        /// results to the stage list and skips StoryBeats.AfterResults (the ending crawl, the credits, chapter crawls).</summary>
        private System.Action onContinue;
        private bool continued;

        public override bool OnBack()
        {
            if (report.Practice) return true;
            if (!continued && onContinue != null) { continued = true; onContinue(); }
            return false;
        }

        /// <summary>Tame offers already answered on this results screen (class id → the settled line), so a re-mount (a
        /// resize, back from a wanderer's talk) shows the answer, not Accept/Decline again.</summary>
        private readonly Dictionary<string, (string msg, bool good)> tameSettled = new Dictionary<string, (string, bool)>();

        /// <summary>The fought stage's theme and name, read from the report (GG-T127): a generated stage may already be
        /// pruned from the ContentDb while its results still show; fall back to a live lookup for older reports.</summary>
        public static string ThemeOf(ContentDb c, BattleReport report, string stageId) => report.StageTheme ?? c.TryStage(stageId)?.Theme;
        public static string NameOf(ContentDb c, BattleReport report, string stageId) => report.StageName ?? c.TryStage(stageId)?.Name ?? "";

        /// <summary>Battle-end routing: a level-up fanfare first if anyone leveled, else straight to loot.</summary>
        public static void RouteFrom(BattleReport report, string stageId) =>
            App.Router.Replace(report.LevelUps.Count > 0 ? (GameScreen)new LevelUpScreen(report, stageId) : new PostBattleScreen(report, stageId));

        protected override void Build(VisualElement root)
        {
            var c = App.Content;
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, ThemeOf(c, report, stageId), 3);
            bg.style.unityBackgroundImageTintColor = Palette.Backdrop.Results;
            var col = Ui.El("fill col", root);
            Fit.Columnize(col, Space.S32); // the results sit in the centred content column (GG-T398)

            bool drill = Drills.IsDrill(c.TryStage(stageId));
            if (report.Crucible || drill || report.Withdrawn) Ui.El("", col).style.height = Fit.H(5.5f);
            if (report.Crucible) { BuildCrucible(root, col, c); return; }
            if (drill) { BuildDrill(col, c); return; }
            if (report.Withdrawn) { BuildWithdrawn(root, col, c); return; }
            BuildBattle(root, col, c);
        }

        /// <summary>GG-T1969 (UX review §2.3): a battle's results, top to bottom: a big centred VICTORY (or DEFEAT) with its
        /// cue, the stage, one summary row (gold, XP, best combo), on the road a "Carried to next battle" box (party HP and
        /// the mana carried, in points), then one scrolling list (unlocks and offers, the loot grid, a Teach card per Tome,
        /// the rest), and the footer in the thumb zone: To Camp on the left, the one primary (Next battle, Retry) on the right.</summary>
        private void BuildBattle(VisualElement root, VisualElement col, ContentDb c)
        {
            Ui.El("", col).style.height = Space.S48;
            var title = Headline(report.Victory ? "VICTORY" : report.Retreated ? "RETREATED" : report.Escaped ? "ESCAPED" : "DEFEAT",
                report.Victory ? Palette.Gold : Palette.Bad, "results-title", col);
            Subhead(NameOf(c, report, stageId), col);
            reveals.Add(App.StartCoroutine(TitleCue(title, report.Victory)));

            bool onRoad = report.Victory && TravelRules.OnTheRoad(App.Save);
            bool comboTile = report.BestComboRank != Convergence.Core.Battle.ComboRank.None;
            if (report.Victory || report.Retreated) SummaryRow(col, comboTile);
            if (onRoad) CarriedBox(c, col);

            var list = Ui.ListPanel(col, null, "results-list");
            if (report.Victory)
            {
                if (!onRoad && report.MedicHealed > 0) // GG-T2058: the wagon patches after every win, not just on the road
                    Ui.MenuRow("Medic Wagon", $"+{report.MedicHealed} HP", null, list).WithKindIcon(RowKind.Station).name = "results-medic";
                // GG-T514: milestones, unlocks and decisions (a joining hero, a tame or wanderer offer) lead the list, so a
                // player tapping on past the results still sees them; the loot grid and its Teach card follow.
                if (report.CampaignComplete) Ui.MenuRow("Campaign complete", "New Game+ unlocked at camp", null, list).WithKindIcon(RowKind.NewGamePlus).Q<Label>("label").AddToClassList("gold");
                if (report.Milestone != null) // GG-T301: a theme's first full clear
                    Ui.MenuRow($"{report.Milestone} cleared", "Milestone: " + (c.TryItem(report.MilestoneItem)?.Name ?? report.MilestoneItem), null, list).WithKindIcon(RowKind.Item, Art.ItemIcon(report.MilestoneItem)).name = "results-milestone";
                if (report.UnlockedStage != null) Ui.MenuRow("New stage unlocked", report.UnlockedStage, null, list).WithKindIcon(RowKind.Stage).Q<Label>("value").AddToClassList("gold");
                if (report.UnlockedRegion != null) // GG-T2984: the boss fell, the next region opens
                {
                    var opened = Ui.MenuRow("New region open", report.UnlockedRegion, null, list).WithKindIcon(RowKind.Stage);
                    opened.name = "result-region-open";
                    opened.Q<Label>("value").AddToClassList("gold");
                    Ui.TapTip(opened, new GlossaryEntry { Id = "region-open", Term = "New region", Text = "You beat this region's boss: the next region's road is open. Walk on from the end of this one." });
                }
                if (report.CampKitsEarned > 0) // GG-T2740 (§34.3): a milestone, the region's free kit or a replay drop
                    Ui.MenuRow(report.CampKitsEarned == 1 ? "Camp Kit found" : $"{report.CampKitsEarned} Camp Kits found", $"{CampKits.Count(App.Save)} of {CampKits.Cap} held", null, list)
                        .WithKindIcon(RowKind.Station, Art.UiIcon("hub-inn")).name = "results-camp-kit";
                if (report.NewSlots > 0) Ui.MenuRow("Ability slot unlocked", $"+{report.NewSlots}", null, list).WithKindIcon(RowKind.Ability).Q<Label>("label").AddToClassList("good");
                foreach (var g in report.GuestsJoined)
                    Ui.MenuRow($"{c.Class(g).Name} joins the caravan", "New hero", null, list).WithKindIcon(RowKind.Hero, g).Q<Label>("label").AddToClassList("good");
                // GG-T537: a vendor whose story beat is this clear arrives at Camp (its join scene plays on the way there).
                foreach (var arrival in CampUnlocks.Arrivals(c, App.Save, stageId))
                {
                    var ar = Ui.MenuRow(arrival, "At Camp", null, list);
                    ar.name = "results-arrival";
                    ar.KindIcon(RowKind.Npc);
                    ar.Q<Label>("label").AddToClassList("good");
                }
                foreach (var offer in report.TameOffers) TameOfferBlock(offer, c, list); // GG-T303
                if (report.WandererJoined) WandererRow(report, c, list, true); // GG-T342, GG-T2712
                RevealItems(report.Items, c, list, true);
                if (report.AutoSold > 0) Ui.MenuRow("Stack full, extras sold", SoldCount(report.AutoSold), null, list).KindIcon(RowKind.Shop);
                // GG-T623, GG-T676, GG-T1927: the mana left in the pool settles into Dust; the row says how much came from there.
                if (report.DustEarned > 0)
                    Ui.MenuRow(DustEconomy.DustName, report.OrbDust > 0
                        ? $"+{report.DustEarned:N0} ({report.OrbDust:N0} from unspent mana)"
                        : $"+{report.DustEarned:N0}", null, list).WithKindIcon(RowKind.Item, Art.ItemIcon(DustEconomy.DustId)).name = "results-dust";
                TicketsRow(list);
                // GG-T1811: what a milestone or a Halcyon find paid in place of the retired Mana Orb.
                if (report.OrbRewards.Count > 0)
                {
                    var orbRow = Ui.MenuRow("Bonus", string.Join(" · ", report.OrbRewards), null, list);
                    orbRow.name = "results-orbs";
                    orbRow.KindIcon(RowKind.Item);
                    orbRow.Q<Label>("label")?.AddToClassList("gold");
                }
                NextAbilityRows(c, list);
                // Higher difficulty, greater rewards (GG-T309): name the dial the gold, XP and drops above were scaled by.
                if (report.Difficulty > Convergence.Core.Battle.DifficultyTable.Neutral)
                    Ui.MenuRow($"Difficulty {report.Difficulty}", "rewards " + Convergence.Core.Battle.DifficultyTable.RewardLabel(report.Difficulty), null, list).WithKindIcon(RowKind.Settings).name = "results-difficulty";
                if (comboTile) TurnsRow(list);
                ComboRows(c, list, !comboTile);
                BondRows(c, list);
                if (Features.Bounties && report.BountyProgress != null) Ui.MenuRow("Bounty", report.BountyProgress, null, list).KindIcon(RowKind.Bounty);
                foreach (var note in report.QuestProgress) Ui.MenuRow("Quest", note, null, list).KindIcon(RowKind.Quest);
            }
            else
            {
                var t = Ui.Para(report.Retreated ? "You fall back with part of your spoils, safer than risking the whole party. The stage is yours to retry." :
                    report.Escaped ? "Your party slips away in the smoke. Wounds remain, and there are no rewards." :
                    "Your party falls back to camp and recovers. You lose the gold and loot, but every hero keeps the experience they earned. The stage is yours to retry.", list);
                t.style.whiteSpace = WhiteSpace.Normal;
                if (report.Retreated) RevealItems(report.Items, c, list, false);
                if (!report.Retreated && !report.Escaped && report.XpEach > 0)
                    Ui.MenuRow("Hard-won experience", $"+{report.XpEach} each", null, list).WithKindIcon(RowKind.Hero, Art.UiIcon("cur-xp")).name = "defeat-xp";
                NextAbilityRows(c, list);
                if (report.Retreated && comboTile) TurnsRow(list);
                if (!report.Retreated) TurnsRow(list);
                ComboRows(c, list, !(report.Retreated && comboTile));
            }

            // GG-T2865 (GG-T2858): each clutch play paid this battle, one row each, whatever the outcome; tap names the move.
            foreach (var (cpHero, play) in report.ClutchPlays)
            {
                if (c.TryClass(cpHero) == null) continue;
                string gid = Convergence.Core.Battle.ClutchPlays.GlossaryId(play);
                string term = c.TryTerm(gid)?.Term;
                string move = string.IsNullOrEmpty(term) ? play.ToString() : term.StartsWith("Clutch Play: ", System.StringComparison.Ordinal) ? term.Substring(13) : term;
                var cr = Ui.MenuRow($"{c.Class(cpHero).Name}: Clutch play", $"{move} · +{Convergence.Core.Rules.Formulas.ClutchPlaySkillPoints} SP", null, list).WithKindIcon(RowKind.Hero, cpHero);
                cr.name = "results-clutch-play";
                cr.Q<Label>("label")?.AddToClassList("gold");
                Ui.TapTip(cr, gid, acts: false);
            }
            // GG-T2859 (GG-T2829 c): a replayed clear's rare skill find, beside the clutch plays; tap explains skill points.
            if (report.SkillFindEach > 0)
            {
                var sf = Ui.MenuRow("Skill find", $"+{report.SkillFindEach} SP each", null, list).WithKindIcon(RowKind.Hero);
                sf.name = "results-skill-find";
                sf.Q<Label>("label")?.AddToClassList("gold");
                Ui.TapTip(sf, "skill-points", acts: false);
            }
            // GG-T2748 (§34.7): each hero who took a true wound this battle, and what it cost; the row explains itself on tap.
            foreach (var w in report.TrueWounded)
            {
                var wh = App.Save.Hero(w);
                if (wh == null || c.TryClass(w) == null) continue;
                var wr = Ui.MenuRow($"{c.Class(w).Name} took a true wound", $"max HP {TrueWoundUi.Badge(wh.TrueWounds)} · a settlement heals it", null, list).WithKindIcon(RowKind.Hero, w);
                wr.name = "results-true-wound";
                wr.Q<Label>("label").AddToClassList("bad");
                TrueWoundUi.Tip(wr, c, wh, Progression.Preview(c, wh).MaxHp);
            }
            // A guest down at the end isn't lost (GG-T114): they'll be met on this stage again.
            foreach (var g in report.GuestsFell)
                Ui.MenuRow($"{c.Class(g).Name} fell in battle", "Will return", null, list).WithKindIcon(RowKind.Hero, g).Q<Label>("label").AddToClassList("dim");
            // A wanderer who fell, saw a defeat or didn't trust the party fully goes back to the road: still out there to be
            // met again (GG-T342, GG-T2712).
            if (report.Wanderer != null && !report.WandererJoined && App.Save.Hero(report.Wanderer) == null && c.TryClass(report.Wanderer) != null)
                WandererRow(report, c, list, false);
            foreach (var g in report.GuestsLost) // permadeath only (a future Ironman mode), never in the normal game
                Ui.MenuRow($"{c.Class(g).Name} fell in battle", "Gone for good", null, list).WithKindIcon(RowKind.Hero, g).Q<Label>("label").AddToClassList("bad");

            bool ending = Story.EndingDue(c, App.Save, report.Victory, stageId); // GG-T2933: the storyline's End
            if (ending) Ui.Para("The road ahead is quiet, for now. Continue to see how the story closes.", list, "gold").style.whiteSpace = WhiteSpace.Normal;
            // GG-T1786 (travel, §28): To Camp on the road sets up camp (the mana carried is let go), then goes to Camp; Next
            // battle stays on the road. GG-T513: one primary, on the right; To Camp steps back to a plain button beside it.
            // Every exit to camp reads "To Camp" (COPY_STYLE §4); only the ending's exit, which plays the closing, reads
            // Continue. Automation names: "continue" (the exit), "next", "retry".
            // GG-T2610: Continue lands on the region list (scrolled past the stage won, else at it); Next entry fights the
            // region's next stage (its beats play on the way in), else the campaign's next.
            // GG-T2732: when the entry right after the stage is an open beat (talk, crawl), Next entry plays it directly and
            // its end lands on the region list scrolled past it; else it fights the next stage as above.
            if (report.HuntMeat >= 0) { HuntFooter(c, col, list); return; } // GG-T2986
            var nextBeat = !ending && report.Victory ? RegionScreen.NextBeat(c, App.Save, stageId) : null;
            string nextId = !ending && report.Victory && nextBeat == null ? RegionScreen.NextStageEntry(c, App.Save, stageId) ?? NextBattle(c, stageId) : null;
            var home = RegionTravelScreen.After(c, stageId, report); // GG-T2843: the road, at the stage's bar; GG-T2821: a road fight settles and returns to its dot
            bool toCamp = onRoad && !ending;
            bool canRetry = !report.Victory && c.TryStage(stageId) != null; // a pruned generated stage can't be retried
            onContinue = () =>
            {
                if (toCamp) { TravelRules.MakeCamp(App.Save); App.Persist(); }
                StoryBeats.AfterResults(report.Victory, stageId, home);
            };
            bool exitPrimary = nextId == null && nextBeat == null && !canRetry;
            if (!report.Victory && !report.Retreated && !report.Escaped && report.LastHits.Count > 0) LastHitsBlock(c, col);
            var footer = Ui.Footer(col, "results-footer");
            var cont = FooterButton(ending || home != null ? "Continue" : "To Camp", ending || home != null ? RowKind.Enter : RowKind.Station, () => { if (continued) return; continued = true; onContinue(); }, exitPrimary, footer);
            cont.name = "continue";
            if (nextId != null) FooterButton("Next entry", RowKind.Enter, () => StageLauncher.Launch(nextId, true), true, footer).name = "next";
            else if (nextBeat != null)
                FooterButton("Next entry", RowKind.Enter, () =>
                {
                    if (continued) return;
                    continued = true;
                    if (toCamp) { TravelRules.MakeCamp(App.Save); App.Persist(); } // the beat ends on the region list over Camp, as Continue does
                    nextBeat();
                }, true, footer).name = "next";
            // GG-T749: named "retry" (tools/playthrough_sim.py looks for that name).
            if (canRetry) FooterButton("Retry", RowKind.NewGamePlus, () => StageLauncher.Launch(stageId, true), true, footer).name = "retry";
            // GG-T2626: a won region stage can be fought again at once for its drops (a replay, GG-T2625); never primary.
            bool canReplay = report.Victory && !ending && !report.Escaped && home != null && c.TryStage(stageId) != null;
            if (canReplay) FooterButton("Replay", RowKind.NewGamePlus, () => { if (continued) return; continued = true; StageLauncher.Launch(stageId, true); }, false, footer).name = "replay";

            Ui.El("", col).style.height = Kit.Gap;
            if (TestMode.Active) root.schedule.Execute(() => TestMode.AfterBattle(report, stageId)).ExecuteLater(1500);
            else if (DemoMode.Active) root.schedule.Execute(() => DemoMode.AfterBattle(report, stageId)).ExecuteLater(1500);
        }

        /// <summary>How many of the blows that ended a lost battle the results list (GG-T1956).</summary>
        internal const int DefeatHitsShown = 3;

        /// <summary>GG-T1956 (UX review §6, item 15): on a defeat, the last blows your heroes took, oldest first, just above
        /// Retry: who hit whom with what, the damage, and "Down" on a blow that knocked a hero out.</summary>
        private void LastHitsBlock(ContentDb c, VisualElement col)
        {
            var w = Ui.Panel(col, null, false, "results-last-hits");
            Ui.Margin(w, top: Space.S16);
            Ui.Section("What ended the battle", w);
            int i = 0;
            foreach (var hit in report.LastHits)
            {
                string target = c.TryClass(hit.TargetClass)?.Name ?? "Your hero";
                string with = c.TryAbility(hit.AbilityId)?.Name;
                string label = hit.BuffId != null ? $"{c.TryBuff(hit.BuffId)?.Name ?? "A status"} hit {target}"
                    : hit.Trap ? $"A trap hit {target}"
                    : hit.AttackerClass == null ? (with != null ? $"{with} hit {target}" : $"{target} took a blow")
                    : $"{c.TryClass(hit.AttackerClass)?.Name ?? "A foe"} hit {target}" + (with != null ? $" with {with}" : "");
                var row = Ui.MenuRow(label, $"{Ui.Count(hit.Amount)} HP" + (hit.Knockout ? " · Down" : ""), null, w);
                row.name = "results-last-hit-" + i++;
                if (hit.AttackerClass != null) row.KindIcon(RowKind.Hero, hit.AttackerClass);
                else if (hit.BuffId != null) row.KindIcon(RowKind.Status, hit.BuffId);
                else row.KindIcon(RowKind.Status, Art.UiIcon("stat-hp"));
                if (hit.Knockout) row.Q<Label>("value")?.AddToClassList("bad");
            }
        }

        /// <summary>The big centred title (VICTORY, DEFEAT, CRUCIBLE, FALL BACK): the display face at the celebration size.</summary>
        private static Label Headline(string text, Color color, string name, VisualElement col)
        {
            var title = Ui.Display(text, col, "shadow");
            title.name = name;
            title.style.fontSize = TypeScale.Celebration;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.color = color;
            return title;
        }

        /// <summary>The line under the title (the stage, the drill count, the waves): a heading, centred, in body text
        /// colour unless <paramref name="tone"/> says otherwise (dim read 4.4:1 over the brighter backdrops).</summary>
        private static Label Subhead(string text, VisualElement col, string tone = null)
        {
            var l = Ui.Heading(text, col, "shadow " + (tone ?? ""));
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }

        /// <summary>GG-T2986: a hunt fight's results: the meat taken and carried so far against what the party can haul, and
        /// Hunt on (another fight, up to <see cref="Hunting.MaxFights"/>) or Head back (the meat that fits comes home as
        /// Food, the rest is left). A lost fight ends the hunt with nothing carried.</summary>
        private void HuntFooter(ContentDb c, VisualElement col, VisualElement list)
        {
            var s = App.Save;
            var hunt = s.Hunt;
            int limit = Hunting.CarryLimit(s);
            if (hunt == null)
            {
                Ui.Para("The hunt is over: the party limps back to camp with nothing.", list, "warn").style.whiteSpace = WhiteSpace.Normal;
            }
            else
            {
                var meat = Ui.MenuRow("Meat", $"+{report.HuntMeat} · {hunt.Meat} taken · carry {limit}", null, list);
                meat.name = "hunt-meat";
                if (hunt.Meat > limit) meat.Q<Label>("value").AddToClassList("warn");
                Ui.TapTip(meat, new GlossaryEntry { Id = "hunt-meat", Term = "Meat", Text = $"Each beast killed on a hunt yields meat. The party can carry {limit} back ({Hunting.CarryPerHero} per hero); it becomes Food at camp, and anything over that is left behind." });
            }
            var footer = Ui.Footer(col, "results-footer");
            bool more = hunt != null && hunt.Fights < Hunting.MaxFights;
            var back = FooterButton("Head back", RowKind.Station, () =>
            {
                if (continued) return;
                continued = true;
                var (carried, left) = Hunting.HeadBack(s);
                App.Persist();
                if (hunt != null) App.Toast(left > 0 ? $"+{carried} Food. {left} meat left behind: too much to carry." : $"+{carried} Food from the hunt.");
                App.Router.ResetTo(new HubScreen());
            }, !more, footer);
            back.name = "hunt-back";
            Ui.TapTip(back, new GlossaryEntry { Id = "hunt-back", Term = "Head back", Text = "End the hunt: carry what meat you can back to camp as Food." }, true);
            if (more)
            {
                string rid = hunt.RegionId;
                var on = FooterButton($"Hunt on ({hunt.Fights}/{Hunting.MaxFights})", RowKind.Enter, () =>
                {
                    if (continued) return;
                    var region = Progression.Region(c, rid);
                    var next = Hunting.NextFight(c, s, region);
                    if (next == null) return;
                    continued = true;
                    App.Persist();
                    App.Router.Replace(new BattleScreen(next.Id));
                }, true, footer);
                on.name = "hunt-on";
                Ui.TapTip(on, new GlossaryEntry { Id = "hunt-on", Term = "Hunt on", Text = $"Track more game: another fight, up to {Hunting.MaxFights} a hunt. More meat than you can carry is wasted." }, true);
            }
            Ui.El("", col).style.height = Kit.Gap;
        }

        /// <summary>A footer button: they share the footer's width evenly; <paramref name="primary"/> is the one primary.</summary>
        private static Button FooterButton(string text, RowKind kind, System.Action onClick, bool primary, VisualElement footer)
        {
            var b = RowIcon.IconButton(text, kind, onClick, primary ? "btn--primary" : null, footer);
            b.style.flexGrow = 1; b.style.flexShrink = 1; b.style.flexBasis = 0;
            return b;
        }

        /// <summary>GG-T1969: the one summary row under the title: the gold, the XP each hero earned and the best combo
        /// (or, with no combo, how long the battle ran), each a tile of icon, value and caption.</summary>
        private void SummaryRow(VisualElement col, bool comboTile)
        {
            var w = Ui.Panel(col, null, false, "results-summary");
            Ui.Margin(w, top: Space.S32);
            var row = Ui.El("row", w);
            Tile(row, Art.UiIcon("cur-gold"), "+" + Ui.Gold(report.Gold), "Gold", "gold", "results-gold");
            if (report.XpEach > 0) Tile(row, Art.UiIcon("cur-xp"), $"+{report.XpEach}", "XP each", null, "results-xp");
            if (report.PassXp > 0) Tile(row, Art.UiIcon("cur-xp"), $"+{report.PassXp}", "Pass XP", "gold", "results-pass-xp");
            if (comboTile)
                Tile(row, Art.UiIcon("battle-perform"), $"{report.BestComboRank} · {report.BestComboScore}", "Best combo",
                    report.BestComboRank >= Convergence.Core.Battle.ComboRank.S ? "gold" : "good", "results-best-combo");
            else if (report.TurnsLabel().Length > 0)
                Tile(row, Art.UiIcon("battle-turn-start"), report.TurnsLabel(), "Battle length", null, "results-turns");
        }

        /// <summary>GG-T1969 (§28, GG-T1786): on the road, what the next battle starts with: the party's HP and the party
        /// mana carried over (points, one pool), and the Medic Wagon's patch; wounds stay until camp.</summary>
        private void CarriedBox(ContentDb c, VisualElement col)
        {
            var w = Ui.Panel(col, null, false, "results-carried");
            Ui.Section("Carried to next battle", w);
            var row = Ui.El("row", w);
            int hp = 0, max = 0;
            foreach (var id in App.Save.Party)
            {
                var h = App.Save.Hero(id);
                if (h == null) continue;
                int m = Progression.Preview(c, h).MaxHp;
                max += m;
                hp += h.Hp <= 0 ? m : Mathf.Min(h.Hp, m); // a full hero reads Hp 0 in the save
            }
            if (max > 0) Tile(row, Art.UiIcon("stat-hp"), $"{Ui.Count(hp)}/{Ui.Count(max)}", "Party HP", hp < max ? "warn" : "good", "travel-hp");
            Tile(row, Art.UiIcon("stat-mana"), Ui.Count(report.CarriedMana), "Mana", report.CarriedMana > 0 ? null : "dim", "travel-orbs");
            if (report.MedicHealed > 0) Tile(row, Art.UiIcon("station-caravan"), $"+{report.MedicHealed} HP", "Medic Wagon", "good", "travel-medic");
            if (report.WellRestedLeft >= 0) // GG-T2680: this stage spent one; what's left of a night at an Inn
            {
                Tile(row, Art.UiIcon("hub-inn"), report.WellRestedLeft > 0 ? $"{report.WellRestedLeft} left" : "Spent",
                    "Well Rested", report.WellRestedLeft > 0 ? "good" : "dim", "travel-well-rested");
                Ui.TapTip(row.Q("travel-well-rested"), "well-rested", acts: false);
            }
            if (report.Malnourished) // GG-T2983
            {
                var hungry = Ui.Para("The party is Malnourished: every stat is lower until it eats at a camp or an Inn.", w, "warn");
                hungry.name = "travel-malnourished";
                hungry.style.whiteSpace = WhiteSpace.Normal;
                Ui.TapTip(hungry, new GlossaryEntry { Id = "malnourished", Term = "Malnourished", Text = $"{Meals.MalnourishedAfter} battles without a meal: every hero fights with -2 to each stat. Rest at a camp with Food, or at an Inn, to eat." });
            }
            Ui.Para("Wounds carry to the next battle until you camp or reach a settlement.", w, "dim").style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>A summary tile: the icon over the value (heavy, <paramref name="tone"/>) over a dim caption; tiles share
        /// their row evenly.</summary>
        private static void Tile(VisualElement row, Texture2D icon, string value, string caption, string tone, string name)
        {
            var t = Ui.El("col", row);
            t.name = name;
            t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.flexBasis = 0; t.style.minWidth = 0;
            t.style.alignItems = Align.Center;
            var img = Ui.El("", t);
            img.style.width = img.style.height = Size.Icon;
            if (icon != null) img.style.backgroundImage = new StyleBackground(icon);
            var v = Ui.Name(value, t, tone);
            v.name = "value";
            v.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            v.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ui.Caption(caption, t, "dim");
        }

        /// <summary>GG-T1786: the campaign stage after <paramref name="stageId"/> when it is unlocked, else null.</summary>
        internal static string NextBattle(ContentDb c, string stageId)
        {
            var stages = c.CampaignStages();
            int idx = stages.FindIndex(s => s.Id == stageId);
            return idx >= 0 && idx + 1 < stages.Count && Progression.IsStageUnlocked(c, App.Save, idx + 1) ? stages[idx + 1].Id : null;
        }

        /// <summary>Crucible results (§22.10): waves survived, the record, and the whole haul, which a Crucible run
        /// keeps however it ended. Again › starts the save's next gauntlet; To Camp goes back to camp.</summary>
        private void BuildCrucible(VisualElement root, VisualElement col, ContentDb c)
        {
            Headline("CRUCIBLE", Palette.Vfx.Crucible, "results-title", col);
            Subhead($"Survived {report.CrucibleWaves} wave{(report.CrucibleWaves == 1 ? "" : "s")}", col, "gold").name = "crucible-waves";
            var best = Subhead(report.CrucibleNewBest ? "New best" : $"Best: {report.CrucibleBest} waves", col, report.CrucibleNewBest ? "good" : null);
            best.name = "crucible-best";
            if (report.CrucibleNewBest)
            {
                // The record is the run's headline: a fanfare and a pop, after the results have settled in.
                best.style.opacity = 0f;
                reveals.Add(App.StartCoroutine(NewBest(best)));
            }

            var w = Ui.Panel(col, null, true);
            Ui.Margin(w, top: Space.S32);
            var list = Ui.List(w).contentContainer;
            Ui.Para(report.Victory ? "Every wave falls. The Crucible is silent, and the whole haul is yours." :
                report.Retreated || report.Escaped ? "Your party steps out of the Crucible with everything it earned, and recovers." :
                "Your party falls in the Crucible, but keeps every coin, drop and point of experience it earned. Everyone recovers.", list);
            Ui.MenuRow("Gold banked", "+" + Ui.Gold(report.Gold), null, list).WithKindIcon(RowKind.Shop).Q<Label>("value").AddToClassList("gold");
            // GG-T945: the run's own mode's record (Crucible.Commit filled it), not another mode's.
            Ui.MenuRow("Best haul", Ui.Gold(report.CrucibleBestGold), null, list).WithKindIcon(RowKind.Crucible).name = "crucible-best-gold";
            TicketsRow(list);
            Ui.MenuRow("Experience", $"+{report.XpEach} each", null, list).WithKindIcon(RowKind.Hero, Art.UiIcon("cur-xp")).name = "crucible-xp";
            if (report.PassXp > 0) Ui.MenuRow("Season Pass", $"+{report.PassXp} XP", null, list).WithKindIcon(RowKind.Quest).name = "crucible-pass-xp";
            NextAbilityRows(c, list);
            TurnsRow(list);
            RevealItems(report.Items, c, list);
            if (Features.Bounties && report.BountyProgress != null) Ui.MenuRow("Bounty", report.BountyProgress, null, list).KindIcon(RowKind.Bounty);
            if (report.AutoSold > 0) Ui.MenuRow("Stack full, extras sold", SoldCount(report.AutoSold), null, list).KindIcon(RowKind.Shop);

            var footer = Ui.Footer(col, "results-footer");
            onContinue = () => App.Router.ResetTo(new HubScreen());
            var again = FooterButton("Again", RowKind.Crucible, () => CrucibleLauncher.Launch(true), false, footer);
            again.name = "crucible-again";
            Ui.SetEnabled(again, Crucible.CanLaunch(c, App.Save, out _));
            FooterButton("To Camp", RowKind.Station, () => { if (continued) return; continued = true; onContinue(); }, true, footer).name = "continue";
            Ui.El("", col).style.height = Kit.Gap;
            if (DemoMode.Active) root.schedule.Execute(() => App.Router.ResetTo(new HubScreen())).ExecuteLater(1500);
        }

        /// <summary>GG-T2070: a scripted withdrawal's results are one short Fall back card: the party's line to the Commander,
        /// nothing lost, and Continue on into the story (no Retry: it is not a defeat).</summary>
        private void BuildWithdrawn(VisualElement root, VisualElement col, ContentDb c)
        {
            Headline("FALL BACK", Palette.Gold, "withdraw-title", col);
            Subhead(NameOf(c, report, stageId), col);

            var list = HugPanel(col); // GG-T2405: three lines, so the card hugs them rather than stretching to the footer
            if (!string.IsNullOrEmpty(report.WithdrawLine))
                Ui.Para(report.WithdrawLine, list).name = "withdraw-line";
            Ui.Para("Nothing is lost. Everyone recovers, and the road goes on.", list, "dim");
            TurnsRow(list);

            Ui.El("grow", col);
            onContinue = () => StoryBeats.AfterResults(true, stageId, RegionTravelScreen.After(c, stageId, true)); // GG-T2610, GG-T2843
            FooterButton("Continue", RowKind.Enter, () => { if (continued) return; continued = true; onContinue(); }, true, Ui.Footer(col, "results-footer")).name = "continue";
            Ui.El("", col).style.height = Kit.Gap;
            if (TestMode.Active) root.schedule.Execute(() => TestMode.AfterBattle(report, stageId)).ExecuteLater(1500);
            else if (DemoMode.Active) root.schedule.Execute(() => DemoMode.AfterBattle(report, stageId)).ExecuteLater(1500);
        }

        /// <summary>GG-T1379: a drill's results are one short card, since a drill earns nothing. A win goes on to the next
        /// drill (Next drill ›), or after the last one to Camp, recording the onboarding step either way. A loss, retreat or
        /// escape offers Retry, which replays the drill from its start at no cost; Back does the same.</summary>
        private void BuildDrill(VisualElement col, ContentDb c)
        {
            var drills = Drills.OrderOf(c, stageId);
            int idx = drills.IndexOf(stageId);
            string nextId = idx >= 0 && idx + 1 < drills.Count && c.TryStage(drills[idx + 1]) != null ? drills[idx + 1] : null;

            bool first = idx == 0 && !report.Practice; // GG-T1958: The Trap plays before the crawl; its win is the first VICTORY
            bool fellBack = report.Withdrawn && !report.Practice; // GG-T2138: a prologue battle's scripted withdrawal goes on
            bool passed = report.Victory || fellBack;
            var title = Headline(fellBack ? "FALL BACK" : !report.Victory ? "TRY AGAIN" : first ? "VICTORY" : "DRILL CLEARED",
                passed ? Palette.Gold : Palette.Bad, "drill-title", col);
            Subhead(idx >= 0 ? $"Drill {idx + 1} of {drills.Count} · {NameOf(c, report, stageId)}" : NameOf(c, report, stageId), col);

            var list = HugPanel(col);
            // GG-T2405: the title already says "Drill cleared", so the line under it never repeats it.
            var t = Ui.Para(fellBack && !string.IsNullOrEmpty(report.WithdrawLine) ? report.WithdrawLine
                : !passed ? "Nothing is lost in a drill, Commander. Run us through it again from the start."
                : first ? "That's the trap, Commander. Catch a foe between two of us and it falls."
                : nextId != null ? "We're ready for the next, Commander."
                : "That's all we know, Commander. Lead us out.", list);
            t.name = "drill-line";
            // GG-T2138: a prologue battle is a story battle and pays out like one. GG-T2405: its stats are one row of
            // tiles (gold, XP, battle length, best combo, each its own icon), not four full-height menu rows.
            DrillStats(list);
            ComboRows(c, list, false);
            if (report.Items.Count > 0) RevealItems(report.Items, c, list);

            Ui.El("grow", col); // the card hugs its content; the spare height sits between it and the footer
            var row = Ui.Footer(col, "results-footer");
            if (report.Practice)
            {
                onContinue = () => App.Router.Back(); // GG-T1647: practice returns to Settings, never touching the onboarding
                FooterButton("Back", RowKind.Enter, Go, true, row).name = "continue";
            }
            else if (!passed)
            {
                onContinue = () => StageLauncher.Launch(stageId, true);
                FooterButton("Retry", RowKind.NewGamePlus, Go, true, row).name = "retry";
            }
            else if (Drills.IsPrologue(c, stageId) && nextId != null)
            {
                onContinue = () => App.Router.ResetTo(StoryBeats.AfterPrologueBattle(stageId, fellBack));
                FooterButton("Next", RowKind.Enter, Go, true, row).name = "next";
            }
            else if (Drills.IsPrologue(c, stageId))
            {
                onContinue = () =>
                {
                    Onboarding.Finish(App.Save);
                    App.Persist();
                    MarkDrillsFinished();
                    StoryBeats.AfterResults(true, stageId);
                };
                FooterButton("To Camp", RowKind.Station, Go, true, row).name = "continue";
            }
            else if (first)
            {
                onContinue = () =>
                {
                    if (nextId == null) MarkDrillsFinished();
                    App.Router.ResetTo(StoryBeats.AfterFirstDrill()); // GG-T1958: the opening crawl and the Founding, then drill 2
                };
                FooterButton("Next", RowKind.Enter, Go, true, row).name = "next";
            }
            else if (nextId != null)
            {
                onContinue = () =>
                {
                    Onboarding.Begin(App.Save, OnboardingStep.Drill, idx + 1);
                    App.Persist();
                    StageLauncher.Launch(nextId, true);
                };
                FooterButton("Next drill", RowKind.Enter, Go, true, row).name = "next";
            }
            else
            {
                onContinue = () =>
                {
                    Onboarding.Finish(App.Save);
                    App.Persist();
                    MarkDrillsFinished();
                    StoryBeats.AfterResults(true, stageId);
                };
                FooterButton("To Camp", RowKind.Station, Go, true, row).name = "continue";
            }
            Ui.El("", col).style.height = Kit.Gap;
            reveals.Add(App.StartCoroutine(TitleCue(title, passed)));

            void Go()
            {
                if (continued) return;
                continued = true;
                onContinue();
            }
        }

        /// <summary>GG-T2405: a short results card (a drill, a fall back) as tall as what it shows, under the subhead; it
        /// scrolls inside itself only when it runs longer than the column (the window keeps shrinking, its list does not
        /// grow). Returns the list's content container.</summary>
        private static VisualElement HugPanel(VisualElement col)
        {
            var w = Ui.Panel(col);
            Ui.Margin(w, top: Space.S48);
            var sv = Ui.List(w);
            w.style.flexBasis = StyleKeyword.Auto; // .window--scroller's basis 0 would pin it at its minimum height
            sv.style.flexGrow = 0;
            return sv.contentContainer;
        }

        /// <summary>GG-T2405: a drill's (or prologue battle's) stats as one row of summary tiles, each with its own icon:
        /// gold, the XP each hero earned, how long the battle ran and the best combo.</summary>
        private void DrillStats(VisualElement list)
        {
            var row = Ui.El("row", list);
            row.name = "results-summary";
            Ui.Margin(row, top: Space.S16, bottom: Space.S16);
            if (report.Gold > 0) Tile(row, Art.UiIcon("cur-gold"), "+" + Ui.Gold(report.Gold), "Gold", "gold", "results-gold");
            if (report.XpEach > 0) Tile(row, Art.UiIcon("cur-xp"), $"+{report.XpEach}", "XP each", null, "results-xp");
            if (report.TurnsLabel().Length > 0)
                Tile(row, Art.UiIcon("battle-turn-start"), report.TurnsLabel(), "Battle length", null, "results-turns");
            if (report.BestComboRank != Convergence.Core.Battle.ComboRank.None)
                Tile(row, Art.UiIcon("battle-perform"), $"{report.BestComboRank} · {report.BestComboScore}", "Best combo",
                    report.BestComboRank >= Convergence.Core.Battle.ComboRank.S ? "gold" : "good", "results-best-combo");
            if (row.childCount == 0) row.RemoveFromHierarchy();
        }

        /// <summary>GG-T1645: the last drill won, so Start Campaign's New to Convergence? now defaults to Skip.</summary>
        private void MarkDrillsFinished()
        {
            if (App.Settings == null || App.Settings.DrillsFinished) return;
            App.Settings.DrillsFinished = true;
            App.SaveSettings();
        }

        /// <summary>The results title's cue (Law 5): a chime and a pop on the title once the card is up; Reduce Motion keeps
        /// the sound and drops the pop.</summary>
        private IEnumerator TitleCue(VisualElement title, bool cleared)
        {
            yield return Tween.Wait(Timing.Quick);
            App.Audio.Sfx(cleared ? "battle.powerup" : "ui.cancel");
            if (!App.Settings.ReduceMotion) yield return Tween.Pop(title, 1.15f, Timing.Emphasis);
        }

        private IEnumerator NewBest(VisualElement label)
        {
            yield return Tween.Wait(Timing.Emphasis);
            App.Audio.Sfx("battle.crucible_best");
            label.style.opacity = 1f;
            yield return Tween.Pop(label, 1.25f, 0.3f);
        }

        /// <summary>Overflow past an item's stack cap auto-sells (US-245); "1 item", not "1 items".</summary>
        private static string SoldCount(int n) => n == 1 ? "1 item" : $"{n} items";

        /// <summary>GG-T944 (§2.13.1): how long the battle ran, "N turns" or "N turns, M actions" when several heroes acted
        /// in a turn (<see cref="BattleReport.TurnsLabel"/>), "N hero turns" under HeroTimeline (GG-T1111); the turn mode
        /// itself is never read here.</summary>
        private void TurnsRow(VisualElement list)
        {
            string value = report.TurnsLabel();
            if (value.Length == 0) return;
            // GG-T2405: its own icon (the turn mark), never the hero glyph the XP row also used.
            Ui.MenuRow("Battle length", value, null, list).WithKindIcon(RowKind.Hero, Art.UiIcon("battle-turn-start")).name = "results-turns";
        }

        /// <summary>GG-T852 (§1.2.8): the battle's best combo (rank and score) and its top supporter (the hero with the most
        /// combo points earned supporting) and each hero's combo points (GG-T1828), from <see cref="BattleReport"/>; nothing when no combo ran.</summary>
        private void ComboRows(ContentDb c, VisualElement list, bool best = true)
        {
            if (report.BestComboRank == Convergence.Core.Battle.ComboRank.None) return;
            if (best) BestComboRow(list);
            if (report.TopSupporter != null && report.TopSupporterPoints > 0)
            {
                string who = c.TryClass(report.TopSupporter)?.Name ?? report.TopSupporter;
                Ui.MenuRow("Top supporter", $"{who} · {report.TopSupporterPoints} pts", null, list).WithKindIcon(RowKind.Hero, report.TopSupporter).name = "results-top-supporter";
            }
            // GG-T1828: each hero's combo points, attacking and supporting, most first.
            var heroes = report.ComboAttackerPoints.Keys.Union(report.ComboSupporterPoints.Keys)
                .Select(id => (id, atk: report.ComboAttackerPoints.TryGetValue(id, out int a) ? a : 0, sup: report.ComboSupporterPoints.TryGetValue(id, out int s) ? s : 0))
                .Where(h => h.atk + h.sup > 0)
                .OrderByDescending(h => h.atk + h.sup).ThenBy(h => h.id, System.StringComparer.Ordinal);
            foreach (var (id, atk, sup) in heroes)
            {
                string name = c.TryClass(id)?.Name ?? id;
                string split = atk > 0 && sup > 0 ? $"{atk} atk · {sup} sup" : sup > 0 ? $"{sup} sup" : $"{atk} atk";
                Ui.MenuRow($"{name} combo", $"{atk + sup} pts · {split}", null, list).WithKindIcon(RowKind.Hero, id).name = "results-combo-hero";
            }
        }

        /// <summary>The best combo as a list row (where the summary row doesn't already show it, GG-T1969).</summary>
        private void BestComboRow(VisualElement list)
        {
            var best = Ui.MenuRow("Best combo", $"{report.BestComboRank} · {report.BestComboScore} pts", null, list);
            best.name = "results-best-combo";
            best.KindIcon(RowKind.Hero, Art.UiIcon("battle-perform"));
            best.Q<Label>("value")?.AddToClassList(report.BestComboRank >= Convergence.Core.Battle.ComboRank.S ? "gold" : "good");
        }

        /// <summary>GG-T1556 (§22.8): each hero who leveled up this battle, with <see cref="NextAbility.Line"/> and a Learn button
        /// that opens their Board with the route preselected on top of the results, so Back comes back here.</summary>
        private void NextAbilityRows(ContentDb c, VisualElement list)
        {
            var seen = new HashSet<string>();
            foreach (var (classId, _, _) in report.LevelUps)
            {
                if (!seen.Add(classId)) continue;
                var h = App.Save.Hero(classId);
                var next = NextAbility.For(c, h);
                if (next == null) continue;
                var row = Ui.El("row", list);
                row.name = "results-next-ability-" + classId;
                row.style.alignItems = Align.Center;
                var info = Ui.MenuRow(c.TryClass(classId)?.Name ?? classId, NextAbility.Line(c, h), null, row).WithKindIcon(RowKind.Hero, classId);
                info.style.flexGrow = 1; info.style.flexShrink = 1;
                RowIcon.IconButton("Learn", RowKind.Ability, () => App.Router.Push(HeroScreen.Learn(classId, next)), "btn--small", row).name = "results-learn-" + classId;
            }
        }

        /// <summary>At most this many bond rows; the rest fold into one "and N more" line.</summary>
        private const int BondRowsShown = 4;

        /// <summary>GG-T1302 (§25.20): the Bonds block, from <see cref="BattleReport.BondChanges"/>: each pair whose cohesion
        /// grew (both thumbnails, +N) and each hero whose Trust reached a new tier, tier-ups first. The rows come in one at a
        /// time, each with a cue; a tier-up gets a gold "Tier N!", a longer beat and the power-up cue (Law 5). Reduce Motion
        /// keeps the text and sound and drops the slide and pop.</summary>
        private void BondRows(ContentDb c, VisualElement list)
        {
            var bonds = report.BondChanges;
            if (bonds == null) return;
            var rows = new List<(string[] ids, BondChange change)>();
            foreach (var b in bonds.Cohesion)
            {
                var ids = b.Key?.Split('|');
                if (b.After > b.Before && ids != null && ids.Length == 2) rows.Add((ids, b));
            }
            foreach (var b in bonds.Trust)
                if (b.Key != null && Bonds.Tier(b.After) > Bonds.Tier(b.Before)) rows.Add((new[] { b.Key }, b));
            if (rows.Count == 0) return;
            bool TierUp(BondChange b) => Bonds.Tier(b.After) > Bonds.Tier(b.Before);
            rows = rows.OrderBy(r => TierUp(r.change) ? 0 : 1).ThenByDescending(r => r.change.After - r.change.Before).ToList();

            string Name(string id) => c.TryClass(id)?.Name ?? id;
            Ui.Section("Bonds", list).name = "results-bonds-head";
            var shown = new List<(VisualElement row, bool tierUp)>();
            foreach (var (ids, b) in rows.Take(BondRowsShown))
            {
                bool up = TierUp(b);
                var row = Ui.El("row", list);
                row.name = "results-bond-" + b.Key.Replace('|', '-');
                row.style.alignItems = Align.Center;
                Ui.Margin(row, top: Space.S8, bottom: Space.S8);
                foreach (var id in ids) Ui.Margin(Ui.Thumb(id, row, Size.Icon), right: Space.S8);
                var text = Ui.El("col", row);
                text.style.flexGrow = 1; text.style.flexShrink = 1;
                Ui.Margin(text, left: Space.S8);
                string what = ids.Length == 2 ? $"{Name(ids[0])} & {Name(ids[1])}" : $"{Name(ids[0])}'s Trust";
                Ui.Name($"{what} +{b.After - b.Before}", text, up ? "gold" : null).style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
                if (up) Ui.Caption($"Tier {Bonds.Tier(b.After)}", text, "gold");
                row.style.opacity = 0f;
                shown.Add((row, up));
            }
            if (rows.Count > BondRowsShown)
            {
                var more = Ui.Caption($"and {rows.Count - BondRowsShown} more", list, "dim");
                more.name = "results-bonds-more";
                more.style.opacity = 0f;
                shown.Add((more, false));
            }
            reveals.Add(App.StartCoroutine(RevealBonds(shown)));
        }

        private IEnumerator RevealBonds(List<(VisualElement row, bool tierUp)> rows)
        {
            yield return Tween.Wait(Timing.Emphasis);
            bool calm = App.Settings.ReduceMotion;
            foreach (var (row, up) in rows)
            {
                App.Audio.Sfx(up ? "battle.powerup" : "ui.buy", up ? 1f : 0.6f);
                yield return Tween.Run(Timing.Standard, k =>
                {
                    row.style.opacity = k;
                    if (!calm) row.style.translate = new Translate(Mathf.Lerp(-40f, 0f, k), 0);
                }, Tween.EaseOut);
                if (up && !calm) yield return Tween.Pop(row, 1.12f, Timing.Emphasis);
                yield return Tween.Wait(up ? Timing.Emphasis : Timing.Quick);
            }
        }

        /// <summary>GG-T1607: the Summon Tickets this battle earned, when it earned any.</summary>
        private void TicketsRow(VisualElement list)
        {
            if (report.TicketsEarned <= 0) return;
            Ui.MenuRow(TicketText.Plural, "+" + report.TicketsEarned.ToString("N0"), null, list).WithKindIcon(RowKind.Item, Art.ItemIcon("mat_summon_ticket")).name = "results-tickets";
        }

        /// <summary>Loot per item in this grid row (GG-T1969); three, so each drop's name fits under its icon (GG-T2405).</summary>
        private const int LootColumns = 3;

        /// <summary>GG-T1969: the loot as a grid of item icons with their counts (hold or tap one to read it), popping in one
        /// by one; then, with <paramref name="teach"/>, one Teach card per looted Tome (GG-T301) and an Open block per Chest.</summary>
        private void RevealItems(Dictionary<string, int> items, ContentDb c, VisualElement list, bool teach = true)
        {
            var drops = items.Select(kv => (it: c.TryItem(kv.Key), n: kv.Value)).Where(d => d.it != null).ToList();
            if (drops.Count == 0) { Ui.Para("No items dropped.", list, "dim"); return; }
            Ui.Section("Loot", list).name = "results-loot-head";
            var grid = Ui.El("row", list);
            grid.name = "results-loot";
            grid.style.flexWrap = Wrap.Wrap;
            int i = 0;
            foreach (var (it, n) in drops)
            {
                var cell = Ui.El("col", grid);
                cell.name = "loot-" + it.Id;
                cell.style.width = Length.Percent(100f / LootColumns);
                cell.style.minHeight = Kit.Row;
                cell.style.alignItems = Align.Center;
                cell.style.justifyContent = Justify.Center;
                Ui.Pad(cell, top: Space.S8, bottom: Space.S8);
                var icon = cell.KindIcon(RowKind.Item, Art.ItemIcon(it.Id));
                icon.style.marginRight = Space.S0;
                icon.style.width = icon.style.height = Size.Icon; // row role, docs/ICONS.md (GG-T2405)
                // GG-T2405: each drop is named under its icon (the count beside the name), not a bare count.
                var label = Ui.Caption($"{it.Name} ×{n}", cell);
                label.name = "loot-name";
                label.AddToClassList(Ui.RarityClass(it.Rarity));
                label.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                Ui.Pressable(cell);
                var shown = it;
                InspectCard.Attach(cell, b => { ItemUi.Detail(b, shown, c); return true; }, tap: true);
                cell.style.opacity = 0f;
                reveals.Add(App.StartCoroutine(RevealRow(cell, i * 0.08f)));
                i++;
            }
            if (!teach) return;
            foreach (var (it, _) in drops)
            {
                VisualElement extra = it.Type == ItemType.Tome ? TomeUi.TeachCard(list, it)
                    : it.Type == ItemType.Chest ? ChestBlock(it, c, list) : null;
                if (extra == null) continue;
                extra.style.opacity = 0f;
                reveals.Add(App.StartCoroutine(RevealRow(extra, i * 0.08f)));
                i++;
            }
        }

        /// <summary>A looted chest's Open button; what comes out is listed beneath it (Tomes with their own Teach row).</summary>
        private VisualElement ChestBlock(ItemDef chest, ContentDb c, VisualElement list)
        {
            var box = Ui.El("col", list);
            Ui.Margin(box, left: Space.S16, bottom: Space.S8);
            var row = Ui.El("row", box);
            TomeUi.OpenButton(row, chest, (r, haul) =>
            {
                if (!r.Ok || haul == null) return;
                box.Clear();
                var inner = Ui.El("col", box);
                if (haul.Gold > 0) Ui.MenuRow("Gold", "+" + Ui.Gold(haul.Gold), null, inner).WithKindIcon(RowKind.Shop).Q<Label>("value").AddToClassList("gold");
                RevealItems(haul.Items, c, inner);
                if (App.Save.Count(chest.Id) > 0) ChestBlock(chest, c, box);
            });
            return box;
        }

        /// <summary>A fully bonded tamed monster asks to join (GG-T303): Accept takes it into the party (or the reserve when
        /// the party is full) as a domesticated monster; Decline lets it go back to the wild.</summary>
        private void TameOfferBlock(Domestication.Offer offer, ContentDb c, VisualElement list)
        {
            var def = c.TryClass(offer.ClassId);
            if (def == null) return;
            var box = Ui.El("row", list);
            box.name = "tame-offer-" + offer.ClassId;
            box.style.alignItems = Align.Center;
            Ui.Margin(box, top: Space.S8, bottom: Space.S8);
            Ui.Margin(Ui.Thumb(def.Id, box, 96), right: Space.S16);
            var text = Ui.El("col", box);
            text.style.flexGrow = 1; text.style.flexShrink = 1;
            Ui.Heading($"{def.Name} wants to join you", text, "good").style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            Ui.Para($"Lv {offer.Level} · fights on its own with the Pincer keyword. No gear or skills; grows slowly (max Lv {Domestication.LevelCap}).", text, "dim");
            var buttons = Ui.Actions(text);
            void Show(string msg, bool good)
            {
                buttons.Clear();
                Ui.Para(msg, buttons, good ? "good" : "dim");
            }
            void Settle(string msg, bool good)
            {
                tameSettled[offer.ClassId] = (msg, good); // the answer stands across a re-mount
                Show(msg, good);
            }
            if (tameSettled.TryGetValue(offer.ClassId, out var settled)) Show(settled.msg, settled.good);
            else
            {
                RowIcon.IconButton("Accept", RowKind.Confirm, () =>
                {
                    if (tameSettled.ContainsKey(offer.ClassId)) return;
                    var r = Domestication.Accept(c, App.Save, offer);
                    App.Audio.Sfx(r.Ok ? "battle.victory" : "ui.error", r.Ok ? 0.6f : 1f);
                    if (r.Ok) { App.Persist(); Settle(r.Message, true); }
                    else Show(r.Message, false); // a refusal (no room, say) isn't an answer: a re-mount offers it again
                }, "btn--primary", buttons, confirmTap: false).name = "tame-accept";
                RowIcon.IconButton("Decline", RowKind.Close, () =>
                {
                    if (tameSettled.ContainsKey(offer.ClassId)) return;
                    App.Audio.Sfx("ui.cancel");
                    Settle($"{def.Name} slips back into the wild.", false);
                }, null, buttons).name = "tame-decline";
            }
            box.style.opacity = 0f;
            reveals.Add(App.StartCoroutine(RevealRow(box, 0.2f)));
        }

        /// <summary>The wanderer's row (§25.11.2, GG-T342, GG-T2712): joined at full trust, or going on their way, each
        /// beside the trust gauge they ended the battle with.</summary>
        private static void WandererRow(BattleReport report, ContentDb c, VisualElement list, bool joined)
        {
            var name = c.Class(report.Wanderer).Name;
            var row = joined
                ? Ui.MenuRow($"{name} joins the caravan", "Won by trust", null, list).WithKindIcon(RowKind.Hero, report.Wanderer)
                : Ui.MenuRow($"The wandering {name} goes on their way", "May be met again", null, list).WithKindIcon(RowKind.Hero, report.Wanderer);
            row.name = joined ? "results-wanderer-joined" : "results-wanderer-parted";
            row.Q<Label>("label").AddToClassList(joined ? "good" : "dim");
            float frac = report.WandererTrustNeeded <= 0 ? 1f : Mathf.Clamp01(report.WandererTrust / (float)report.WandererTrustNeeded);
            var gauge = Ui.Gauge(frac, row, 120);
            gauge.name = "wanderer-trust";
            // GG-T2789: the gauge explains itself on a tap (the trust term plus where it ended), not on hover.
            Ui.TapTip(gauge, () => Ui.WithLive(c.TryTerm("trust"), $"Ended at {report.WandererTrust} / {report.WandererTrustNeeded}."));
            Ui.Margin(gauge, left: Space.S8);
            // GG-T2622: a request's hero joined by the hand-over: the row says what changed hands, led by the item.
            if (joined && report.WandererGave != null)
            {
                var given = c.TryItem(report.WandererGave)?.Name ?? report.WandererGave;
                row.Q<Label>("label").text = $"Handed over {given} — {name} joins";
                row.AddToClassList("wanderer-handover"); // still results-wanderer-joined for the harness (wanderer_outcome_row)
                RowIcon.Prefix(row.Q<Label>("label"), RowIcon.IconId(RowKind.Item));
                GameApp.I.Audio.Sfx("battle.pickup", 0.7f);
            }
            // GG-T2756: a request's hero (GG-T2621) who didn't join says what they asked for; the row taps to the details.
            if (!joined && report.WandererAsked != null)
            {
                var item = c.TryItem(report.WandererAsked)?.Name ?? report.WandererAsked;
                row.Q<Label>("label").text = $"{name} asked for {item} — bring it back here";
                row.pickingMode = PickingMode.Position;
                row.RegisterCallback<ClickEvent>(ev =>
                {
                    ev.StopPropagation();
                    InspectCard.ShowTerm(row, new GlossaryEntry
                    {
                        Id = "request",
                        Term = $"{name}'s request",
                        Text = $"{name} wants {item}. Find it later on the road, then come back to this stage with it: win here with "
                            + $"{name} standing and their trust full, hand it over and they join the caravan.",
                    });
                });
            }
        }

        private IEnumerator RevealRow(VisualElement row, float delay)
        {
            yield return Tween.Wait(delay);
            row.style.opacity = 1f;
            yield return Tween.Pop(row, 1.12f, 0.18f);
        }
    }

    internal static class ResultRows
    {
        /// <summary>GG-T749: lead a results row with its kind icon (BIBLE §26.7) and hand the row back, so a chained
        /// <c>.Q&lt;Label&gt;</c> or <c>.name</c> still lands on the row (KindIcon itself returns the icon).</summary>
        public static VisualElement WithKindIcon(this VisualElement row, RowKind kind, Texture2D tex = null) { row.KindIcon(kind, tex); return row; }

        public static VisualElement WithKindIcon(this VisualElement row, RowKind kind, string id) { row.KindIcon(kind, id); return row; }
    }
}
