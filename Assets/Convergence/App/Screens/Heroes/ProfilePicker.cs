using System.Collections.Generic;
using System.Linq;
using Convergence.App.Dev;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T3397: how applying a loadout profile feels. All three are feel dials (docs/FEEL_LAB.md).</summary>
    public static class ProfileTiming
    {
        public const string PopDial = "profile.apply-pop", ToastDial = "profile.toast", SkipDial = "profile.toast-per-skip";
        /// <summary>Seconds the applied profile's button pops for.</summary>
        public const float ApplyPopSeconds = 0.2f;
        /// <summary>Seconds the toast naming the profile stays up when nothing was left out.</summary>
        public const float ToastSeconds = 1.8f;
        /// <summary>Seconds each thing left out adds to that toast.</summary>
        public const float ToastPerSkipSeconds = 0.8f;
    }

    /// <summary>GG-T3397: the hero page's profile row (Recommended, Last used, Save 1, Save 2) and the words for a profile.
    /// Every rule is <see cref="LoadoutProfiles"/>'.</summary>
    internal static class ProfilePicker
    {
        private static readonly ProfileKind[] Kinds = { ProfileKind.Recommended, ProfileKind.LastUsed, ProfileKind.Save1, ProfileKind.Save2 };

        /// <summary>The profile's name as shown: the player's own for a named save, else "Save 1".</summary>
        public static string Name(HeroSave h, ProfileKind kind)
        {
            switch (kind)
            {
                case ProfileKind.Recommended: return UiText.Get("loadout/recommended");
                case ProfileKind.LastUsed: return UiText.Get("loadout/last-used");
                default:
                    int slot = kind - ProfileKind.Save1;
                    var saves = h.Profiles?.Saves;
                    string own = saves != null && slot < saves.Length ? HeroNames.Clean(saves[slot]?.Name, LoadoutProfiles.MaxName) : null;
                    return own ?? UiText.Get("loadout/save", ("n", slot + 1));
            }
        }

        /// <summary>"Profile: Anti-armor", or "Profile: Custom" when the hero matches none; it tap-tips what a profile is.</summary>
        public static Label CurrentLine(ContentDb c, SaveData s, HeroSave h, VisualElement parent, string name)
        {
            var on = LoadoutProfiles.Current(c, s, h);
            var line = Ui.Caption(UiText.Get("loadout/line", ("name", on.HasValue ? Name(h, on.Value) : UiText.Get("loadout/custom"))), parent, on.HasValue ? "gold" : "dim");
            line.name = name;
            return Ui.TapTip(line, () => Tip("loadout/tip"), acts: false);
        }

        /// <summary>The row. A tap applies a profile, or opens an empty save's page; holding a save always opens its page.
        /// <paramref name="applied"/> redraws the page after one is put on.</summary>
        public static void Row(ContentDb c, SaveData s, HeroSave h, VisualElement parent, System.Action applied)
        {
            var box = Ui.Panel(parent, name: "hero-profiles");
            CurrentLine(c, s, h, box, "hero-profile-line");
            var on = LoadoutProfiles.Current(c, s, h);
            var row = Ui.El("row", box);
            foreach (var kind in Kinds)
            {
                var k = kind;
                int slot = kind - ProfileKind.Save1;
                bool empty = LoadoutProfiles.Get(c, s, h, kind) == null;
                void OpenPage() => GameApp.I.Router.Push(new ProfileSaveScreen(h.ClassId, slot));
                var b = Ui.Button(Name(h, kind), () =>
                {
                    if (!empty) { Apply(c, s, h, k, applied); return; }
                    if (slot >= 0) { OpenPage(); return; }
                    GameApp.I.Audio.Sfx("ui.error");
                    Ui.Toast(UiText.Get("loadout/never-fought"));
                }, "btn--small", row);
                b.name = ButtonName(kind);
                Ui.Shrink(b, grow: true); // each button starts at its own text's width: an equal share cut "Recommended" short
                if (k != Kinds[0]) Ui.Margin(b, left: Space.S24);
                b.EnableInClassList("tap--selected", on == kind); // R3: the profile worn now is pressed in
                b.EnableInClassList("dim", empty);
                if (slot >= 0) Ui.NoTip(Ui.OnHold(b, OpenPage), "a long-press opens the save's page; the profile line above explains it");
                else Ui.TapTip(b, () => Tip(k == ProfileKind.Recommended ? "loadout/tip-recommended" : "loadout/tip-last-used", Name(h, k)), acts: true);
            }
        }

        private static string ButtonName(ProfileKind kind) => "hero-profile-" + kind.ToString().ToLowerInvariant();

        private static void Apply(ContentDb c, SaveData s, HeroSave h, ProfileKind kind, System.Action applied)
        {
            string name = Name(h, kind);
            var done = LoadoutProfiles.Apply(c, s, h, kind);
            string says = done.Skipped.Count == 0
                ? UiText.Get("loadout/applied", ("name", name))
                : UiText.Get("loadout/applied-skipped", ("name", name), ("list", string.Join(", ", done.Skipped.Select(k => Skipped(c, s, k)))));
            Ui.Voice(done.Applied, done.Applied ? says : null, "ui.equip",
                FeelDials.Get(ProfileTiming.ToastDial) + done.Skipped.Count * FeelDials.Get(ProfileTiming.SkipDial));
            applied();
            // The page was rebuilt, so the pop goes on the new button.
            var b = GameApp.I.Stage.Q(ButtonName(kind));
            if (done.Applied && b != null && !Tween.Calm) GameApp.I.StartCoroutine(Tween.Pop(b, 1.08f, FeelDials.Get(ProfileTiming.PopDial)));
        }

        /// <summary>One thing left out and why: "Iron Helm (on Romina)".</summary>
        private static string Skipped(ContentDb c, SaveData s, ProfileSkip k)
        {
            string what = EntryName(c, k.Id);
            switch (k.Reason)
            {
                case ProfileSkipReason.Broken: return UiText.Get("loadout/skip/broken", ("name", what));
                case ProfileSkipReason.WornElsewhere: return UiText.Get("loadout/skip/worn", ("name", what), ("hero", HeroNames.Short(c, s, k.WornBy)));
                case ProfileSkipReason.CannotWear: return UiText.Get("loadout/skip/cannot-wear", ("name", what));
                case ProfileSkipReason.NotLearned: return UiText.Get("loadout/skip/not-learned", ("name", what));
                default: return UiText.Get("loadout/skip/missing", ("name", what));
            }
        }

        /// <summary>Everything in <paramref name="p"/> by name, gear first.</summary>
        public static string Contents(ContentDb c, LoadoutProfile p)
        {
            var names = new List<string>();
            foreach (var slot in Equipment.AllSlots)
                if (p.Gear != null && p.Gear.TryGetValue(slot, out var id) && id != null) names.Add(EntryName(c, id));
            if (p.Bar != null) names.AddRange(p.Bar.Where(e => !string.IsNullOrEmpty(e)).Select(e => EntryName(c, e)));
            return names.Count == 0 ? UiText.Get("common/empty") : string.Join(", ", names);
        }

        private static string EntryName(ContentDb c, string entry)
        {
            string id = entry.StartsWith("item:", System.StringComparison.Ordinal) ? entry.Substring(5) : entry;
            return c.TryItem(id)?.Name ?? c.TryAbility(id)?.Name ?? id;
        }

        private static GlossaryEntry Tip(string text, string term = null) => new GlossaryEntry
        {
            Id = "loadout-profile",
            Term = term ?? UiText.Get("loadout/term"),
            Text = UiText.Get(text),
        };
    }
}
