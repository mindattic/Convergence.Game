"""GG-T3344: tests of tools/turn_modes.py's A/B helpers (the Wilson CI, the paired differences and the pass bands) on fixed
numbers. No soak is run.

    python -m unittest tools/tests/test_turn_modes_ab.py        (from the repo root)
"""

import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import turn_modes as tm  # noqa: E402

BAND = {b["id"]: b for b in tm.AB_BANDS}


def battle(stage, seed, win=True, turns=10, uses=5, pincer=70, damage=100, seconds=60.0):
    return {"stage": stage, "seed": seed, "attempt": 0, "win": win, "capped": False, "partyTurns": turns,
            "seconds": seconds, "abilityUses": uses, "pincerDamage": pincer, "foeDamage": damage}


class WilsonTests(unittest.TestCase):
    def test_known_interval(self):
        lo, hi = tm.wilson(15, 30)
        self.assertAlmostEqual(lo, 33.2, places=1)
        self.assertAlmostEqual(hi, 66.8, places=1)

    def test_all_wins_stays_inside_0_100(self):
        lo, hi = tm.wilson(30, 30)
        self.assertAlmostEqual(lo, 88.6, places=1)
        self.assertEqual(hi, 100.0)

    def test_no_runs_is_the_whole_range(self):
        self.assertEqual(tm.wilson(0, 0), (0.0, 100.0))


class MeanCiTests(unittest.TestCase):
    def test_t_interval(self):
        m, lo, hi = tm.mean_ci([1.0, 2.0, 3.0, 4.0, 5.0])
        self.assertEqual(m, 3.0)
        self.assertAlmostEqual(hi - m, 2.776 * (2.5 ** 0.5) / (5 ** 0.5), places=6)
        self.assertAlmostEqual(m - lo, hi - m, places=9)

    def test_empty_and_single(self):
        self.assertIsNone(tm.mean_ci([]))
        self.assertEqual(tm.mean_ci([4.0]), (4.0, 4.0, 4.0))


class PairedDiffTests(unittest.TestCase):
    def test_pairs_on_stage_seed_attempt_only(self):
        base = [battle("s", 1, turns=10), battle("s", 2, turns=12), battle("s", 3, turns=9)]
        arm = [battle("s", 1, turns=11), battle("s", 2, turns=10), battle("t", 3, turns=50)]
        self.assertEqual(tm.paired_diffs(base, arm, lambda b: b["partyTurns"]), [1, -2])

    def test_a_pair_without_a_value_is_left_out(self):
        base = [battle("s", 1, damage=0, pincer=0), battle("s", 2, pincer=50)]
        arm = [battle("s", 1, pincer=80), battle("s", 2, pincer=60)]
        self.assertEqual(tm.paired_diffs(base, arm, tm.pincer_pct), [10.0])


class BandTests(unittest.TestCase):
    def test_a_ability_use_up(self):
        base = [battle("s", i, uses=5) for i in range(1, 31)]  # 0.5 per party turn
        up = [battle("s", i, uses=8 + i % 2) for i in range(1, 31)]  # about 0.85
        flat = [battle("s", i, uses=4 + 2 * (i % 2)) for i in range(1, 31)]  # mean 0.5
        self.assertEqual(tm.verdict(tm.check_band(BAND["a"], base, up, [], [])), "PASS")
        self.assertEqual(tm.verdict(tm.check_band(BAND["a"], base, flat, [], [])), "FAIL")

    def test_b_pincers_win_early_stages(self):
        stages = BAND["b"]["stages"]
        base = [battle(st, i, win=i <= 27) for st in stages for i in range(1, 31)]  # 90%, CI low about 74%
        good = [battle(st, i, win=i <= 25, pincer=65) for st in stages for i in range(1, 31)]  # 83%
        low_pincer = [battle(st, i, pincer=55) for st in stages for i in range(1, 31)]
        losing = [battle(st, i, win=i <= 18, pincer=80) for st in stages for i in range(1, 31)]  # 60%
        self.assertEqual(tm.verdict(tm.check_band(BAND["b"], base, good, [], [])), "PASS")
        self.assertEqual(tm.verdict(tm.check_band(BAND["b"], base, low_pincer, [], [])), "FAIL")
        self.assertEqual(tm.verdict(tm.check_band(BAND["b"], base, losing, [], [])), "FAIL")

    def test_b_follows_a_stage_replacement(self):
        stages = ["greenvalley-02", "lanternroad-02", "desert-02"]
        base = [battle(st, 1) for st in stages]
        arm = [battle(st, 1, pincer=90) for st in stages]
        replaced = [{"was": "greenvalley-01", "now": "greenvalley-02", "region": "greenvalley", "boss": False}]
        self.assertEqual(tm.verdict(tm.check_band(BAND["b"], base, arm, [], [], replaced)), "PASS")
        self.assertEqual(tm.verdict(tm.check_band(BAND["b"], base, arm, [], [])), "NO DATA")

    def test_c_gate_stages_reward_preparing(self):
        def runs(wins):
            return [battle(st, i, win=i <= wins) for st in BAND["c"]["stages"] for i in range(1, 31)]
        base_on, base_off = runs(24), runs(21)  # base gap 10 points
        arm_on, arm_off = runs(24), runs(18)  # arm gap 20 points
        self.assertEqual(tm.verdict(tm.check_band(BAND["c"], base_on, arm_on, base_off, arm_off)), "PASS")
        self.assertEqual(tm.verdict(tm.check_band(BAND["c"], base_on, arm_on, base_off, runs(21))), "FAIL")  # arm gap 10
        self.assertEqual(tm.verdict(tm.check_band(BAND["c"], runs(30), arm_on, runs(21), arm_off)), "FAIL")  # base gap 30
        self.assertEqual(tm.verdict(tm.check_band(BAND["c"], base_on, arm_on, [], [])), "NO DATA")

    def test_d_battles_not_longer(self):
        base = [battle("s", i, turns=20) for i in range(1, 31)]
        ok = [battle("s", i, turns=22) for i in range(1, 31)]  # +10%
        long = [battle("s", i, turns=23) for i in range(1, 31)]  # +15%
        self.assertEqual(tm.verdict(tm.check_band(BAND["d"], base, ok, [], [])), "PASS")
        self.assertEqual(tm.verdict(tm.check_band(BAND["d"], base, long, [], [])), "FAIL")


if __name__ == "__main__":
    unittest.main()
