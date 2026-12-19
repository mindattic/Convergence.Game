#!/usr/bin/env python3
"""Skill board capacity for the ability roster batches (GG-T3580).

Prints, per roster batch (docs/ABILITY_ROSTER.md 5.1-5.7), how many ability slots it needs (its new and
re-homed actives not yet on the board) and which slots it may use, under the capacity rule:

  * A slot is usable when it is Open, or an Ability node whose ability no class lists after the roster
    (every hero's final four plus its kept Passive/Reactive; enemy classes as they are today), and it is
    not on any Placed hero's Start path (a Start node is owned on joining, so repointing it would hand that
    hero the new ability). Cut heroes' paths do not count.
  * Exception: a hero's own retired Signature node (its Start node holding an ability it drops) may be
    repointed to that hero's own new active, which then becomes its Signature (GG-T3579 precedent).
  * An Ability node is freed by the batch that retires its last current hero holder; until then the
    holder still needs it. Open slots are free now.
  * Each batch takes the nearest usable slots first (route length through Passive nodes from the hero's
    Start path, the way the apply tickets extend paths); a batch never takes a slot a later batch frees.

Read-only. Usage: python tools/skillhex/capacity.py [--batch N] [--list] [--strict]
  --batch N   only print batch N's assignment detail (all batches are still simulated in order)
  --list      list every freeable node with the batch that frees it
  --strict    also keep nodes whose ability another content file names (items, tomes, quests...)
"""
import argparse
import json
import os
import re
import sys
from collections import Counter, defaultdict, deque

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.join(ROOT, 'tools'))
from ability_roster_check import parse_roster  # noqa: E402

CONTENT = os.path.join(ROOT, 'Assets', 'Convergence', 'Resources', 'Content')
DIRS = [(1, 0), (0, 1), (-1, 1), (-1, 0), (0, -1), (1, -1)]
FAR = 6  # a route longer than this many Passive steps is reported as far


