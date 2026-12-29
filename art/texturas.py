"""Draws every shared texture from numbers. A texture only multiplies the palette colour, and its alpha is the shine.
Grain runs along U. Everything wraps around, because the noise is built in the frequency domain."""
import struct, zlib
import numpy as np
from base import ART, save

MEAN = .6  # Average brightness of each colour texture; ArtImport.cs divides the palette colour by it.

def noise(n, seed, along=1, across=1, power=1.6, low=1):
    """Tileable noise, mean 0 and deviation 1. A larger 'across' than 'along' gives streaks along U."""
    f = np.fft.fftfreq(n) * n
    r = np.hypot(f[None, :] * along, f[:, None] * across)
    a = np.where(r >= low, 1 / np.maximum(r, 1e-6) ** power, 0)
    x = np.fft.ifft2(np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n))) * a).real
    return (x - x.mean()) / x.std()

def cells(n, count, seed):
    """Distance to the border between cells, 0 at the border, for a wrapped jittered grid."""
    p = np.random.default_rng(seed).random((count, count, 2)) * .9
    g = (np.arange(n) + .5) * count / n
    x, y = np.meshgrid(g, g); cx, cy = x.astype(int), y.astype(int)
    d = np.stack([np.hypot(cx + i + p[(cy + j) % count, (cx + i) % count, 0] - x, cy + j + p[(cy + j) % count, (cx + i) % count, 1] - y)
                  for i in (-2, -1, 0, 1, 2) for j in (-2, -1, 0, 1, 2)])
    d.partition(1, axis=0); return d[1] - d[0]

def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return np.asarray(a)[None, None] * (1 - t[..., None]) + np.asarray(b)[None, None] * t[..., None]

def png(path, px):
    """Own writer: Blender's adds a date."""
    h, w, c = px.shape
    d = px.copy(); d[:, 1:] -= px[:, :-1]
    raw = np.concatenate([np.ones((h, 1), np.uint8), d.reshape(h, -1)], 1).tobytes()
    part = lambda k, b: struct.pack('>I', len(b)) + k + b + struct.pack('>I', zlib.crc32(k + b))
    save(path, b'\x89PNG\r\n\x1a\n' + part(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6 if c == 4 else 2, 0, 0, 0)) + part(b'IDAT', zlib.compress(raw, 9)) + part(b'IEND', b''))

def write(name, colour, shine, height):
    colour = colour * (MEAN / colour.mean())
    colour = np.clip(colour, 0, 1); s = np.where(colour <= .0031308, colour * 12.92, 1.055 * colour ** (1 / 2.4) - .055)
    byte = lambda x: np.round(np.clip(x, 0, 1) * 255).astype(np.uint8)
    png(ART / f'Textures/{name}.png', byte(np.dstack([s, shine])))
    # Rows go down and V goes up, so the slope along V changes sign.
    v = np.dstack([np.roll(height, 1, 1) - np.roll(height, -1, 1), np.roll(height, -1, 0) - np.roll(height, 1, 0), np.ones_like(height)])
    png(ART / f'Textures/{name}_n.png', byte(v / np.linalg.norm(v, axis=2, keepdims=True) * .5 + .5))

def wood(n=1024):
    y = np.arange(n)[:, None] / n
    # The long, slow warp folds the rings into the tongues of a sawn board. Two sizes of ring keep it from looking ruled.
    warp = noise(n, 1, 7, 1, 2.3) * 1.5 + noise(n, 2, 30, 1, 1.4, 4) * .10
    ring = lambda k, a: step((y * k + warp * a) % 1, .15, .9) * (1 - step((y * k + warp * a) % 1, .92, 1))
    strong = .35 + .65 * step(noise(n, 6, 8, 1, 1.4), -1.2, 1.4)
    late = np.clip(ring(9, 1.6) * .62 + ring(31, 4.1) * .38, 0, 1) * strong
    fibre = noise(n, 3, 40, 1, .6, 24); pore = step(noise(n, 4, 12, 1, .35, 60), 1.3, 2.3); cloud = noise(n, 5, 2, 1, 1.8)
    c = mix((1, 1, 1), (.40, .29, .22), late * .85) * (1 + fibre * .10 + cloud * .10)[..., None] * (1 - pore * .45)[..., None]
    write('wood', c, .95 - pore * .4 - step(cloud, .2, 2.2) * .35 - late * .06 + fibre * .03, -pore * .8 + fibre * .14)

