namespace Convergence.Meta
{
    /// <summary>
    /// GG-T3525: the filming tour's stall watchdog, engine-free. The app reports, every frame, which screen is up and a
    /// progress count (in a battle, the actions taken plus the ticks elapsed; elsewhere 0); a screen or count that has
    /// not changed for <see cref="StallSeconds"/> is a stall, and the app moves the tour on. After a stall the clock
    /// restarts, so a stuck screen is pushed again every <see cref="StallSeconds"/> rather than every frame.
    /// </summary>
    public sealed class TourStallWatch
    {
        /// <summary>The default for <c>-tourStallSeconds</c>: no battle action in this long reads as frozen on film.</summary>
        public const float DefaultStallSeconds = 20f;

        public float StallSeconds { get; }
        private object screen;
        private long progress;
        private float since = float.NaN;

        public TourStallWatch(float stallSeconds = DefaultStallSeconds)
        {
            StallSeconds = stallSeconds > 0f ? stallSeconds : DefaultStallSeconds;
        }

        /// <summary>Seconds since the screen or its progress last changed (0 before the first observation).</summary>
        public float Idle(float now) => float.IsNaN(since) ? 0f : now - since;

        /// <summary>Records this frame; true when nothing has changed for <see cref="StallSeconds"/> (then the clock restarts).</summary>
        public bool Observe(object currentScreen, long currentProgress, float now)
        {
            if (float.IsNaN(since) || !ReferenceEquals(currentScreen, screen) || currentProgress != progress)
            {
                screen = currentScreen;
                progress = currentProgress;
                since = now;
                return false;
            }
            if (now - since < StallSeconds) return false;
            since = now;
            return true;
        }
    }
}
