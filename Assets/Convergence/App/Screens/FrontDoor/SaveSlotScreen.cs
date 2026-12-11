using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, "cityruins", 0);
            bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            var col = Ui.El("fill col", root);
            Ui.Header(newGame ? "Start Campaign" : "Load", () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            body.style.justifyContent = Justify.FlexEnd; // GG-T1853: the slot rows sit in the thumb zone, the header above
            var w = Ui.Panel(body, newGame ? "Choose a slot" : "Choose a save");
            for (int i = 0; i < SaveStore.Slots; i++)
            {
                int slot = i;
                var s = App.Saves.Load(i, App.Content);
                // A slot whose file (and backup) exist but won't read is damaged, not empty: it may hold paid Mana Shards.
                bool damaged = s == null && App.Saves.Exists(i);
                string label = s != null ? $"Slot {i + 1} · {s.Name}" : damaged ? $"Slot {i + 1} · Can't be read" : $"Slot {i + 1} · Empty";
                string value = s == null ? "" : $"Stage {s.HighestClearedStage + 2} · {Ui.Gold(s.Gold)}";
                var row = Ui.MenuRow(label, value, () => Pick(slot, s, damaged), w, null, newGame || s != null);
                row.KindIcon(RowKind.Save); // GG-T738 (§26.7)
                if (damaged) row.Q<Label>("label")?.AddToClassList("bad");
                if (s != null)
                {
                    Ui.Note($"{s.Roster.Count} heroes · {TimeSpan.FromSeconds(s.PlaySeconds):h\\:mm} played · {s.UpdatedUtc.ToLocalTime():yyyy-MM-dd HH:mm}", w); // GG-T566: explicit under the invariant culture
                }
            }
            // GG-T608: on a new device (or after a reinstall) the empty slots fill from the Play Games cloud.
            if (!newGame && App.Cloud.Available)
            {
                var restore = Ui.MenuRow("Restore from cloud", "", RestoreFromCloud, w);
                restore.name = "load-cloud-restore";
                restore.KindIcon(RowKind.Save);
            }
        }

        public override void OnShown() => loading = false; // a cloud offer dismissed by a screen change never answered

        private void RestoreFromCloud()
        {
            App.Toast("Checking the cloud");
            App.Cloud.RestoreEmptySlots(App, restored =>
            {
                App.Toast(restored == 0 ? "No cloud saves for the empty slots" : restored == 1 ? "Restored 1 save from the cloud" : $"Restored {restored} saves from the cloud");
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
                    App.MoveToWallet(slot, chosen); // GG-T702
                    App.Save = chosen; App.Slot = slot;
                    App.ApplySettings();
                    StorylineRunner.Restore(chosen); // GG-T2947: the storyline and chapter it was in
                    // GG-T2938: a Pioneer Pack still waiting is claimed into the loaded campaign before its road.
                    PioneerCardScreen.ShowIfDue(() => App.Router.ResetTo(StoryBeats.Resume() ?? new HubScreen()));
                });
                return;
            }
            if (existing != null)
            {
                Confirm.Show($"Overwrite slot {slot + 1}?", "Overwrite", () => Start(slot));
                return;
            }
            if (damaged)
            {
                Confirm.Show($"Slot {slot + 1}'s save can't be read. Starting a new campaign here replaces it for good, along with anything it held. Overwrite it?", "Overwrite", () => Start(slot));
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
                App.MoveToWallet(-1, App.Save); // GG-T702: a new game spends from the account wallet from its first Shard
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
                Confirm.Choose("New to " + GameApp.Series + "?",
                    veteran ? "You've played the prologue before, Commander. Skip it and start at Camp, or play it again."
                            : "The prologue teaches the board as the story begins. Skip it if you know the game.",
                    "Play the prologue", RowKind.Enter, go, "Skip", RowKind.Station, () => App.Router.ResetTo(StoryBeats.SkipPrologue()), veteran, "newgame-drills");
                return;
            }
            void Skip()
            {
                Coach.TurnOff(App.Save);
                Drills.Skip(App.Save);
                App.Persist();
                go();
            }
            Confirm.Choose("New to " + GameApp.Series + "?",
                veteran ? "You've run the drills before, Commander. Skip them and go straight to Camp, or run them again."
                        : "A few short drills teach the board before the campaign begins. Skip them if you know the game.",
                "Play the drills", RowKind.Enter, go, "Skip to Camp", RowKind.Station, Skip, veteran, "newgame-drills");
        }
    }
}
