"""Read the *offered* cards, separately from what the player took or survived."""
from itertools import product
from statistics import median

WINDOW = 5


def opening(run, pool, plan):
    """First five own-colour standard choices in act 1, in the logged order."""
    offers = []
    for offer in run['offers']:
        floor, ids, pick = (offer[k] for k in ('floor', 'ids', 'pick'))
        assert 1 <= floor <= len(run['path'])
        if run['path'][floor - 1]['act'] != 1:
            continue
        if not ids or not all(i in pool and i[0] in 'CUR' for i in ids):
            continue
        assert not pick or pick in ids
        offers.append([floor, ids, pick])
        if len(offers) == WINDOW:
            break

    info = dict(choices=offers, eligible=len(offers) == WINDOW)
    if not info['eligible']:
        return info
    setup, payoff = set(plan['setup']), set(plan['payoff'])
    tagged = {k for _, ids, _ in offers for k in ids
              if run['plan'] in pool[k][4].split('/')}

    def test(keys):
        # Taking an in-route card at every useful opportunity never makes
        # either condition harder. A repeated id counts once for variety.
        picked = [k for k in keys if k in tagged]
        kinds = set(picked)
        pair = bool(kinds & setup and kinds & payoff)
        return pair, pair and len(picked) >= 4 and len(kinds) >= 3

    actual, actual_four = test(p for _, _, p in offers)
    possible, possible_four = False, False
    # Do not let two cards in the same reward screen count as two picks.
    alternatives = [sorted(set(ids) & tagged) or [''] for _, ids, _ in offers]
    for keys in product(*alternatives):
        pair, four = test(keys)
        possible |= pair
        possible_four |= four
        if possible_four:
            break
    assert not actual or possible
    assert not actual_four or possible_four
    return dict(**info, canPair=possible, pair=actual, canBuild=possible_four, four=actual_four)


def overview(rows):
    eligible = [r['draft'] for r in rows if r['draft']['eligible']]
    return dict(n=len(rows), eligible=len(eligible),
                **{key: sum(s[key] for s in eligible)
                   for key in ('canPair', 'pair', 'canBuild', 'four')})


def example(rows):
    """A real victory with a working archetype, near the median of its peers."""
    candidates = [r for r in rows if r['won'] and r['linkedBoss'] and r['solar']
                  and r['built'] and r['linkedCount'] >= 3 and r['draft'].get('pair')]
    if not candidates:
        return None
    fields = ['linked', 'turns', 'hp']
    centre = {k: median(r[k] for r in candidates) for k in fields}
    scales = {k: max(1, median(abs(r[k] - centre[k]) for r in candidates)) for k in fields}
    return min(candidates, key=lambda r: (
        sum(abs(r[k] - centre[k]) / scales[k] for k in fields), r['seed']))
