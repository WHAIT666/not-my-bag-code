"""Not My Bag: uma ronda, programada só a partir de MECANICAS.md (v0.3) e FORMATO.md.

"§" refere-se às secções de MECANICAS.md e "R" às regras numeradas da secção 13.
"""
from fractions import Fraction

OPEN_TIME = 2
SEAL_DELAY = 15
TUNNEL_TIME = 8
NOISE_WAIT = 5
NOISE_MAX = 4
BAG_MAX = 3
TRIALS_MAX = 3
MIN_VOTES = 2
LOUD = ("shout", "laugh", "whistle", "knock")


def _exact(x):
    """Valor decimal exato: 10.1 + 2 tem de ser igual a 12.1."""
    return Fraction(str(x))


def _draw(candidates, rooms, points, number):
    weights = [1 + Fraction(points.get(rooms[c], 0), 2) for c in candidates]
    total = sum(weights)
    acc = Fraction(0)
    for c, w in zip(candidates, weights):
        acc += w
        if acc / total > number:
            return c
    return candidates[-1]


def ronda(cenario: dict) -> dict:
    players = list(cenario["players"])
    rooms = cenario["rooms"]
    n = len(players)
    noise_rule = cenario.get("noise_rule", True)

    owner, size, trait = {}, {}, {}
    bags = {p: [] for p in players}
    for p, o in cenario["objects"].items():
        owner[o["id"]] = p
        size[o["id"]] = o["size"]
        trait[o["id"]] = o["trait"]
        bags[p].append(o["id"])

    clock = cenario["clock"]
    t_notice = _exact(clock["notice"])
    t_seal = t_notice + SEAL_DELAY
    t_tunnel = _exact(clock["tunnel"])
    t_brake = _exact(clock["brake"])
    draws = cenario.get("draws", {})

    hand = {p: None for p in players}
    opened_bag = {p: None for p in players}
    opening = {p: None for p in players}  # (mala, instante em que fica aberta)
    left, stained = set(), set()
    spent = {p: 0 for p in players}
    last_counted = {}
    bag_rooms = {rooms[p] for p in players}
    before, after = {}, {}
    notice_bag = None
    sealed = None

    def dirty(obj):
        return trait[obj] == "sujo"

    def finish_openings(limit, inclusive):
        for p in players:
            if opening[p] is None:
                continue
            bag, ready = opening[p]
            if ready < limit or (inclusive and ready == limit):
                opening[p] = None
                opened_bag[p] = bag
                if any(dirty(o) for o in bags[bag]):
                    stained.add(p)

    def do_notice():
        nonlocal notice_bag
        notice_bag = _draw(players, rooms, before, _exact(draws.get("notice", 0)))

    def do_seal():
        nonlocal sealed
        finish_openings(t_seal, False)  # R4: no mesmo instante, o fecho ganha
        sealed = notice_bag
        for p in players:
            if opened_bag[p] == sealed:
                opened_bag[p] = None
            if opening[p] is not None and opening[p][0] == sealed:
                opening[p] = None

    def count_noise(t, room):
        """O barulho pode dar um ponto neste instante e nesta sala?"""
        return (noise_rule and room in bag_rooms
                and not t_tunnel <= t < t_tunnel + TUNNEL_TIME)

    def add_point(room):
        target = before if notice_bag is None else after
        target[room] = target.get(room, 0) + 1

    for ev in cenario.get("events", []):
        t = _exact(ev["t"])
        if t >= t_brake:  # R1 e R3
            break
        # R1: primeiro o relógio; R4: depois as malas que acabam de abrir.
        if notice_bag is None and t_notice <= t:
            do_notice()
        if sealed is None and t_seal <= t:
            do_seal()
        finish_openings(t, True)

        kind = ev["type"]
        if kind == "ring":
            if trait.get(ev["obj"]) == "barulhento" and count_noise(t, ev["room"]):
                add_point(ev["room"])
            continue

        p = ev["p"]
        if p not in hand or p in left:
            continue

        if kind == "open":
            bag = ev["bag"]
            if bag not in bags or bag == sealed or opened_bag[p] == bag:
                continue
            if opening[p] is not None and opening[p][0] == bag:
                continue
            opened_bag[p] = None
            opening[p] = (bag, t + OPEN_TIME)
        elif kind == "close":
            opened_bag[p] = None
            opening[p] = None
        elif kind == "take":
            bag, obj = opened_bag[p], ev["obj"]
            if bag is None or hand[p] is not None or obj not in bags[bag]:
                continue
            bags[bag].remove(obj)
            hand[p] = obj
            if dirty(obj):
                stained.add(p)
        elif kind == "put":
            bag = opened_bag[p]
            if bag is None or hand[p] is None or len(bags[bag]) >= BAG_MAX:
                continue
            bags[bag].append(hand[p])
            hand[p] = None
        elif kind == "pass":
            to, obj = ev["to"], hand[p]
            if (obj is None or not ev.get("accept") or to not in hand
                    or to in left or hand[to] is not None):
                continue
            hand[p] = None
            hand[to] = obj
            if dirty(obj):
                stained.add(to)
        elif kind == "noise":
            if (ev["kind"] in LOUD and count_noise(t, ev["room"])
                    and spent[p] < NOISE_MAX
                    and (p not in last_counted or t - last_counted[p] >= NOISE_WAIT)):
                spent[p] += 1
                last_counted[p] = t
                add_point(ev["room"])
        elif kind == "leave":
            left.add(p)
            opened_bag[p] = None
            opening[p] = None
            if hand[p] is not None:  # §10: mesmo selada ou cheia
                bags[p].append(hand[p])
                hand[p] = None

    # Relógio que falta até à travagem.
    if notice_bag is None:
        do_notice()
    if sealed is None and t_seal <= t_brake:
        do_seal()
    finish_openings(t_brake, False)  # R4: na travagem já não abre

    # Inspeção (§5)
    caught = {hand[p]: p for p in players if hand[p] is not None}
    opened = [notice_bag]
    minimum = 3 if n >= 6 else 2
    numbers = iter(draws.get("brake", []))
    while len(opened) < n:
        if len(opened) >= minimum and (caught or any(bags[b] for b in opened)):
            break
        rest = [p for p in players if p not in opened]
        opened.append(_draw(rest, rooms, after, _exact(next(numbers, 0))))

    final, against = {}, {}
    for obj, p in caught.items():
        final[obj] = "held:" + p
        against[obj] = p
    for b in players:
        for obj in bags[b]:
            final[obj] = "bag:" + b
            if b in opened:
                against[obj] = b

    # Julgamentos (§6)
    order = cenario.get("order", {})
    queue = sorted((o for o in owner if o in against),
                   key=lambda o: (0 if size[o] == "G" else 1, order.get(o, 0)))
    tried, untried = queue[:TRIALS_MAX], sorted(queue[TRIALS_MAX:])

    coins = {p: 0 for p in players}
    for obj, o in owner.items():
        if obj not in against:
            coins[o] += 4 if size[obj] == "G" else 2

    trials = []
    votes = cenario.get("votes", {})
    for obj in tried:
        o = owner[obj]
        cast = votes.get(obj) or {}
        valid = {}
        for v in players:
            target = cast.get(v)
            if v in left or target == v or target not in hand:
                continue
            if v == o and n >= 4:
                continue
            valid[v] = target
        tally = {}
        for target in valid.values():
            tally[target] = tally.get(target, 0) + 1
        convicted = None
        if len(valid) >= MIN_VOTES:
            top = max(tally.values())
            leaders = [p for p in tally if tally[p] == top]
            if len(leaders) == 1:
                convicted = leaders[0]
        trials.append({"obj": obj, "against": against[obj], "convicted": convicted})

        if convicted == o:
            coins[o] -= 3 if size[obj] == "G" else 2
        elif convicted is not None:
            coins[o] += 1
            coins[convicted] -= 1
        for v, target in valid.items():
            if v == o:
                continue
            if target == o:
                coins[v] += 1
            elif target == convicted:
                coins[v] -= 1

    factor = 2 if cenario["station"] == cenario["stations"] else 1
    coins = {p: 0 if p in left else c * factor for p, c in coins.items()}

    return {
        "spent": spent,
        "points_before": before,
        "points_after": after,
        "notice_bag": notice_bag,
        "opened": opened,
        "final": final,
        "trials": trials,
        "untried": untried,
        "stained": sorted(stained),
        "coins": coins,
    }
