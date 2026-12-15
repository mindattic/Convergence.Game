using System;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Create Profile (bible §15.4, GG-T1344, GG-T1957): one step in the menu kit. The Commander's name, prefilled with
    /// a suggestion (<see cref="Suggestion"/>) and checked by the profile name rules (<see cref="ProfileNameScreen.Problem"/>);
    /// Create (one tap) creates the profile, switches to it, marks its first run done and goes to the Main Menu. Settings
    /// keep their defaults and live in Settings. Back cancels only when the active profile has finished its own first run
    /// (there is a profile to go back to). On the first launch (GG-T1345) the store's own empty Default profile is renamed
    /// to the Commander's name instead of a second profile being made.
    /// </summary>
    public sealed class CreateProfileScreen : GameScreen
    {
        public override string Id => "create-profile";

        private readonly string claim;
        private bool begun;
        private ProfileNameForm form;

        public CreateProfileScreen()
        {
            claim = App.Profile.IsUnclaimedDefault ? App.Profile.Name : null;
        }

        private bool CanCancel => App.Settings.FirstRunDone;

        public override bool OnBack() => CanCancel;

        /// <summary>The name the field starts with: <see cref="Commander.Fallback"/>, numbered past any name <paramref name="taken"/> refuses.</summary>
        internal static string Suggestion(Func<string, bool> taken)
        {
            string name = Commander.Fallback;
            for (int n = 2; taken(name); n++) name = $"{Commander.Fallback} {n}";
            return name;
        }

        protected override void Build(VisualElement root)
        {
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, "cityruins", 0);
            bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            var col = Ui.El("fill col", root);
            Action back = CanCancel ? () => App.Router.Back() : null;
            Ui.Header("Create Profile", back, col, out _);
            var body = Ui.PageBody(col);
            // GG-T2169/GG-T1853: a short message card over a LivingBackdrop docks low so the sky stays visible above,
            // instead of a full-page panel.
            body.style.justifyContent = Justify.FlexEnd;

            var w = Ui.Panel(body, "Who leads the crew?", false, "create-profile-name");
            Ui.Note("This is the name the story calls you. It names your profile too.", w);
            // A resize rebuild keeps what was typed (the old field is still referenced here until replaced).
            string value = form?.Field.value ?? Suggestion(n => ProfileNameScreen.Problem(n, claim) != null);
            form = new ProfileNameForm("create-profile-name-field", "create-profile-problem", value, claim, w, Create);
            Ui.Note("Music, sound, difficulty and the rest are in Settings.", w);

            var row = Ui.El("kit-footer", w);
            row.style.justifyContent = Justify.FlexEnd;
            form.Submit = RowIcon.IconButton("Create", RowKind.Confirm, Create, "btn--primary", row, confirmTap: false);
            form.Submit.name = "create-profile-create";
            form.Validate();
            var field = form.Field;
            field.schedule.Execute(() => { field.Focus(); field.SelectAll(); }).ExecuteLater(200);
        }

        private void Create()
        {
            if (begun) return;
            var commander = form.Take();
            if (commander == null) return;
            try
            {
                if (claim != null) App.RenameProfile(claim, commander);
                else
                {
                    App.CreateProfile(commander);
                    App.SwitchProfile(commander);
                }
                begun = true;
                App.Settings.FirstRunDone = true;
                App.SaveSettings();
                App.Toast($"Playing as {commander}");
                App.Router.ResetTo(new TitleScreen());
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.IO.IOException)
            {
                App.Audio.Sfx("ui.error");
                App.Toast("Couldn't create the profile. Try again.");
                Debug.LogError("[Profiles] create: " + e.Message);
            }
        }
    }
}