def carved(n=512):
    """Wood under a coat of paint, for faces: enough grain to be wood, and too little to hide a mouth."""
    y = np.arange(n)[:, None] / n; warp = noise(n, 81, 6, 1, 2.3) * 1.2; ring = step((y * 7 + warp) % 1, .2, .85) * (1 - step((y * 7 + warp) % 1, .88, 1)); fibre = noise(n, 82, 30, 1, .8, 12); cloud = noise(n, 83, 1, 1, 1.9)
    write('carved', mix((1, 1, 1), (.74, .62, .52), ring * .62) * (1 + fibre * .035 + cloud * .05)[..., None], .85 - ring * .06 - step(cloud, .2, 2.2) * .2, fibre * .2 - ring * .15)

def paint(n=512):
    stroke = noise(n, 11, 18, 1, .9, 6); cloud = noise(n, 12, 1, 1, 1.9); chip = step(noise(n, 13, 1, 1, 1.25, 5), 2.35, 2.7)
    c = np.ones((n, n, 3)) * (1 + stroke * .045 + cloud * .10)[..., None] * (1 - chip * .45)[..., None]
    write('paint', c, .85 + stroke * .05 - step(cloud, 0, 2) * .3 - chip * .5, stroke * .22 - chip * 1.4)

def leather(n=1024):
    e = cells(n, 84, 21); crease = 1 - step(e, .02, .34); fold = step(np.abs(noise(n, 22, 1, 1, 1.7, 3)), .0, .10); cloud = noise(n, 23, 1, 1, 1.9); scuff = step(noise(n, 24, 5, 1, 1.1, 6), 1.7, 2.8)
    c = mix((1, 1, 1), (.42, .33, .27), crease * .7) * (1 + np.tanh(cloud) * .34)[..., None] * (.72 + .28 * fold)[..., None]
    c = c + (np.array((1.5, 1.4, 1.25)) - c) * (scuff * .45)[..., None]
    write('leather', c, .95 - crease * .45 - step(cloud, 0, 2.2) * .3 - scuff * .35, -crease * 1.5 + fold * .7 + noise(n, 25, 1, 1, .8, 40) * .05)

def cloth(n=512, threads=48):
    g = np.arange(n) / n * threads; x, y = np.meshgrid(g, g)
    over = (x.astype(int) + y.astype(int)) % 2; rx, ry = np.abs(np.sin(np.pi * x)), np.abs(np.sin(np.pi * y))
    h = np.where(over, ry * (.55 + .45 * rx), rx * (.55 + .45 * ry)); fuzz = noise(n, 31, 1, 1, .3, 30); slub = noise(n, 32, 30, 1, .8, 3) + noise(n, 33, 1, 30, .8, 3)
    write('cloth', np.ones((n, n, 3)) * ((.45 + .55 * h) * (1 + fuzz * .07 + slub * .07))[..., None], .5 + .4 * h, h * 1.3 + fuzz * .12)

def velvet(n=512):
    pile = noise(n, 41, 1, 1, .5, 25); brush = noise(n, 42, 1, 2.5, 1.7, 2)
    write('velvet', np.ones((n, n, 3)) * (1 + pile * .10 + np.tanh(brush) * .28)[..., None], .7 + np.tanh(brush) * .25, pile * .22 + brush * .1)

def plaster(n=512):
    lump = noise(n, 51, 1, 1, 1.5, 4); grit = noise(n, 52, 1, 1, .6, 30); cloud = noise(n, 53)
    write('plaster', np.ones((n, n, 3)) * (1 + lump * .05 + grit * .03 + cloud * .06)[..., None], .75 + lump * .08, lump * .9 + grit * .14)

