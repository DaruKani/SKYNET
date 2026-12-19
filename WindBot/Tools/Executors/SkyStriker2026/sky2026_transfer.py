"""Learn turn-two preferences from paired decisions, using only completed training orders."""
from collections import defaultdict
from itertools import product
from statistics import mean


def stable_across_decks(hands):
    # Dropping any one training deck must preserve both outcome metrics and
    # the minimum score improvement. Evaluation opponents are never inputs.
    by_deck = defaultdict(list)
    for opponent, wins, kills, gain in hands.values():
        by_deck[opponent].append((wins, kills, gain))
    if len(by_deck) < 2:
        return False
    totals = [sum(v) for v in zip(*(v[1:] for v in hands.values()))]
    for votes in by_deck.values():
        wins, kills, gain = (total - sum(column) for total, column in zip(totals, zip(*votes)))
        if wins < 0 or kills < 0 or wins + kills <= 0 or gain < .15 * (len(hands) - len(votes)):
            return False
    return True


# These are the public context fields already emitted and hashed by SkyPick.
# Keep phase, default choice, monster presence and both combo pieces fixed.
# Pool across back row, spell count, interaction and monster strength.
def context_key(context):
    site, phase, wall, _, link, raye, _, _, normal = context.split(".")
    return site, phase, wall != "clear", link, raye, normal


def contexts(key):
    site, phase, blocked, link, raye, normal = key
    for wall, back, spells, response in product(
            ("body", "wall") if blocked else ("clear",),
            ("back", "bare"), ("three", "low"), ("quiet", "reply")):
        yield ".".join((site, phase, wall, back, link, raye, spells, response, normal))


def observations(valid, command, score):
    protected = set()
    comparisons = []
    for row, index in valid.values():
        if row["otk"]:
            protected.update(s["ctx"] for s in row["steps"] if s["pick"] == s["offers"][0])
        if index < 0:
            continue
        # Compare only the immediate child: later exploratory choices cannot
        # be assumed available to a policy on a different hand.
        parent = valid[command(row["steps"][:index])][0]
        step = row["steps"][index]
        wins = int(row["result"] == "win") - int(parent["result"] == "win")
        kills = int(row["otk"]) - int(parent["otk"])
        comparisons.append((step["ctx"], step["pick"], wins, kills, score(row) - score(parent)))
    return protected, comparisons


def learn(samples):
    groups = defaultdict(dict)
    protected = set()
    adverse = set()
    positive = defaultdict(set)
    for seed, opponent, (safe, comparisons) in samples:
        protected.update(safe)
        hand = defaultdict(list)
        for ctx, pick, wins, kills, gain in comparisons:
            if wins < 0 or kills < 0:
                adverse.add((ctx, pick))
            key = context_key(ctx), pick
            if wins > 0 or kills > 0:
                positive[key].add(tuple(ctx.split(".")))
            hand[key].append((wins, kills, gain))
        for key, votes in hand.items():
            # Repeated decisions in a single order share one vote.
            groups[key][seed] = (opponent, *(mean(v) for v in zip(*votes)))
    ranked = []
    for (key, pick), hands in groups.items():
        if len(hands) < 6 or not stable_across_decks(hands):
            continue
        _, wins, kills, gains = zip(*hands.values())
        if (sum(wins) < 0 or sum(kills) < 0 or sum(wins) + sum(kills) <= 0
                or sum(w > 0 or k > 0 for w, k in zip(wins, kills)) < 2 or mean(gains) < .15):
            continue
        # Shrink noisy small groups towards the original choice.
        ranked.append((sum(gains) / (len(hands) + 6), key, pick, len(hands), sum(wins), sum(kills)))
    choices = {}
    report = []
    for strength, key, pick, count, wins, kills in sorted(ranked, reverse=True):
        expanded = []
        for ctx in contexts(key):
            # Only interpolate one public feature away from a successful
            # training choice. No unseen combination of multiple changes.
            fields = ctx.split(".")
            if not any(sum(a != b for a, b in zip(fields, example)) <= 1
                       for example in positive[key, pick]):
                continue
            if ctx not in protected and (ctx, pick) not in adverse and ctx not in choices:
                choices[ctx] = pick
                expanded.append(ctx)
        if expanded:
            site, phase, blocked, link, raye, normal = key
            report.append(dict(site=site, phase=phase, monsters=blocked, linkage=link, raye=raye,
                               default=int(normal), choice=pick, orders=count, winDelta=round(wins, 3),
                               otkDelta=round(kills, 3), score=round(strength, 4), contexts=expanded))
    return choices, report
