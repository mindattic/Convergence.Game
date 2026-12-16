using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The quest journal (§22.11, GG-T237): quests ready to hand in, under way, heard of, still to ask about,
    /// and done. Optional side quests — separate from the bounty board and never in the campaign's way.</summary>
    public sealed class QuestScreen : HubPage
    {
        private string handedIn;
        public override string Id => "quests";
        protected override string Title => UiText.Get("quests/title");

        protected override void BuildBody(VisualElement body)
        {
            if (handedIn != null && C.TryQuest(handedIn) is QuestDef done) TurnInCard(done, body);
            var list = Ui.ListPanel(body, null, "quest-list");
            bool any = false;

            void Section(string title, System.Collections.Generic.IEnumerable<QuestDef> quests, System.Action<QuestDef, VisualElement> extra)
            {
                var qs = quests.ToList();
                if (qs.Count == 0) return;
                any = true;
                Ui.Section(title, list);
                foreach (var q in qs) Card(q, list, extra);
            }

            var all = C.QuestOrder;
            Section(UiText.Get("quests/ready"), all.Where(q => Quests.State(C, S, q) == QuestState.Ready), (q, card) =>
            {
                if (TravelRules.OnTheRoad(S)) return; // GG-T2752: handed in at camp; the card says so
                var b = RowIcon.IconButton(UiText.Get("quests/hand-in"), RowKind.Quest, () => TurnIn(q), "btn--primary btn--small", card, confirmTap: true);
                b.name = "quest-turnin-" + q.Id;
            });
            Section(UiText.Get("quests/active"), all.Where(q => Quests.State(C, S, q) == QuestState.Active), (q, card) =>
                RowIcon.IconButton(UiText.Get("quests/set-aside"), RowKind.Close, () => Confirm.Show(UiText.Get("quests/set-aside-ask", ("name", q.Name)), UiText.Get("quests/set-aside"), () => Done(Quests.Abandon(C, S, q.Id))), "btn--danger btn--small", card));
            var heard = Quests.Heard(C, S);
            Section(UiText.Get("quests/heard"), heard, (q, card) =>
            {
                var b = RowIcon.IconButton(UiText.Get("quests/accept"), RowKind.Quest, () => Accept(q), "btn--small", card, confirmTap: true);
                b.name = "quest-accept-" + q.Id;
            });
            Section(UiText.Get("quests/ask-around"), all.Where(q => Quests.State(C, S, q) == QuestState.Available && !heard.Contains(q)), null);
            Section(UiText.Get("common/done"), all.Where(q => Quests.State(C, S, q) == QuestState.Done), null);
            if (!any) Ui.Empty(UiText.Get("quests/none"), list);
        }

        private void Card(QuestDef q, VisualElement parent, System.Action<QuestDef, VisualElement> extra)
        {
            var st = Quests.State(C, S, q);
            var thumb = GiverPortrait(q) ?? ThumbFor(q);
            var card = Ui.Card(parent, thumb, q.Name, out var col, "quest-" + q.Id);
            if (thumb == null)
            {
                var icon = card.KindIcon(RowKind.Quest);
                icon.style.width = icon.style.height = Kit.Thumb;
            }
            string theme = C.Campaign.Themes.FirstOrDefault(t => t.Id == q.Theme)?.Name;
            Ui.Caption($"{q.Giver}{(theme != null ? " · " + theme : "")}", col, "dim");
            var chain = Quests.ChainLine(C, S, q); // GG-T434: the chain's steps
            if (chain != null) Ui.Para(chain, col, "gold");
            bool asking = st == QuestState.Available && !Quests.Heard(C, S).Contains(q);
            bool canTalk = CanTalk(q);
            if (asking)
                Ui.Para(q.Giver == "Party" ? UiText.Get("quests/giver-party")
                    : canTalk ? UiText.Get("quests/giver-talk", ("giver", q.Giver))
                    : UiText.Get("quests/giver-unmet", ("giver", q.Giver)), col);
            else
            {
                Ui.Para(q.Summary, col);
                Ui.Para(st == QuestState.Done ? Quests.Describe(C, q) : $"{Quests.Describe(C, q)}  {Quests.Progress(S, q)}/{Quests.Goal(q)}", col, st == QuestState.Ready ? "good" : "gold");
                Ui.Para(UiText.Get("quests/reward", ("reward", Quests.RewardText(C, q))), col, "dim");
                if (st == QuestState.Ready && TravelRules.OnTheRoad(S)) Ui.Para(UiText.Get("quests/at-camp"), col, "good").name = "quest-turnin-at-" + q.Id;
            }
            var actions = Ui.Actions(col);
            // GG-T2632: Go to opens the road at the quest's place: its giver's settlement for an offer or a hand-in, else its target
            if (st != QuestState.Done && Quests.GoTo(C, S, q) is var at && at != null)
            {
                string rid = at.Value.themeId, key = at.Value.key;
                var go = RowIcon.IconButton(UiText.Get("quests/go-to"), RowKind.Enter, () => App.Router.Push(new RegionTravelScreen(rid, key)), "btn--small", actions);
                go.name = "quest-goto-" + q.Id;
                Ui.TapTip(go, new GlossaryEntry { Id = "quest-goto", Term = UiText.Get("quests/go-to"), Text = st == QuestState.Ready || st == QuestState.Available
                    ? UiText.Get("quests/go-to-giver")
                    : UiText.Get("quests/go-to-work") }, true);
            }
            if (canTalk) RowIcon.IconButton(UiText.Get("quests/talk"), RowKind.Talk, () => Talk(q), "btn--small", actions).name = "quest-talk-" + q.Id;
            else
            {
                var (label, go) = NextPlace(q, asking);
                RowIcon.IconButton(label, RowKind.Enter, () => App.Router.Push(go()), "btn--small", actions).name = "quest-next-" + q.Id;
            }
            extra?.Invoke(q, actions);
        }

        /// <summary>Whether the giver is someone to talk to: the party, or an NPC who has joined the caravan.</summary>
        private bool CanTalk(QuestDef q)
        {
            var id = GiverId(q);
            return System.Array.IndexOf(DialogueDef.Npcs, id) < 0 || DialogueRunner.NpcJoined(S, id);
        }

        /// <summary>Where a quest moves on when its giver can't be talked to yet: the road to meet them, else the place its
        /// objective is worked.</summary>
        private static (string label, System.Func<GameScreen> go) NextPlace(QuestDef q, bool meetGiver)
        {
            switch (meetGiver ? QuestObjectiveKind.ClearStage : q.Objective.Kind)
            {
                case QuestObjectiveKind.Recruit: return (UiText.Get("quests/to-recruit"), () => new SummonScreen());
                case QuestObjectiveKind.ReachLevel:
                case QuestObjectiveKind.LearnSkill: return (UiText.Get("quests/to-heroes"), () => new HeroScreen());
                default: return (UiText.Get("quests/to-journey"), () => new StageSelectScreen());
            }
        }

        private string GiverId(QuestDef q)
        {
            var words = (q.Giver ?? "").ToLowerInvariant().Split(' ');
            return words[words.Length - 1];
        }

        private string GiverPortrait(QuestDef q)
        {
            var id = GiverId(q);
            return DialogueScreen.HasPortrait(id) ? id : null;
        }

        /// <summary>Opens the giver's conversation: for a quest still to take, the NPC's offer of it (GG-T2592), else the
        /// NPC's Talk topic, else the Talk list (the party has no one voice).</summary>
        private void Talk(QuestDef q)
        {
            var id = GiverId(q);
            DialogueDef topic = null;
            if (System.Array.IndexOf(DialogueDef.Npcs, id) >= 0)
            {
                string partner = ContentLoader.NpcFlagPrefix + id;
                if (Quests.State(C, S, q) == QuestState.Available) topic = DialogueRunner.QuestOffer(C, S, partner, q.Id);
                topic ??= DialogueRunner.TalkTopic(C, S, partner);
            }
            App.Router.Push(topic != null ? new DialogueScreen(topic, (string)null, (GameScreen)null) : (GameScreen)new TalkScreen());
        }

        /// <summary>The portrait a quest card leads with: the foe to defeat (a family's first member), or the hero to
        /// recruit, level or teach (GG-T434); null for none.</summary>
        private string ThumbFor(QuestDef q)
        {
            var o = q.Objective;
            switch (o.Kind)
            {
                case QuestObjectiveKind.Defeat:
                case QuestObjectiveKind.Recruit:
                    return C.TryClass(o.Id) != null ? o.Id : null;
                case QuestObjectiveKind.DefeatFamily:
                    return QuestCatalog.FamilyClasses(C, o.Id).FirstOrDefault()?.Id;
                case QuestObjectiveKind.ReachLevel:
                case QuestObjectiveKind.LearnSkill:
                    return o.Hero != null && C.TryClass(o.Hero) != null ? o.Hero : null;
                default: return null;
            }
        }

        private void Accept(QuestDef q)
        {
            var r = Quests.Start(C, S, q.Id);
            App.Toast(r.Message);
            App.Audio.Sfx(r.Ok ? "story.quest_accept" : "ui.error");
            if (r.Ok) App.Persist();
            Refresh();
        }

        private void TurnIn(QuestDef q)
        {
            var r = Quests.TurnIn(C, S, q.Id);
            App.Toast(r.Message, 2.6f);
            App.Audio.Sfx(r.Ok ? "story.quest_complete" : "ui.error");
            if (!r.Ok) { Refresh(); return; }
            App.Persist();
            handedIn = q.Id;
            Refresh();
        }

        /// <summary>The giver's thanks, sliding in at the top of the journal after a hand-in (no single-frame swap).</summary>
        private void TurnInCard(QuestDef q, VisualElement body)
        {
            var w = Ui.Panel(body, UiText.Get("quests/complete", ("name", q.Name)));
            w.AddToClassList("quest-turnin");
            w.AddToClassList("is-hidden");
            if (!string.IsNullOrEmpty(q.TurnIn)) Ui.Para($"\"{q.TurnIn}\"", w);
            Ui.Caption($"— {q.Giver}", w, "dim");
            Ui.Para(UiText.Get("quests/received", ("reward", Quests.RewardText(C, q))), w, "gold");
            if (C.TryItem(q.RewardItem) is ItemDef tome && tome.Type == ItemType.Tome) TomeUi.Offer(w, tome); // GG-T301
            w.schedule.Execute(() => w.RemoveFromClassList("is-hidden")).ExecuteLater(30);
        }
    }
}
