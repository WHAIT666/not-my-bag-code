"""Not My Bag: uma ronda (MECANICAS.md v0.2, versão base).

Convenções onde o texto é omisso estão marcadas com "AMB".
Só lê o cenário; nunca o altera.
"""

_EPS = 1e-9
_OPEN_TIME = 2.0
_SEAL_DELAY = 15.0
_TUNNEL_TIME = 8.0
_NOISE_COOLDOWN = 5.0
_NOISE_CAP = 4
_BAG_CAPACITY = 3
_LOUD = ("shout", "laugh", "whistle", "knock")
_SOUNDS = _LOUD + ("talk", "whisper", "step")
_EVENTS = ("open", "close", "take", "put", "pass", "noise", "ring", "leave")
_FIELDS = ("t", "p", "bag", "obj", "to", "accept", "room", "kind")


def _num(value, default=None):
    if isinstance(value, (int, float)) and not isinstance(value, bool):
        return value
    return default


def _draw(candidates, weight, number):
    """Primeiro candidato cuja soma acumulada / total passa o número sorteado."""
    total = sum(weight(c) for c in candidates)
    acc = 0.0
    for c in candidates:
        acc += weight(c)
        if acc / total > number:
            return c
    return candidates[-1]  # AMB: número >= 1


def ronda(cenario: dict) -> dict:
    players = list(cenario.get("players") or [])
    n = len(players)  # conta o número do Embarque
    rooms = cenario.get("rooms") or {}
    objects = cenario.get("objects") or {}
    clock = cenario.get("clock") or {}
    draws = cenario.get("draws") or {}
    order = cenario.get("order") or {}
    votes = cenario.get("votes") or {}
    noise_rule = bool(cenario.get("noise_rule", True))

    info = {}   # obj -> (dono, tamanho, característica)
    where = {}  # obj -> ("bag"|"held", jogador)
    for owner, data in objects.items():
        oid = data.get("id")
        info[oid] = (owner, data.get("size"), data.get("trait"))
        where[oid] = ("bag", owner)

    notice_t = _num(clock.get("notice"), 30.0)
    brake_t = _num(clock.get("brake"), 85.0)
    seal_t = notice_t + _SEAL_DELAY
    tunnels = [s for s in (_num(clock.get("tunnel1")), _num(clock.get("tunnel2")))
               if s is not None]

    present = set(players)
    bag_open = {}  # jogador -> (mala, instante em que fica aberta, já aberta)
    stained = set()
    spent = {p: 0 for p in players}
    last_point = {}
    points = {}
    points_before = {}
    notice_bag = None
    sealed = None

    def held_by(p):
        for oid, loc in where.items():
            if loc == ("held", p):
                return oid
        return None

    def in_bag(bag):
        return [oid for oid, loc in where.items() if loc == ("bag", bag)]

    def stain_if_dirty(oid, p):
        if info[oid][2] == "sujo":
            stained.add(p)

    def finish_opens(now):
        for p, (bag, ready, done) in list(bag_open.items()):
            if not done and ready <= now + _EPS:
                bag_open[p] = (bag, ready, True)
                # AMB: mancha quando a abertura acaba, não quando começa
                for oid in in_bag(bag):
                    stain_if_dirty(oid, p)

    def weight(bag):
        pts = points.get(rooms.get(bag), 0) if noise_rule else 0
        return 1 + pts / 2.0

    def do_notice():
        nonlocal notice_bag, points_before, points
        points_before = dict(points)
        if players:
            notice_bag = _draw(players, weight, _num(draws.get("notice"), 0.0))
        points = {}

    def do_seal():
        nonlocal sealed
        finish_opens(seal_t)
        sealed = notice_bag
        for p in [p for p, st in bag_open.items() if st[0] == sealed]:
            del bag_open[p]

    moments = [(notice_t, 0, do_notice), (seal_t, 1, do_seal)]

    def run_moments(now):
        # AMB: um momento do relógio acontece antes dos eventos com o mesmo t
        while moments and moments[0][0] <= now + _EPS:
            moments.pop(0)[2]()

    def add_point(room):
        points[room] = points.get(room, 0) + 1

    events = [e for e in (cenario.get("events") or [])
              if isinstance(e, dict) and _num(e.get("t")) is not None]
    events.sort(key=lambda e: e["t"])  # estável

    for ev in events:
        t = ev["t"]
        if t < 0 or t >= brake_t - _EPS:  # AMB: t == travagem já não conta
            continue
        run_moments(t)
        finish_opens(t)
        # AMB: o formato não diz o nome do campo com o tipo de evento
        kind = next((ev[k] for k in ("type", "e", "ev", "event", "evento",
                                     "action", "kind") if k in ev), None)
        if kind not in _EVENTS + _SOUNDS:  # outro nome de campo
            kind = next((v for k, v in ev.items()
                         if k not in _FIELDS and v in _EVENTS), kind)
        if kind in _SOUNDS:
            kind = "noise"
        in_tunnel = any(s - _EPS <= t < s + _TUNNEL_TIME - _EPS for s in tunnels)

        if kind == "ring":
            oid = ev.get("obj")
            room = ev.get("room")
            # AMB: confia-se na sala e no ritmo dados pelo evento
            if (noise_rule and not in_tunnel and isinstance(room, str)
                    and oid in info and info[oid][2] == "barulhento"):
                add_point(room)
            continue

        p = ev.get("p")
        if p not in present:
            continue

        if kind == "open":
            bag = ev.get("bag")
            if bag not in players or bag == sealed:
                continue
            if p in bag_open and bag_open[p][0] == bag:
                continue  # AMB: reabrir a mesma não reinicia os 2 s
            bag_open[p] = (bag, t + _OPEN_TIME, False)  # fecha a anterior
        elif kind == "close":
            bag_open.pop(p, None)
        elif kind == "take":
            oid = ev.get("obj")
            st = bag_open.get(p)
            if st and st[2] and held_by(p) is None and where.get(oid) == ("bag", st[0]):
                where[oid] = ("held", p)
                stain_if_dirty(oid, p)
        elif kind == "put":
            oid = held_by(p)
            st = bag_open.get(p)
            if oid is not None and st and st[2] and len(in_bag(st[0])) < _BAG_CAPACITY:
                where[oid] = ("bag", st[0])
        elif kind == "pass":
            to = ev.get("to")
            oid = held_by(p)
            if (oid is not None and to != p and to in present
                    and ev.get("accept") is True and held_by(to) is None):
                where[oid] = ("held", to)
                stain_if_dirty(oid, to)
        elif kind == "noise":
            what = ev.get("kind")
            if what not in _LOUD:
                what = ev.get("type", what)
            room = ev.get("room")
            if (not noise_rule or in_tunnel or what not in _LOUD
                    or not isinstance(room, str)):
                continue
            if spent[p] >= _NOISE_CAP:
                continue
            if p in last_point and t - last_point[p] < _NOISE_COOLDOWN - _EPS:
                continue
            spent[p] += 1
            last_point[p] = t
            add_point(room)
        elif kind == "leave":
            oid = held_by(p)
            if oid is not None:
                where[oid] = ("bag", p)  # mesmo selada ou cheia
            bag_open.pop(p, None)
            present.discard(p)

    # Travagem
    run_moments(brake_t)
    finish_opens(brake_t)
    if moments:  # relógio estranho: travagem antes do aviso
        if moments[0][1] == 0:
            moments.pop(0)[2]()
    points_after = dict(points)

    brake_draws = list(draws.get("brake") or [])
    opened = [notice_bag] if notice_bag is not None else []
    caught = any(loc[0] == "held" for loc in where.values())

    def found_in_opened():
        return any(loc[0] == "bag" and loc[1] in opened for loc in where.values())

    planned = 3 if n >= 6 else 2  # AMB: com 3 jogadores abre 2
    used = 0
    while True:
        left = [b for b in players if b not in opened]
        if not left:
            break
        if len(opened) >= planned and (caught or found_in_opened()):
            break
        # AMB: se faltarem números sorteados, usa-se 0
        number = _num(brake_draws[used], 0.0) if used < len(brake_draws) else 0.0
        used += 1
        opened.append(_draw(left, weight, number))

    # Julgamentos
    found = [oid for oid, loc in where.items()
             if loc[0] == "held" or loc[1] in opened]

    def value_key(oid):
        # AMB: grandes valem mais que pequenos
        return (0 if info[oid][1] == "G" else 1,
                _num(order.get(oid), float("inf")), str(oid))

    found.sort(key=value_key)
    coins = {p: 0 for p in players}

    def pay(p, amount):
        if p in present:  # quem saiu não ganha nem perde
            coins[p] += amount

    for oid, (owner, size, _) in info.items():
        if oid not in found:
            pay(owner, 4 if size == "G" else 2)

    trials = []
    for oid in found[:3]:
        owner, size, _ = info[oid]
        cast = votes.get(oid) or {}
        valid = {}
        for voter in players:
            target = cast.get(voter)
            if (voter in present and target in players and target != voter
                    and not (voter == owner and n >= 4)):
                valid[voter] = target
        tally = {}
        for target in valid.values():
            tally[target] = tally.get(target, 0) + 1
        convicted = None
        if len(valid) >= 2:  # AMB: o voto do dono (4+) e os ilegais não contam para os 2
            top = max(tally.values())
            leaders = [c for c, v in tally.items() if v == top]
            if len(leaders) == 1:
                convicted = leaders[0]
        for voter, target in valid.items():
            if target == owner:
                pay(voter, 1)
        if convicted is not None:
            if convicted == owner:
                pay(owner, -3 if size == "G" else -2)
            else:
                pay(convicted, -1)
                pay(owner, 1)
                for voter, target in valid.items():
                    if target == convicted and not (n == 3 and voter == owner):
                        pay(voter, -1)
        trials.append({"obj": oid, "against": where[oid][1], "convicted": convicted})

    station = _num(cenario.get("station"), 1)
    stations = _num(cenario.get("stations"), 5)
    if station >= stations:
        coins = {p: 2 * c for p, c in coins.items()}

    return {
        "spent": spent,
        "points_before": points_before,
        "points_after": points_after,
        "notice_bag": notice_bag,
        "opened": opened,
        "final": {oid: "%s:%s" % loc for oid, loc in where.items()},
        "trials": trials,
        "untried": sorted(found[3:], key=str),
        "stained": sorted(stained, key=str),
        "coins": coins,
    }
