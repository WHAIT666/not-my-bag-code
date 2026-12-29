"""Not My Bag: uma ronda, versão base (MECANICAS.md 0.3 + FORMATO.md)."""

from fractions import Fraction

_LOUD = ("shout", "laugh", "whistle", "knock")


def _num(x):
    """Tempo ou sorteio em aritmética exata (0.1 é um décimo)."""
    return Fraction(str(x))


def ronda(cenario: dict) -> dict:
    players = list(cenario["players"])
    n = len(players)
    rooms = cenario["rooms"]
    bag_rooms = {rooms[p] for p in players}
    rule = bool(cenario.get("noise_rule", True))
    clock = cenario["clock"]
    notice = _num(clock["notice"])
    seal = notice + 15
    tunnel = _num(clock["tunnel"])
    brake = _num(clock["brake"])
    draws = cenario.get("draws") or {}

    info = {}                                  # id -> (dono, tamanho, traço)
    bags = {p: [] for p in players}
    for owner, o in (cenario.get("objects") or {}).items():
        info[o["id"]] = (owner, o["size"], o["trait"])
        bags[owner].append(o["id"])

    hand = {p: None for p in players}
    opened_by = {p: None for p in players}     # mala já aberta
    opening = {p: None for p in players}       # (mala, instante em que abre)
    left = set()
    stained = set()
    spent = {p: 0 for p in players}
    last_counted = {}
    before, after = {}, {}
    notice_bag = None
    sealed = None

    def touch(p, obj):
        if info[obj][2] == "sujo":
            stained.add(p)

    def draw(value, points, exclude):
        cands = [p for p in players if p not in exclude]
        weights = [1 + Fraction(points.get(rooms[p], 0), 2) for p in cands]
        total = sum(weights)
        r = _num(value)
        acc = Fraction(0)
        for p, w in zip(cands, weights):
            acc += w
            if acc / total > r:
                return p
        return cands[-1]

    def do_notice():
        nonlocal notice_bag
        notice_bag = draw(draws.get("notice", 0), before, ())

    def do_seal():
        nonlocal sealed
        sealed = notice_bag
        for p in players:
            if opened_by[p] == sealed:
                opened_by[p] = None
            if opening[p] is not None and opening[p][0] == sealed:
                opening[p] = None

    moments = [(notice, do_notice), (seal, do_seal)]

    def advance(t):
        """Momentos do relógio e aberturas acabadas até t, inclusive."""
        while True:
            nxt_clock = moments[0][0] if moments else None
            ends = [o[1] for o in opening.values() if o is not None and o[1] < brake]
            nxt_open = min(ends) if ends else None
            if nxt_clock is not None and nxt_clock <= t and (nxt_open is None or nxt_clock <= nxt_open):
                moments.pop(0)[1]()
            elif nxt_open is not None and nxt_open <= t:
                for p in players:
                    if opening[p] is not None and opening[p][1] == nxt_open:
                        bag = opening[p][0]
                        opening[p] = None
                        opened_by[p] = bag
                        for obj in bags[bag]:
                            touch(p, obj)
            else:
                return

    def add_point(room, t):
        pts = before if t < notice else after
        pts[room] = pts.get(room, 0) + 1

    def audible(room, t):
        return rule and room in bag_rooms and not (tunnel <= t < tunnel + 8)

    def apply(ev, t):
        kind = ev["type"]
        if kind == "ring":
            obj = ev.get("obj")
            if obj in info and info[obj][2] == "barulhento" and audible(ev.get("room"), t):
                add_point(ev["room"], t)
            return
        p = ev.get("p")
        if p not in hand or p in left:
            return
        if kind == "open":
            bag = ev.get("bag")
            if bag not in bags or bag == sealed:
                return
            if opened_by[p] == bag or (opening[p] is not None and opening[p][0] == bag):
                return
            opened_by[p] = None
            opening[p] = (bag, t + 2)
        elif kind == "close":
            opened_by[p] = None
            opening[p] = None
        elif kind == "take":
            bag, obj = opened_by[p], ev.get("obj")
            if bag is not None and hand[p] is None and obj in bags[bag]:
                bags[bag].remove(obj)
                hand[p] = obj
                touch(p, obj)
        elif kind == "put":
            bag = opened_by[p]
            if bag is not None and hand[p] is not None and len(bags[bag]) < 3:
                bags[bag].append(hand[p])
                hand[p] = None
        elif kind == "pass":
            to = ev.get("to")
            if (ev.get("accept") and hand[p] is not None and to in hand
                    and to != p and to not in left and hand[to] is None):
                hand[to], hand[p] = hand[p], None
                touch(to, hand[to])
        elif kind == "noise":
            room = ev.get("room")
            if (ev.get("kind") in _LOUD and audible(room, t) and spent[p] < 4
                    and (p not in last_counted or t - last_counted[p] >= 5)):
                spent[p] += 1
                last_counted[p] = t
                add_point(room, t)
        elif kind == "leave":
            leave(p)

    def leave(p):
        left.add(p)
        opened_by[p] = None
        opening[p] = None
        if hand[p] is not None:
            bags[p].append(hand[p])
            hand[p] = None

    events = sorted(cenario.get("events") or [], key=lambda e: _num(e["t"]))
    for ev in events:
        t = _num(ev["t"])
        if t >= brake:                        # nada acontece na travagem ou depois
            continue
        advance(t)
        apply(ev, t)
    advance(brake)

    # Travagem: quem tem um objeto é apanhado com ele.
    # Inspeção
    opened = [notice_bag]
    brake_draws = list(draws.get("brake") or [])
    used = 0

    def open_next():
        nonlocal used
        value = brake_draws[used] if used < len(brake_draws) else 0
        used += 1
        opened.append(draw(value, after, opened))

    for _ in range(2 if n >= 6 else 1):
        if len(opened) < n:
            open_next()
    caught = any(hand[p] is not None for p in players)
    while not caught and not any(bags[b] for b in opened) and len(opened) < n:
        open_next()

    final, found = {}, {}
    for p in players:
        for obj in bags[p]:
            final[obj] = "bag:" + p
            if p in opened:
                found[obj] = p
        if hand[p] is not None:
            final[hand[p]] = "held:" + p
            found[hand[p]] = p

    order = cenario.get("order") or {}
    queue = sorted(found, key=lambda o: (0 if info[o][1] == "G" else 1,
                                         order.get(o, 0), o))

    coins = {p: 0 for p in players}
    for obj, (owner, size, _) in info.items():
        if obj not in found:
            coins[owner] += 4 if size == "G" else 2

    trials = []
    all_votes = cenario.get("votes") or {}
    for obj in queue[:3]:
        owner, size, _ = info[obj]
        cast = all_votes.get(obj) or {}
        valid = {}
        for voter in players:
            target = cast.get(voter)
            if voter in left or target not in coins or target == voter:
                continue
            if voter == owner and n >= 4:
                continue
            valid[voter] = target
        tally = {}
        for target in valid.values():
            tally[target] = tally.get(target, 0) + 1
        convicted = None
        if len(valid) >= 2:
            top = max(tally.values())
            winners = [p for p in tally if tally[p] == top]
            if len(winners) == 1:
                convicted = winners[0]
        trials.append({"obj": obj, "against": found[obj], "convicted": convicted})

        for voter, target in valid.items():
            if target == owner:
                coins[voter] += 1
        if convicted == owner:
            coins[owner] -= 3 if size == "G" else 2
        elif convicted is not None:
            coins[owner] += 1
            coins[convicted] -= 1
            for voter, target in valid.items():
                if target == convicted and not (n == 3 and voter == owner):
                    coins[voter] -= 1

    factor = 2 if cenario.get("station") == cenario.get("stations") else 1
    for p in players:
        coins[p] = 0 if p in left else coins[p] * factor

    return {
        "spent": spent,
        "points_before": {r: v for r, v in before.items() if v > 0},
        "points_after": {r: v for r, v in after.items() if v > 0},
        "notice_bag": notice_bag,
        "opened": opened,
        "final": final,
        "trials": trials,
        "untried": sorted(queue[3:]),
        "stained": sorted(stained),
        "coins": coins,
    }
