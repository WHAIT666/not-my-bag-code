"""Not My Bag: uma ronda da versão base, escrita só a partir de MECANICAS.md e FORMATO.md.

Convenção para empates de tempo: primeiro os momentos do relógio (aviso, fecho, túneis,
travagem), depois as malas que acabam de abrir, depois os eventos da lista.
"""

OPEN_TIME = 2.0
SEAL_DELAY = 15.0
TUNNEL_LEN = 8.0
NOISE_GAP = 5.0
NOISE_MAX = 4
BAG_CAP = 3
MAX_TRIALS = 3
MIN_VOTES = 2
LOUD = ("shout", "laugh", "whistle", "knock")
EVENTS = ("open", "close", "take", "put", "pass", "noise", "ring", "leave")
FIELDS = ("t", "p", "bag", "obj", "to", "accept", "room")
NOT_FOUND = {"P": 2, "G": 4}
CONVICTED = {"P": 2, "G": 3}
INF = float("inf")


def _time(x, default=INF):
    """Segundos arredondados, para 10.1 + 2 ser igual a 12.1."""
    if isinstance(x, (int, float)):
        return round(float(x), 6) if abs(x) != INF else float(x)
    return default


def _event_name(e):
    """O FORMATO não diz em que campo vem o nome do evento: aceita qualquer um."""
    for key in ("type", "event", "ev", "e", "tipo", "evento", "action", "kind"):
        if e.get(key) in EVENTS:
            return e[key]
    for key, value in e.items():
        if key not in FIELDS and isinstance(value, str) and value in EVENTS:
            return value
    return None


def _is_corridor(room):
    return room.lower().startswith("cor")


def _draw(candidates, weights, number):
    total = sum(weights)
    acc = 0.0
    for cand, w in zip(candidates, weights):
        acc += w
        if acc / total > number:
            return cand
    return candidates[-1]


