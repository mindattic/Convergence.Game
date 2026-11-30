using System;

namespace GridGame.EditorTools
{
    /// <summary>The old -executeMethod names, kept so callers still on GridGame.EditorTools.GridGameBuild.X work;
    /// GG-T2261 removes this once every caller says Convergence.EditorTools.ConvergenceBuild.X.</summary>
    [Obsolete("Use Convergence.EditorTools.ConvergenceBuild")]
    public static class GridGameBuild
    {
        public static void EnsureScene() => Convergence.EditorTools.ConvergenceBuild.EnsureScene();
        public static void ApplyAppIcons() => Convergence.EditorTools.ConvergenceBuild.ApplyAppIcons();
        public static void BuildWindowsDev() => Convergence.EditorTools.ConvergenceBuild.BuildWindowsDev();
        public static void BuildWindowsRelease() => Convergence.EditorTools.ConvergenceBuild.BuildWindowsRelease();
        public static void BuildAndroid() => Convergence.EditorTools.ConvergenceBuild.BuildAndroid();
        public static void BuildAndroidRelease() => Convergence.EditorTools.ConvergenceBuild.BuildAndroidRelease();
        public static int AndroidVersionCode() => Convergence.EditorTools.ConvergenceBuild.AndroidVersionCode();
        public static void BuildIOS() => Convergence.EditorTools.ConvergenceBuild.BuildIOS();
        public static void BuildWebGL() => Convergence.EditorTools.ConvergenceBuild.BuildWebGL();
        public static void SyncProse() => Convergence.EditorTools.ConvergenceBuild.SyncProse();
        public static void ReimportArt() => Convergence.EditorTools.ConvergenceBuild.ReimportArt();
        public static void SomnolithShot() => Convergence.EditorTools.ConvergenceBuild.SomnolithShot();
        public static void MoonShot() => Convergence.EditorTools.ConvergenceBuild.MoonShot();
        public static void CompileCheck() => Convergence.EditorTools.ConvergenceBuild.CompileCheck();
        public static void ApplyAndroidSplash(string libraryPath) => Convergence.EditorTools.ConvergenceBuild.ApplyAndroidSplash(libraryPath);
        public static void ApplyAndroidLabel(string libraryPath) => Convergence.EditorTools.ConvergenceBuild.ApplyAndroidLabel(libraryPath);
    }

    /// <summary>The old -executeMethod name for <see cref="Convergence.EditorTools.VfxImport.Prepare"/>; GG-T2261 removes it.</summary>
    [Obsolete("Use Convergence.EditorTools.VfxImport")]
    public static class VfxImport
    {
        public static void Prepare() => Convergence.EditorTools.VfxImport.Prepare();
    }
}
