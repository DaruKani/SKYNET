"""Learn public decision preferences from completed, paired training orders."""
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


def nearby(ctx, pick):
    # For searches, only vary one field. Never cross a timing, goal, board
    # occupancy or default. Keep possession of either card in the trade fixed.
    fields = ctx.split(".")
    site, phase, _, _, _, _, _, _, normal = fields
    if (site not in ("zero", "engage", "adaptControl", "adaptRebuild", "adaptBreakBoard")
            or phase != "main" and not phase.startswith(("ownMain1", "ownMain2"))
            or phase.endswith(("Survive", "Finish"))):
        return
    yield ctx
    for i, options, card in ((2, ("body", "wall"), None), (3, ("back", "bare"), None),
                             (4, ("link", "none"), 9726840), (5, ("raye", "other"), 26077387),
                             (6, ("three", "low"), None), (7, ("quiet", "reply"), None)):
        if fields[i] in options and (not card or card not in (int(normal), pick)):
            yield ".".join(fields[:i] + [options[1 - options.index(fields[i])]] + fields[i + 1:])


def learn(samples, probes=None):
    groups = defaultdict(dict)
    local = defaultdict(dict)
    examples = defaultdict(set)
    direct = defaultdict(set)
    protected = set()
    adverse = set()
    positive = defaultdict(set)
    for seed, opponent, (safe, comparisons) in samples:
        protected.update(safe)
        hand = defaultdict(list)
        neighbors = defaultdict(list)
        for ctx, pick, wins, kills, gain in comparisons:
            if wins < 0 or kills < 0:
                adverse.add((ctx, pick))
            key = context_key(ctx), pick
            if wins > 0 or kills > 0:
                positive[key].add(tuple(ctx.split(".")))
                direct[ctx, pick].add(opponent)
            hand[key].append((wins, kills, gain))
            for target in nearby(ctx, pick):
                neighbors[target, pick].append((wins, kills, gain))
                examples[target, pick].add(ctx)
        for key, votes in hand.items():
            # Repeated decisions in a single order share one vote.
            groups[key][seed] = (opponent, *(mean(v) for v in zip(*votes)))
        for key, votes in neighbors.items():
            local[key][seed] = (opponent, *(mean(v) for v in zip(*votes)))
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
    # A group can hide different results across board states. For a remaining
    # context require independent wins or kills near that exact decision.
    candidates = []
    for (ctx, pick), hands in local.items():
        if (ctx in choices or ctx in protected or (ctx, pick) in adverse or len(hands) < 4
                or len(examples[ctx, pick]) < 2 or not stable_across_decks(hands)):
            continue
        opponents, wins, kills, gains = zip(*hands.values())
        if (len({d for d, w, k in zip(opponents, wins, kills) if w > 0 or k > 0}) < 2
                or min(wins) < 0 or min(kills) < 0):
            continue
        candidates.append((sum(gains) / (len(hands) + 6), ctx, pick, len(hands), sum(wins), sum(kills)))
    if probes is None:
        probes = {}
    for strength, ctx, pick, count, wins, kills in sorted(candidates, reverse=True):
        if ctx in choices:
            continue
        # A similar board only nominates an experiment. Require direct gains
        # against two decks in this context before adding a new search rule.
        if len(direct[ctx, pick]) < 2:
            probes.setdefault(ctx, pick)
            continue
        probes.pop(ctx, None)
        choices[ctx] = pick
        site, phase, blocked, link, raye, normal = context_key(ctx)
        report.append(dict(site=site, phase=phase, monsters=blocked, linkage=link, raye=raye,
                           default=int(normal), choice=pick, orders=count, winDelta=round(wins, 3),
                           otkDelta=round(kills, 3), score=round(strength, 4), contexts=[ctx],
                           method="neighbor"))
    # Sparse wins on opponent or follow-up turns are worth repeating on
    # independent orders. These hints are never part of the exported policy.
    for (ctx, pick), opponents in sorted(direct.items()):
        if (opponents and ctx.split(".")[1].startswith(("own", "foe"))
                and ctx not in protected and ctx not in choices and (ctx, pick) not in adverse):
            probes.setdefault(ctx, pick)
    return choices, report
