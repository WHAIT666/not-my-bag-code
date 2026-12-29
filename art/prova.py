"""The proof of the model line: a cube that must measure 1.00 m in Unity, and a suitcase with a lid that opens."""
from base import *
from primeira_cena import M, suitcase

reset(); m = M()
# The marker sits off centre on the front, so a swapped or mirrored axis shows.
export('prova', group('prova', [box('cube', (0, 0, .5), (1, 1, 1), m['walnut'], .02, segs=4), part('marker', [box('plate', (0, 0, 0), (.2, .012, .1), m['brass'], .004)], (.3, -.5, .8))]))
export('suitcase', suitcase(m))
