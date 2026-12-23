using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed class SaveSlotScreen : GameScreen
    {
        private readonly bool newGame;
        /// <summary>A Load waiting on <see cref="CloudSaves.BeforeLoad"/>: another tap, on any slot, loads nothing more.</summary>
        private bool loading;
        public SaveSlotScreen(bool newGame) { this.newGame = newGame; }
        public override string Id => newGame ? "newgame" : "load";

        /// <summary>The Main Menu's Start Campaign (GG-T1358): with every slot empty (none saved, none damaged) the
        /// campaign starts in slot 1 without the picker; otherwise the slot picker opens.</summary>
        public static void StartCampaign()
        {
            for (int i = 0; i < SaveStore.Slots; i++)
                if (App.Saves.Exists(i)) { App.Router.Push(new SaveSlotScreen(true)); return; }
            Start(0);
        }

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root);
            var col = Ui.El("fill col", root);
            Ui.Header(newGame ? UiText.Get("title/start") : UiText.Get("title/load"), () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            body.style.justifyContent = Justify.FlexEnd; // GG-T1853: the slot rows sit in the thumb zone, the header above
            var w = Ui.Panel(body, newGame ? UiText.Get("saves/choose-slot") : UiText.Get("saves/choose-save"));
            for (int i = 0; i < SaveStore.Slots; i++)
            {
                int slot = i;
                var s = App.Saves.Load(i, App.Content);
                // A slot whose file (and backup) exist but won't read is damaged, not empty: it may hold paid Mana Shards.
                bool damaged = s == null && App.Saves.Exists(i);
                string label = s != null ? UiText.Get("saves/slot", ("n", i + 1), ("name", s.Name)) : damaged ? UiText.Get("saves/slot-damaged", ("n", i + 1)) : UiText.Get("saves/slot-empty", ("n", i + 1));
                string value = s == null ? "" : UiText.Get("saves/slot-value", ("stage", s.HighestClearedStage + 2), ("gold", Ui.Gold(s.Gold)));
                var row = Ui.MenuRow(label, value, () => Pick(slot, s, damaged), w, null, newGame || s != null);
                row.KindIcon(RowKind.Save); // GG-T738 (§26.7)
                if (damaged) row.Q<Label>("label")?.AddToClassList("bad");
                if (s != null)
                {
                    Ui.Note(UiText.Get("saves/slot-note", ("n", s.Roster.Count), ("time", PlayerFormat.PlayTime(s.PlaySeconds)), ("date", PlayerFormat.Stamp(s.UpdatedUtc.ToLocalTime()))), w);
                }
            }
            // GG-T608: on a new device (or after a reinstall) the empty slots fill from the Play Games cloud.
            if (!newGame && App.Cloud.Available)
            {
                var restore = Ui.MenuRow(UiText.Get("saves/restore"), "", RestoreFromCloud, w);
                restore.name = "load-cloud-restore";
                restore.KindIcon(RowKind.Save);
            }
        }

        public override void OnShown() => loading = false; // a cloud offer dismissed by a screen change never answered

        private void RestoreFromCloud()
        {
            App.Toast(UiText.Get("saves/checking-cloud"));
            App.Cloud.RestoreEmptySlots(App, restored =>
            {
                App.Toast(restored == 0 ? UiText.Get("saves/restored-none") : UiText.Get(restored == 1 ? "saves/restored-one" : "saves/restored", ("n", restored)));
                if (restored > 0) App.Router.Replace(new SaveSlotScreen(false));
            });
        }

        private void Pick(int slot, SaveData existing, bool damaged)
        {
            if (!newGame)
            {
                if (existing == null || loading) return;
                loading = true;
                App.Cloud.BeforeLoad(App, slot, existing, chosen =>
                {
                    loading = false;
                    App.Save = chosen; App.Slot = slot;
                    App.ApplySettings();
                    StorylineRunner.Restore(chosen); // GG-T2947: the storyline and chapter it was in
                    if (StorylineRunner.Resume()) return; // GG-T3770
                    // GG-T2938: a Pioneer Pack still waiting is claimed into the loaded campaign before its road.
                    PioneerCardScreen.ShowIfDue(() => App.Router.ResetTo(StoryBeats.Resume() ?? new HubScreen()));
                });
                return;
            }
            if (existing != null)
            {
                Confirm.Show(UiText.Get("saves/overwrite-ask", ("n", slot + 1)), UiText.Get("saves/overwrite"), () => Start(slot));
                return;
            }
            if (damaged)
            {
                Confirm.Show(UiText.Get("saves/overwrite-damaged", ("n", slot + 1)), UiText.Get("saves/overwrite"), () => Start(slot));
                return;
            }
            Start(slot);
        }

        /// <summary>A new campaign in <paramref name="slot"/>: the team pick (CharacterSelect, then each hero's look in the
        /// VariantPicker) is the team slice's step, then <see cref="StoryBeats.NewCampaign"/>. The save is named for the
        /// Commander.</summary>
        private static void Start(int slot)
        {
            App.Router.Push(new CharacterSelectScreen(party =>
            {
                App.Save = Progression.NewGame(App.Content, Commander.Name(null, App.Profile?.Name), party);
                App.Slot = slot;
                App.ApplySettings();
                App.Persist();
                // GG-T532: the party picks its looks before the story starts. GG-T2938: a finished demo's Pioneer Pack
                // is claimed and thanked for first (never in the demo).
                PioneerCardScreen.ShowIfDue(() =>
                    VariantPicker.ShowPending(() => AskDrills(() => App.Router.ResetTo(StoryBeats.NewCampaign()))));
            }));
        }

        /// <summary>GG-T1645: asked once per new campaign, when drills exist: play them, or skip to Camp (every lesson off,
        /// the drills skipped, <see cref="Drills.Skip"/>). Skip is the default once this profile has finished the drills
        /// on any slot (<see cref="SettingsSave.DrillsFinished"/>); Android Back answers the default.</summary>
        private static void AskDrills(Action go)
        {
            var c = App.Content;
            bool any = Drills.NewGameOrder(c).Any(id => c.TryStage(id) != null);
            if (!any || DemoMode.Active) { go(); return; }
            bool veteran = App.Settings?.DrillsFinished == true;
            if (StoryBeats.HasPrologue(c)) // GG-T2383: Skip plays none of the prologue but keeps first-time lessons on
            {
                Confirm.Choose(UiText.Get("newgame/ask", ("series", GameApp.Series)),
                    veteran ? UiText.Get("newgame/prologue-veteran")
                            : UiText.Get("newgame/prologue"),
                    UiText.Get("newgame/play-prologue"), RowKind.Enter, go, UiText.Get("common/skip"), RowKind.Station, () => App.Router.ResetTo(StoryBeats.SkipPrologue()), veteran, "newgame-drills");
                return;
            }
            void Skip()
            {
                Coach.TurnOff(App.Save);
                Drills.Skip(App.Save);
                App.Persist();
                go();
            }
            Confirm.Choose(UiText.Get("newgame/ask", ("series", GameApp.Series)),
                veteran ? UiText.Get("newgame/drills-veteran")
                        : UiText.Get("newgame/drills"),
                UiText.Get("newgame/play-drills"), RowKind.Enter, go, UiText.Get("newgame/skip-to-camp"), RowKind.Station, Skip, veteran, "newgame-drills");
        }
    }
}