def load(name):
    with open(os.path.join(CONTENT, name), encoding='utf-8-sig') as f:
        return json.load(f)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--batch', type=int)
    ap.add_argument('--list', action='store_true')
    ap.add_argument('--strict', action='store_true')
    args = ap.parse_args()

    board = load('skillhex.json')
    abilities = {a['Id']: a for a in load('abilities.json')}
    classes = {c['Id']: c for c in load('classes.json')}
    roster, batch_of, _ = parse_roster(open(os.path.join(ROOT, 'docs', 'ABILITY_ROSTER.md'), encoding='utf-8').read())
    nodes = {(n['Q'], n['R']): n for n in board['Nodes']}
    heroes = {h['Class']: h for h in board['Heroes'] if h.get('Class')}
    placed = {n['Ability']: p for p, n in nodes.items() if n['Kind'] == 'Ability'}
    kind = lambda a: abilities.get(a, {}).get('Kind')

    four = {h: [r['id'] for r in rows] for h, rows in roster.items()}
    applied = {h for h in four if h in classes and
               {x for x in classes[h].get('Abilities', []) if kind(x) in ('Skill', 'Spell')} == set(four[h])}
    now, final, enemy = defaultdict(set), defaultdict(set), defaultdict(set)
    for cid, c in classes.items():
        own = (c.get('Abilities') or []) + (c.get('DefaultLoadout') or [])
        if c.get('Team') != 'Hero':
            for a in own:
                enemy[a].add(cid)
            continue
        for a in own:
            now[a].add(cid)
        keep = [a for a in c.get('Abilities') or [] if kind(a) in ('Passive', 'Reactive')]
        for a in four.get(cid, own) + keep:
            final[a].add(cid)
    other = defaultdict(set)
    if args.strict:
        for f in sorted(os.listdir(CONTENT)):
            if f.endswith('.json') and f not in ('abilities.json', 'skillhex.json', 'classes.json'):
                for a in set(re.findall(r'"([a-z0-9_]+)"', open(os.path.join(CONTENT, f), encoding='utf-8').read())):
                    if a in abilities:
                        other[a].add(f)

    on_path = defaultdict(set)
    for c, h in heroes.items():
        if h.get('Status') == 'Placed':
            for p in h.get('Start') or []:
                on_path[tuple(p)].add(c)
    sig_node = {c: placed.get(h.get('Signature')) for c, h in heroes.items()}

    # Supply: slot -> (batch that frees it, reserved hero or None, why).
    supply = {}
    for p, n in nodes.items():
        if n['Kind'] == 'Open':
            if not on_path[p]:
                supply[p] = (0, None, 'Open')
            continue
        if n['Kind'] != 'Ability':
            continue
        a = n['Ability']
        if final[a] or enemy[a] or other[a]:
            continue
        frees = max([batch_of.get(c, 0) or 0 for c in now[a] if c not in applied] + [0])
        users = on_path[p]
        if not users:
            supply[p] = (frees, None, 'retired ' + a)
        elif len(users) == 1:
            (c,) = users
            if sig_node.get(c) == p:
                supply[p] = (max(frees, batch_of.get(c, 0)), c, f'retired Signature {a} of {c}')

    # Demand: per batch, roster actives with no node yet (new, and seeds/re-homed not on the board).
    demand = defaultdict(list)
    for h, ids in four.items():
        for a in ids:
            if a not in placed:
                demand[batch_of[h]].append((h, a))

    def dist_from(h):
        start = {tuple(p) for p in heroes[h].get('Start') or []}
        d = {p: 0 for p in start}
        dq = deque(start)
        while dq:
            p = dq.popleft()
            for e in DIRS:
                q = (p[0] + e[0], p[1] + e[1])
                if q in nodes and q not in d:
                    d[q] = d[p] + 1
                    if nodes[q]['Kind'] == 'Passive':
                        dq.append(q)
        return d

    print(f'board radius {board["Radius"]}: ' + ', '.join(f'{v} {k}' for k, v in Counter(n['Kind'] for n in nodes.values()).items()))
    gone = [(p, n['Ability']) for p, n in nodes.items() if n['Kind'] == 'Ability' and not final[n['Ability']]]
    print(f'Ability nodes no hero lists after the roster: {len(gone)}; kept for enemy classes: '
          f'{sum(1 for p, a in gone if enemy[a])}; on a Placed Start path: {sum(1 for p, a in gone if on_path[p])}; '
          f'usable: {len([v for v in supply.values() if v[2] != "Open"])}')
    print(f'roster: {len(applied)} heroes applied; usable now: {sum(1 for v in supply.values() if v[0] == 0)} '
          f'({sum(1 for v in supply.values() if v[0] == 0 and v[2] == "Open")} Open, rest freed Ability nodes)')
    if args.list:
        for p, (b, who, why) in sorted(supply.items(), key=lambda t: (t[1][0], t[0])):
            print(f'  {list(p)} frees at batch {b}' + (f' (only for {who})' if who else '') + f': {why}')

    used = set()
    total_short = 0
    print('\nbatch  demand  usable  assigned  far  short')
    detail = {}
    for b in range(1, 8):
        reqs = demand.get(b, [])
        avail = {p for p, (fb, who, _) in supply.items() if fb <= b and p not in used}
        cand = []
        dists = {}
        for h, a in reqs:
            if h not in heroes:
                continue
            d = dists.setdefault(h, dist_from(h))
            for p in avail:
                who = supply[p][1]
                if p in d and (who is None or who == h):
                    cand.append((d[p], h, a, p))
        cand.sort()
        got, rows = set(), []
        for d, h, a, p in cand:
            if (h, a) in got or p in used:
                continue
            got.add((h, a))
            used.add(p)
            rows.append((h, a, p, d))
        miss = [(h, a) for h, a in reqs if (h, a) not in got]
        far = sum(1 for r in rows if r[3] > FAR)
        total_short += len(miss)
        print(f'  5.{b}  {len(reqs):6}  {len(avail):6}  {len(rows):8}  {far:3}  {len(miss):5}')
        detail[b] = (rows, miss)
    for b in ([args.batch] if args.batch else []):
        rows, miss = detail.get(b, ([], []))
        print(f'\nbatch {b}: nearest usable slot per new active (route = Passive steps from the Start path)')
        for h, a, p, d in sorted(rows):
            print(f'  {h:14} {a:32} {list(p)}  route {d}' + ('  FAR' if d > FAR else '') + f'  {supply[p][2]}')
        for h, a in miss:
            print(f'  {h:14} {a:32} NO SLOT')
    print(f'\nshort overall: {total_short}' + ('' if not total_short else
          f' (an outer ring at radius {board["Radius"] + 1} adds {sum(1 for q in range(-board["Radius"] - 1, board["Radius"] + 2) for r in range(-board["Radius"] - 1, board["Radius"] + 2) if max(abs(q), abs(r), abs(q + r)) == board["Radius"] + 1 and (q - r) % 3 == 0)} Open slots)'))
    return 0


if __name__ == '__main__':
    sys.exit(main())