def ronda(cenario: dict) -> dict:
    players = list(cenario.get("players") or [])
    n = len(players)
    rooms = cenario.get("rooms") or {}
    noise_rule = bool(cenario.get("noise_rule", True))
    clock = cenario.get("clock") or {}
    t_notice = _time(clock.get("notice"))
    t_seal = _time(t_notice + SEAL_DELAY)
    t_brake = _time(clock.get("brake"))
    tunnels = [(s, _time(s + TUNNEL_LEN))
               for s in (_time(clock.get("tunnel1")), _time(clock.get("tunnel2")))]

    owner, size, trait, where = {}, {}, {}, {}
    objects = cenario.get("objects") or {}
    for p in players:
        o = objects.get(p)
        if o:
            oid = o["id"]
            owner[oid] = p
            size[oid] = o.get("size", "P")
            trait[oid] = o.get("trait", "normal")
            where[oid] = ("bag", p)

    present = set(players)
    opened_by = {}   # jogador -> [mala, instante em que fica aberta, já abriu?]
    stained = set()
    spent = {p: 0 for p in players}
    last_noise = {}
    before, after = {}, {}
    draws = cenario.get("draws") or {}
    sealed = None

    def held(p):
        for oid, loc in where.items():
            if loc == ("held", p):
                return oid
        return None

    def contents(bag):
        return [oid for oid, loc in where.items() if loc == ("bag", bag)]

    def touch(p, oid):
        if trait[oid] == "sujo":
            stained.add(p)

    def finish_openings(limit, inclusive):
        for p, st in opened_by.items():
            if not st[2] and (st[1] < limit or (inclusive and st[1] == limit)):
                st[2] = True
                for oid in contents(st[0]):
                    touch(p, oid)

    def bag_weights(cands, points):
        if not noise_rule:
            return [1.0] * len(cands)
        return [1.0 + points.get(rooms.get(b), 0) / 2.0 for b in cands]

    def add_point(room, t):
        points = before if t < t_notice else after
        points[room] = points.get(room, 0) + 1

    def noise_counts(room, t):
        return (noise_rule and isinstance(room, str) and room and not _is_corridor(room)
                and not any(s <= t < e for s, e in tunnels))

    notice_bag = None

    def do_notice():
        nonlocal notice_bag
        if players:
            number = draws.get("notice")
            notice_bag = _draw(players, bag_weights(players, before),
                               0.0 if number is None else number)

    def do_seal():
        nonlocal sealed
        finish_openings(t_seal, False)
        sealed = notice_bag
        for p in [p for p, st in opened_by.items() if st[0] == sealed]:
            del opened_by[p]

    pending = [(t_notice, do_notice), (t_seal, do_seal)]

    def advance(t):
        while pending and pending[0][0] <= t:
            pending.pop(0)[1]()
        finish_openings(t, True)

    events = [e for e in (cenario.get("events") or []) if isinstance(e, dict)]
    events.sort(key=lambda e: _time(e.get("t")))  # estável: a ordem da lista desempata
    for e in events:
        t = _time(e.get("t"))
        if t < 0:
            continue
        if t >= t_brake:
            break
        advance(t)
        kind = _event_name(e)

        if kind == "ring":
            if trait.get(e.get("obj")) == "barulhento" and noise_counts(e.get("room"), t):
                add_point(e["room"], t)
            continue

        p = e.get("p")
        if p not in present:
            continue
        st = opened_by.get(p)
        bag = st[0] if st and st[2] else None

        if kind == "open":
            target = e.get("bag")
            if target in spent and target != sealed and not (st and st[0] == target):
                opened_by[p] = [target, _time(t + OPEN_TIME), False]
        elif kind == "close":
            opened_by.pop(p, None)
        elif kind == "take":
            oid = e.get("obj")
            if bag is not None and held(p) is None and where.get(oid) == ("bag", bag):
                where[oid] = ("held", p)
                touch(p, oid)
        elif kind == "put":
            oid = held(p)
            if bag is not None and oid is not None and len(contents(bag)) < BAG_CAP:
                where[oid] = ("bag", bag)
        elif kind == "pass":
            to, oid = e.get("to"), held(p)
            if (oid is not None and e.get("accept") and to != p
                    and to in present and held(to) is None):
                where[oid] = ("held", to)
                touch(to, oid)
        elif kind == "noise":
            if (e.get("kind") in LOUD and noise_counts(e.get("room"), t)
                    and spent[p] < NOISE_MAX
                    and _time(t - last_noise.get(p, -INF)) >= NOISE_GAP):
                spent[p] += 1
                last_noise[p] = t
                add_point(e["room"], t)
        elif kind == "leave":
            oid = held(p)
            if oid is not None:
                where[oid] = ("bag", p)
            opened_by.pop(p, None)
            present.discard(p)

    # Travagem: o que acontecer até lá, sem contar o próprio instante.
    while pending and pending[0][0] <= t_brake:
        pending.pop(0)[1]()
    finish_openings(t_brake, False)
    if notice_bag is None:
        do_notice()

    # Inspeção.
    caught = [oid for oid, loc in where.items() if loc[0] == "held"]
    opened = [notice_bag] if players else []
    to_open = 3 if n >= 6 else 2
    numbers = list(draws.get("brake") or [])
    while len(opened) < n:
        if len(opened) >= to_open and (caught or any(contents(b) for b in opened)):
            break
        cands = [p for p in players if p not in opened]
        number = numbers.pop(0) if numbers else 0.0
        opened.append(_draw(cands, bag_weights(cands, after), number))

    found = [oid for oid, loc in where.items() if loc[0] == "held" or loc[1] in opened]
    order = cenario.get("order") or {}
    found.sort(key=lambda o: (-NOT_FOUND.get(size[o], 2), order.get(o, INF)))

    # Julgamentos.
    coins = {p: 0 for p in players}
    all_votes = cenario.get("votes") or {}
    trials = []
    for oid in found[:MAX_TRIALS]:
        guilty = owner[oid]
        ballots = all_votes.get(oid) or {}
        valid = {}
        for voter in players:
            target = ballots.get(voter)
            if voter not in present or target not in spent or target == voter:
                continue
            if n >= 4 and voter == guilty:
                continue
            valid[voter] = target
        tally = {}
        for target in valid.values():
            tally[target] = tally.get(target, 0) + 1
        convicted = None
        if len(valid) >= MIN_VOTES:
            top = max(tally.values())
            leaders = [p for p in players if tally.get(p) == top]
            if len(leaders) == 1:
                convicted = leaders[0]
        trials.append({"obj": oid, "against": where[oid][1], "convicted": convicted})

        for voter, target in valid.items():
            if target == guilty:
                coins[voter] += 1
            elif target == convicted and voter != guilty:
                coins[voter] -= 1
        if convicted == guilty:
            coins[guilty] -= CONVICTED.get(size[oid], 2)
        elif convicted is not None:
            coins[convicted] -= 1
            coins[guilty] += 1

    for oid in where:
        if oid not in found:
            coins[owner[oid]] += NOT_FOUND.get(size[oid], 2)

    factor = 2 if cenario.get("station") == cenario.get("stations") else 1
    coins = {p: (c * factor if p in present else 0) for p, c in coins.items()}

    return {
        "spent": spent,
        "points_before": before,
        "points_after": after,
        "notice_bag": notice_bag,
        "opened": opened,
        "final": {oid: "%s:%s" % loc for oid, loc in where.items()},
        "trials": trials,
        "untried": sorted(found[MAX_TRIALS:]),
        "stained": sorted(stained),
        "coins": coins,
    }