def paper(n=512):
    fibre = noise(n, 61, 5, 1, .7, 12) + noise(n, 62, 1, 5, .7, 12); stain = step(noise(n, 63, 1, 1, 1.8), .5, 2.2)
    write('paper', mix((1, 1, 1), (.72, .56, .38), stain * .75) * (1 + fibre * .035)[..., None], .7 + fibre * .05, fibre * .14 + noise(n, 64, 1, 1, 1.6, 3) * .3)

def metal(n=512):
    cloud = noise(n, 71, 1, 1, 1.5, 2); tarnish = step(cloud, .1, 1.9); dent = noise(n, 72, 1, 1, 1.9, 5)
    scratch = step(noise(n, 73, 40, 1, .5, 20), 2.0, 3.0) + step(noise(n, 74, 1, 40, .5, 20), 2.2, 3.2); speck = step(noise(n, 75, 1, 1, .8, 20), 2.2, 3)
    c = mix((1, 1, 1), (.42, .31, .22), np.clip(tarnish * .75 + speck * .6, 0, 1)) * (1 + dent * .03)[..., None]
    write('metal', c, .96 - tarnish * .42 - scratch * .25 - speck * .35, dent * .55 - scratch * .35 - speck * .4)

def grid(n): g = (np.arange(n) + .5) / n; return np.meshgrid(g, g)
def soft(d, w): return 1 - step(d, 0, w)
def printed(name, ink, seed, deep=.30, n=512):
    """Wallpaper and carpet: ink is the pattern, 0 to 1, a little darker and shinier than the ground. The pattern stands up along U."""
    age = noise(n, seed, 1, 1, 1.8); fibre = noise(n, seed + 1, 1, 1, .5, 40)
    write(name, np.ones((n, n, 3)) * ((1 - ink * deep) * (1 + age * .05 + fibre * .03))[..., None], .55 + ink * .4 + age * .03, ink * .8 + fibre * .06)

def damask():
    u, v = grid(512); ink = np.zeros_like(u); w = 2 * np.pi
    for a, b in ((0, 0), (.5, .5)):
        x, y = (u - a + .5) % 1 - .5, (v - b + .5) % 1 - .5; r, t = np.hypot(x * .8, y), np.arctan2(y, x)
        ink = np.maximum(ink, soft(r - .125 * (1 + .30 * np.cos(8 * t)), .012) * step(r, .025, .04) * step(np.abs(r - .085), .006, .014))
        ink = np.maximum(ink, soft(np.abs(np.hypot(x + .26, y * 1.6) - .05), .012))
    ogee = np.minimum(np.abs((v - .25 - .16 * np.cos(w * u) + .5) % 1 - .5), np.abs((v + .25 + .16 * np.cos(w * u) + .5) % 1 - .5))
    leaf = np.maximum(soft(ogee - .010, .010), soft(np.abs(ogee - .034 - .010 * np.cos(w * 10 * u)), .008))
    printed('damask', np.maximum(ink, leaf), 81, .22)

def stripe():
    _, v = grid(512); wide = step(v, .02, .03) * (1 - step(v, .47, .48)); lines = sum(soft(np.abs(v - c) - .006, .006) for c in (.55, .75, .95)); dots = soft(np.abs(v - .65) - .012, .006) * soft(np.abs((grid(512)[0] * 8) % 1 - .5) - .16, .06)
    printed('stripe', np.clip(wide * .8 + lines + dots, 0, 1), 84, .45)

def scales():
    u, v = grid(512); ink = np.zeros_like(u); done = np.zeros(u.shape, bool)
    # Fans in rows of four, each row half a fan aside, the lower ones in front.
    for row in range(-1, 9):
        x, y = (u * 8 - row), ((v * 4 + .5 * (row % 2)) % 1 - .5) * 2; r = np.hypot(np.maximum(x, 0) * .52, y); inside = (r < 1) & (x >= 0) & ~done
        ring = sum(soft(np.abs(r - c) - .02, .03) for c in (.96, .72, .48, .24)); ink = np.where(inside, np.clip(ring, 0, 1), ink); done |= inside
    printed('scales', ink, 87, .34)

