using System.Collections.Generic;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T3397: one of a hero's two saved profiles: name it (optional, on the in-game keyboard), save the gear and bar
    /// the hero has now over it, or only rename it. The rules are <see cref="LoadoutProfiles"/>'.</summary>
    public sealed class ProfileSaveScreen : HeroTrailPage
    {
        private readonly int slot;
        private InputBox nameBox;

        public ProfileSaveScreen(string heroId, int slot) { HeroId = heroId; this.slot = slot; }

        public override string Id => "hero-profile";
        public override string RouteKey => base.RouteKey + ":" + slot;
        protected override string PageName => UiText.Get("loadout/page", ("n", slot + 1));
        /// <summary>A hero that is gone has no page to go up to, and another hero's must not stand in for it.</summary>
        protected override IEnumerable<Crumb> Above => S.Hero(HeroId) == null ? new[] { RootCrumb } : new[] { RootCrumb, HeroCrumb };

        private ProfileKind Kind => ProfileKind.Save1 + slot;

        protected override void BuildPage(VisualElement body)
        {
            var h = S.Hero(HeroId);
            if (h == null) { Ui.Empty(UiText.Get("heroname/no-such-hero"), body); return; }
            var saved = LoadoutProfiles.Get(C, S, h, Kind);

            // At the top, so the box and the buttons clear the keyboard, as on the Rename page.
            var form = Ui.DetailPanel(body, "hero-profile-form");
            body.Q("hero-profile-form").style.maxHeight = StyleKeyword.None;
            Ui.Marquee(Ui.Heading(HeroNames.Short(C, S, HeroId), form, "gold"), grow: false);
            Ui.Section(UiText.Get("loadout/name-label", ("max", LoadoutProfiles.MaxName)), form);
            // A rebuild (a resize) keeps what was typed.
            nameBox = Ui.Input("hero-profile-field", nameBox?.value ?? saved?.Name ?? "", form, LoadoutProfiles.MaxName);
            nameBox.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) OnScreenKeyboard.Close(); });
            Ui.Para(UiText.Get("loadout/name-hint", ("n", slot + 1)), form, "dim");
            Ui.Section(UiText.Get("loadout/now"), form);
            Ui.Para(ProfilePicker.Contents(C, LoadoutProfiles.Snapshot(h)), form).name = "hero-profile-now";
            if (saved != null)
            {
                Ui.Section(UiText.Get("loadout/stored"), form);
                Ui.Para(ProfilePicker.Contents(C, saved), form, "dim").name = "hero-profile-stored";
            }

            var foot = Ui.Footer(body, "hero-profile-footer");
            var rename = RowIcon.IconButton(UiText.Get("heroname/rename"), RowKind.Rename, () => Finish(h, "loadout/renamed", LoadoutProfiles.Rename(h, slot, nameBox.value ?? "")), null, foot);
            rename.name = "hero-profile-rename";
            Ui.SetEnabled(rename, saved != null);
            Ui.El("grow", foot).style.minWidth = Space.S24;
            RowIcon.IconButton(UiText.Get("loadout/overwrite"), RowKind.Save, () => Finish(h, "loadout/saved", LoadoutProfiles.Save(h, slot, nameBox.value ?? "")), "btn--primary", foot).name = "hero-profile-save";
        }

        /// <summary>Says what was done, saves the game and goes back to the hero.</summary>
        private void Finish(HeroSave h, string says, bool ok)
        {
            Ui.Voice(ok, ok ? UiText.Get(says, ("name", ProfilePicker.Name(h, Kind))) : null, "ui.confirm");
            if (ok) App.Router.Back();
        }
    }
}
