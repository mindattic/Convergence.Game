"""Which battle events have a sound and which have something to see (GG-T3140).

    python tools/event_coverage.py            # the events missing either half
    python tools/event_coverage.py --write    # regenerate docs/EVENT_COVERAGE.md
    python tools/event_coverage.py --check    # exit 1 when a silent or unseen event is not on the by-design list, or the doc is stale

MA:ARCH
  Purpose:   every battle event the player should notice is heard and seen, and a new event cannot slip in with neither.
  Flow:      Core/Battle *.cs 'class X : BattleEvent' -> events(); App/Battle/BattleScreen*.cs Animate()'s case for it, and
             the methods that case calls -> reach() -> its cues, effects and words -> the table.
  Contracts: read from the code, never run. A visual is an effect, a mark or a moving token; words alone are listed as
             such, because a banner is not an effect.
  Files:     tools/event_coverage.py (this), docs/EVENT_COVERAGE.md (generated).
"""
# MA:PLAN events(), cases(), reach(), report(), main()