def stars():
    u, v = grid(512); ink = np.zeros_like(u)
    for a, b, s in ((.25, .25, .085), (.75, .75, .085), (.75, .25, .03), (.25, .75, .03), (0, 0, .018), (.5, .5, .018), (.5, 0, .018), (0, .5, .018)):
        x, y = np.abs((u - a + .5) % 1 - .5), np.abs((v - b + .5) % 1 - .5); ink = np.maximum(ink, soft((x ** .55 + y ** .55) ** (1 / .55) / s - 1, .12))
    printed('stars', ink, 90, -.75)

def carpet():
    u, v = grid(512); x, y = np.abs((u * 2) % 1 - .5), np.abs((v * 2) % 1 - .5); d = x + y
    ink = np.maximum(soft(np.abs(d - .5) - .035, .02), np.maximum(soft(np.abs(d - .3) - .02, .02), soft(d - .12, .02)))
    knots = np.abs(np.sin(np.pi * 64 * u)) * np.abs(np.sin(np.pi * 64 * v))
    printed('carpet', np.clip(ink * (.75 + .25 * knots), 0, 1), 93, .42)

def tiles(n=512):
    u, v = grid(n); k = 4; a, b = u * k, v * k; edge = np.minimum(np.minimum(a % 1, 1 - a % 1), np.minimum(b % 1, 1 - b % 1)); joint = soft(edge - .02, .02)
    dark = ((a.astype(int) + b.astype(int)) % 2) * (1 - joint); one = np.random.default_rng(96).random((k, k))[b.astype(int), a.astype(int)]; age = noise(n, 97)
    write('tiles', np.ones((n, n, 3)) * ((1 - dark * .72 - joint * .5) * (1 + (one - .5) * .12 + age * .05))[..., None], .95 - joint * .7 - step(age, .3, 2) * .3, -joint * 1.2)

def brushed(n=512):
    """Brass that hands polish every day: fine lines along U, and only a little tarnish."""
    line = noise(n, 98, 60, 1, .5, 12); cloud = noise(n, 99, 2, 1, 1.7)
    write('brushed', mix((1, 1, 1), (.62, .52, .42), step(cloud, .4, 2.2) * .7) * (1 + line * .05)[..., None], .9 - step(cloud, .2, 2) * .3 + line * .05, line * .35)

def news(n=512):
    """A page of a newspaper: columns of small print that nobody can read, two headlines and an engraving. Lines run along U."""
    r = np.random.default_rng(91); ink = np.zeros((n, n))
    for c in range(3):
        x0, x1, y = c * n // 3 + 9, (c + 1) * n // 3 - 9, 8
        while y < n - 14:
            if r.random() < .06 and y < n - 60:   # A headline, in big letters.
                x = x0
                while x < x1 - 14: w = int(r.integers(8, 15)); ink[y:y + 20, x:x + w - 4] = .95; ink[y + 7:y + 11, x + 3:x + w - 7] = 0; x += w
                y += 30; continue
            x, end = x0, x1 if r.random() < .85 else x0 + int((x1 - x0) * r.uniform(.3, .8))
            while x < end - 4: w = int(min(r.integers(5, 22), end - x)); ink[y:y + 4, x:x + w] = r.uniform(.55, .8); x += w + 4
            y += 9
        ink[:, (c * n // 3) % n] = .6
    g = np.arange(n); hatch = (np.sin((g[:, None] + g[None] * .6) * 1.1) > -.1) * (.35 + .5 * step(noise(n, 92, 1, 1, 1.6, 3), -.6, 1.2)); ink[190:300, 190:320] = 0; ink[196:294, 196:314] = hatch[196:294, 196:314]
    fold = noise(n, 93, 1, 1, 1.7, 2)
    write('news', mix((1, .97, .90), (.13, .12, .13), ink) * (1 + fold * .05)[..., None], np.full((n, n), .7), fold * .5)

for draw in (wood, carved, paint, leather, cloth, velvet, plaster, paper, metal, damask, stripe, scales, stars, carpet, tiles, brushed, news): draw()
