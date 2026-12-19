using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1330: About — the studio, the version and build, the copyright line, then rows opening the Privacy policy and
    /// the Terms (<see cref="Legal"/>) and the Third-party notices (Resources/Legal/ThirdPartyNotices.txt). A plain
    /// screen with its own header, so Settings can push it now and the Main Menu later.
    /// </summary>
    public sealed class AboutScreen : GameScreen
    {
        public override string Id => "about";

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root);
            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get("title/about"), () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            // GG-T1884: a plain window, not a filling list, so the lines stack at their own height instead of spreading;
            // GG-T2367: docked low over the front door's sky (GG-T1853 idiom) instead of leaving a dead band beneath it.
            body.style.justifyContent = Justify.FlexEnd;
            var list = Ui.Panel(body, null, false, "about-list");
            Ui.Section(GameApp.Title, list).name = "about-title";
            Ui.Para(Legal.Studio, list).name = "about-studio";
            var version = Ui.Para(UiText.Get("about/version", ("version", Legal.VersionLine())), list);
            version.name = "about-version";
            Dev.DevOptions.CountTaps(version); // GG-T1938: seven taps unlock Settings > Developer
            Ui.Para(UiText.Get("about/engine", ("version", Legal.EngineVersion())), list).name = "about-engine"; // GG-T3107
            Ui.Note(SplashScreen.Copyright, list).name = "about-copyright";
            Ui.Section(UiText.Get("about/legal"), list);
            var privacy = Ui.MenuRow(UiText.Get("about/privacy"), UiText.Get("common/open"), () => Legal.Open(Legal.PrivacyPolicyUrl), list);
            privacy.name = "about-privacy";
            privacy.KindIcon(RowKind.Document);
            var terms = Ui.MenuRow(UiText.Get("about/terms"), UiText.Get("common/open"), () => Legal.Open(Legal.TermsUrl), list);
            terms.name = "about-terms";
            terms.KindIcon(RowKind.Document);
            var notices = Ui.MenuRow(UiText.Get("about/notices"), UiText.Get("common/open"), () => App.Router.Push(new ThirdPartyNoticesScreen()), list);
            notices.name = "about-notices";
            notices.KindIcon(RowKind.Document);
        }
    }

    /// <summary>GG-T1330: the bundled third-party notices (<see cref="Legal.ThirdPartyNotices"/>), one scrolling page.</summary>
    public sealed class ThirdPartyNoticesScreen : GameScreen
    {
        public override string Id => "notices";

        protected override void Build(VisualElement root)
        {
            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get("about/notices"), () => App.Router.Back(), col, out _);
            var list = Ui.ListPanel(Ui.PageBody(col), null, "notices-list");
            Ui.Para(Legal.ThirdPartyNotices(), list).name = "notices-text";
        }
    }
}
