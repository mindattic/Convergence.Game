using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Meta;
using Unity.Shared.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Player profiles (bible §15.4, GG-T99) — GridGame2026's ProfileSelect / ProfileCreate, built in code.
    // Each profile owns its own settings.json and three save slots (Profiles/<Name>/…), via com.mindattic.unity.shared.
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>Pick, create, rename or delete a player profile. Reached from the Title's profile row.</summary>
    public sealed class ProfileSelectScreen : GameScreen
    {
        public override string Id => "profiles";

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root);
            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get("profile/list-title"), () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            var list = Ui.ListPanel(body, UiText.Get("profile/choose"), "profile-list");
            Ui.Para(UiText.Get("profile/list-note"), list, "dim");
            string current = App.Profile.Name;
            foreach (var name in App.Profile.List())
            {
                string n = name;
                bool active = string.Equals(n, current, StringComparison.OrdinalIgnoreCase);
                var card = Ui.El("card", list); // the row and its own actions stay together
                card.style.flexDirection = FlexDirection.Column;
                card.style.alignItems = Align.Stretch;
                var row = Ui.MenuRow(Commander.ProfileLabel(n), active ? UiText.Get("profile/playing") : "", () => Switch(n), card); // GG-T2410: never "Default"
                row.name = "profile-" + n;
                row.KindIcon(RowKind.Hero); // GG-T738 (§26.7)
                if (active) row.Q<Label>("label").AddToClassList("gold");
                var actions = Ui.Actions(card);
                actions.AddToClassList("kit-note"); // under the row's label
                var rename = RowIcon.IconButton(UiText.Get("profile/rename"), RowKind.Settings, () => App.Router.Push(new ProfileNameScreen(n)), "btn--small", actions);
                rename.name = "rename-" + n;
                var spacer = Ui.El("grow", actions);
                spacer.style.minWidth = Space.S24;
                var delete = RowIcon.IconButton(UiText.Get("common/delete"), RowKind.Close, () => AskDelete(n), "btn--small btn--danger", actions);
                delete.name = "delete-" + n;
                if (active) Ui.Select(row);
            }
            var foot = Ui.Footer(body, "profile-footer");
            foot.AddToClassList("kit-footer--end");
            var create = RowIcon.IconButton(UiText.Get("profile/new"), RowKind.New, () => App.Router.Push(new CreateProfileScreen()), "btn--primary", foot);
            create.name = "new-profile";
        }

        private void Switch(string name)
        {
            if (!string.Equals(name, App.Profile.Name, StringComparison.OrdinalIgnoreCase))
            {
                App.SwitchProfile(name);
                App.Toast(UiText.Get("profile/playing-as", ("name", Commander.ProfileLabel(App.Profile.Name))));
            }
            App.Router.Back();
        }

        private void AskDelete(string name)
        {
            bool last = App.Profile.List().Count <= 1;
            string ask = UiText.Get("profile/delete-ask", ("name", Commander.ProfileLabel(name)));
            if (last) ask = UiText.Get("profile/delete-ask-last", ("ask", ask));
            Confirm.Show(ask, UiText.Get("common/delete"), () =>
            {
                try { App.DeleteProfile(name); App.Toast(UiText.Get("common/deleted", ("name", name))); }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.IO.IOException) { App.Toast(UiText.Get("profile/delete-failed", ("name", name))); Debug.LogError("[Profiles] delete: " + e.Message); }
                Refresh();
            });
        }
    }

    /// <summary>Type a profile name: a new profile (<c>renaming == null</c>) or a new name for an existing one.</summary>
    public sealed class ProfileNameScreen : GameScreen
    {
        private readonly string renaming;
        private ProfileNameForm form;

        public ProfileNameScreen(string renaming) { this.renaming = renaming; }
        public override string Id => "profile-name";

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root);
            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get(renaming == null ? "profile/new-title" : "profile/rename-title"), () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            body.style.justifyContent = Justify.FlexEnd; // GG-T2171: dock low (GG-T1853 idiom) so the sky stays visible
            var w = Ui.Panel(body, renaming == null ? UiText.Get("profile/name-ask") : UiText.Get("profile/rename-ask", ("name", renaming)));

            // A resize rebuild keeps what was typed (the old field is still referenced here until replaced).
            form = new ProfileNameForm("profile-name-field", "profile-name-problem", form?.Field.value ?? renaming ?? "", renaming, w, Submit);

            var row = Ui.El("kit-footer", w);
            row.style.justifyContent = Justify.FlexEnd;
            RowIcon.IconButton(UiText.Get("common/cancel"), RowKind.Close, () => App.Router.Back(), null, row);
            form.Submit = RowIcon.IconButton(UiText.Get(renaming == null ? "profile/create" : "profile/rename"), RowKind.Confirm, Submit, "btn--primary", row);
            form.Submit.name = "profile-name-ok";
            form.Validate();
            var field = form.Field;
            field.schedule.Execute(() => field.Focus()).ExecuteLater(200);
        }

        /// <summary>A one-line profile-name box (this screen and Create Profile, GG-T1344). Ui.Input's "kit-input" class
        /// already matches .btn's tap-target height (GG-T2170), so Next/Back line up beside it.</summary>
        internal static TextField NameField(string name, string value, VisualElement parent) =>
            Ui.Input(name, value, parent, ProfileStore.MaxNameLength);

        /// <summary>The reason <paramref name="name"/> can't be used, or null when it can.</summary>
        public static string Problem(string name, string renaming)
        {
            if (string.IsNullOrWhiteSpace(name)) return UiText.Get("profile/name-empty");
            name = name.Trim();
            if (!ProfileStore.IsValidName(name)) return UiText.Get("profile/name-invalid");
            bool sameProfile = renaming != null && string.Equals(name, renaming, StringComparison.OrdinalIgnoreCase);
            if (!sameProfile && GameApp.I.Profile.Store.Exists(name)) return UiText.Get("profile/name-taken");
            return null;
        }

        private void Submit()
        {
            var name = form.Take();
            if (name == null) return;
            try
            {
                if (renaming == null)
                {
                    App.CreateProfile(name);
                    App.SwitchProfile(name); // a new profile is made to be played (GridGame2026's ProfileCreate did the same)
                    App.Toast(UiText.Get("profile/playing-as", ("name", name)));
                    App.Router.ResetTo(new TitleScreen());
                    return;
                }
                if (name != renaming) App.RenameProfile(renaming, name);
                App.Router.Back();
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.IO.IOException)
            {
                App.Audio.Sfx("ui.error");
                form.Problem.text = UiText.Get(renaming == null ? "profile/create-retry" : "profile/rename-retry");
                Debug.LogError("[Profiles] " + (renaming == null ? "create" : "rename") + ": " + e.Message);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Save transfer code (bible §15.2, GG-T607): move a slot to another device as copyable text, no cloud account needed.
    // ─────────────────────────────────────────────────────────────────────────────

    internal static class SaveTransferUi
    {
        /// <summary>A tall read/write text box for a transfer code (wraps, scrolls).</summary>
        public static TextField CodeField(string name, string value, bool readOnly, VisualElement parent)
        {
            var f = Ui.Input(name, value, parent, SaveTransfer.MaxCodeChars, multiline: true, readOnly: readOnly);
            f.style.height = Size.CodeBox;
            return f;
        }
    }

    /// <summary>Settings › Transfer save: a slot shown as a transfer code to copy onto another device (GG-T607).</summary>
    public sealed class SaveExportScreen : HubPage
    {
        public override string Id => "save-export";
        protected override string Title => UiText.Get("saves/export-title");
        private int slot;

        public SaveExportScreen(int slot) { this.slot = slot; }

        protected override void BuildBody(VisualElement body)
        {
            var w = Ui.Panel(body, UiText.Get("saves/export-ask"), false, "save-export-panel");
            Ui.Note(UiText.Get("saves/export-note"), w);
            var pick = Ui.Actions(w);
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                int n = i;
                var b = RowIcon.IconButton(UiText.Get("saves/slot-n", ("n", n + 1)), RowKind.Save, () => { slot = n; Refresh(); }, n == slot ? "btn--small btn--primary" : "btn--small", pick);
                b.name = $"save-export-slot-{n + 1}";
                Ui.SetEnabled(b, App.Saves != null && App.Saves.Exists(n));
            }

            string code = null;
            try
            {
                // The loaded game is exported as it is in memory (Persist has written the same); any other slot is read from disk.
                var save = slot == App.Slot && App.Save != null ? App.Save : App.Saves?.Exists(slot) == true ? App.Saves.Load(slot, App.Content) : null;
                if (save != null) code = SaveTransfer.Pack(save);
            }
            catch (Exception e) { Debug.LogError($"[Save] slot {slot + 1} couldn't be packed: {e.Message}"); }
            if (code == null) { Ui.Para(UiText.Get("saves/export-empty"), w, "warn").name = "save-export-empty"; return; }

            SaveTransferUi.CodeField("save-export-code", code, true, w);
            var row = Ui.El("kit-footer", w);
            row.style.justifyContent = Justify.FlexEnd;
            RowIcon.IconButton(UiText.Get("saves/copy-code"), RowKind.Save, () => { GUIUtility.systemCopyBuffer = code; App.Audio.Sfx("ui.confirm"); App.Toast(UiText.Get("saves/code-copied")); }, "btn--primary", row).name = "save-export-copy";
        }
    }

    /// <summary>Settings › Import save: paste a transfer code into an empty slot (GG-T607). Never overwrites a slot, refuses
    /// a damaged, foreign or newer-version code, and refuses a paid save already on this device (it would pay twice).</summary>
    public sealed class SaveImportScreen : HubPage
    {
        public override string Id => "save-import";
        protected override string Title => UiText.Get("saves/import-title");
        private TextField field;
        private Label problem;
        private int slot = -1;

        protected override void BuildBody(VisualElement body)
        {
            var w = Ui.Panel(body, UiText.Get("saves/import-ask"), false, "save-import-panel");
            Ui.Note(UiText.Get("saves/import-note"), w);
            field = SaveTransferUi.CodeField("save-import-code", field?.value, false, w);
            var paste = Ui.Actions(w);
            RowIcon.IconButton(UiText.Get("saves/paste"), RowKind.Save, () => { field.value = GUIUtility.systemCopyBuffer ?? ""; problem.text = ""; }, "btn--small", paste).name = "save-import-paste";

            Ui.Section(UiText.Get("saves/into-slot"), w);
            var pick = Ui.Actions(w);
            bool anyEmpty = false;
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                int n = i;
                bool empty = App.Saves != null && !App.Saves.Exists(n);
                anyEmpty |= empty;
                if (!empty && slot == n) slot = -1;
                var b = RowIcon.IconButton(UiText.Get(empty ? "saves/slot-free" : "saves/slot-used", ("n", n + 1)), RowKind.Save, () => { slot = n; Refresh(); },
                    n == slot ? "btn--small btn--primary" : "btn--small", pick);
                b.name = $"save-import-slot-{n + 1}";
                Ui.SetEnabled(b, empty);
            }

            problem = Ui.Para(anyEmpty ? "" : UiText.Get("saves/import-full"), w, "warn");
            problem.name = "save-import-problem";

            var row = Ui.El("kit-footer", w);
            row.style.justifyContent = Justify.FlexEnd;
            RowIcon.IconButton(UiText.Get("common/cancel"), RowKind.Close, () => App.Router.Back(), null, row);
            var ok = RowIcon.IconButton(UiText.Get("saves/import"), RowKind.Confirm, Submit, "btn--primary", row);
            ok.name = "save-import-ok";
            Ui.SetEnabled(ok, anyEmpty && slot >= 0);
        }

        private void Submit()
        {
            string why = null;
            SaveData save = null;
            if (App.Saves == null) why = UiText.Get("saves/import-no-profile");
            else if (slot < 0) why = UiText.Get("saves/import-pick");
            else if (App.Saves.Exists(slot)) why = UiText.Get("saves/import-in-use");
            else if (!SaveTransfer.TryImport(field?.value, App.Content, out save, out why, App.Profile?.Name)) { }
            if (why == null && !App.Saves.Write(slot, save)) why = UiText.Get("saves/import-no-space");
            if (why != null)
            {
                App.Audio.Sfx("ui.error");
                problem.text = why;
                return;
            }
            App.Audio.Sfx("ui.confirm");
            App.Toast(UiText.Get("saves/imported", ("slot", slot + 1)));
            App.Router.Back();
        }
    }
}
