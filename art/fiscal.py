"""The inspector. He uses the skeleton of the passengers and the game makes him 1.235 times as large, so 1.70 m here are 2.10 m there.
There is nothing under his cap. The colour of warning is only his, and only on the edges of his clothes."""
from boneco import *

def inspector(only='all'):
    coat, dark, red, black, brass = (mat(n) for n in ('cloth_inspector', 'satin', 'warning', 'void', 'brass')); top = E(5)
    tilt = lambda f: turned(f, (0, 1.56, 0), top); round_ = lambda a: math.radians(a)
    head = on('Head', [carve('nothing', egg((0, 1.45, -.008), (.092, .13, .092)), *corners((0, 1.45, 0), .16), black, 160, .006),
        carve('crown', tilt(stack([(1.575, .120, .126, 0), (1.60, .140, .146, .004), (1.645, .170, .176, .010), (1.672, .168, .172, .008), (1.69, .10, .10, .002), (1.695, .03, .03, 0)], flat=.008)), (-.2, 1.54, -.2), (.2, 1.74, .22), coat, 420, .005),
        carve('piping', tilt(stack([(1.642, .1735, .1795, .010), (1.651, .1735, .1795, .010)], flat=.003)), (-.2, 1.6, -.2), (.2, 1.70, .22), red, 170, .004), carve('ribbon', tilt(stack([(1.535, .1185, .1245), (1.585, .1225, .1285)], flat=.003)), (-.16, 1.5, -.16), (.16, 1.62, .16), mat('leather_dark'), 130, .005),
        sheet('visor', lambda u, v: ((.112 + .085 * v * math.cos(round_(110 * u - 55)) ** .5) * math.sin(a := round_(150 * u - 75)), 1.538 - .052 * v - .020 * abs(math.sin(a)) * v, (.118 + .098 * v * math.cos(round_(110 * u - 55)) ** .5) * math.cos(a)), 14, 3, dark, dark, .006),
        rod_('badge', (0, 1.562, .120), (0, 1.560, .134), .021, 'brass', 12), rod_('badge2', (0, 1.560, .13), (0, 1.559, .139), .011, 'warning', 10)] + [spot(f'capbutton{S}', (s * .117, 1.545, .045), .010, 'brass') for s, S in SIDES])
    def collar(u, v): a = round_(308 * u - 154) + math.pi; k = 1 - v; return (mix_(.088, .128, k) * math.sin(a), 1.205 + k * (.235 + .045 * math.cos(a / 2 - math.pi / 2) ** 2 - .03), mix_(.080, .122, k) * math.cos(a) + .004)
    body = on('Chest', [sheet('collar', collar, 22, 3, coat, dark, .012), sheet('collaredge', lambda u, v: tuple(p * (1.035 if i != 1 else 1) + (.004 if i == 1 else 0) for i, p in enumerate(collar(u, v * .05))), 22, 1, red, red, .016)])
    trunk = join(.02, stack([(.88, .165, .135), (.96, .152, .125, .004), (1.06, .172, .135, .008), (1.15, .180, .120, .004), (1.20, .13, .09), (1.24, .085, .075)], 2.3), twin(rod((.06, 1.195, 0), (.205, 1.175, 0), .050, .054)))
    body += on('Chest', [carve('trunk', trunk, (-.29, .86, -.17), (.29, 1.29, .18), coat, 520, .006)] + [spot(f'button{S}{i}', front(trunk, s * (.055 + .006 * i), 1.06 - .062 * i, .002), .0125, 'brass', (1, 1, .55), 10) for s, S in SIDES for i in range(3)])
    def cape(u, v):
        ys = [1.262, 1.247, 1.205, 1.10, .985]; t = v * 4; i = min(int(t), 3); at = lambda q: mix_(q[i], q[i + 1], t - i); a = round_(at([150, 160, 164, 162, 156]) * (2 * u - 1)) + math.pi; short = .5 + .5 * math.cos(a); fold = 1 + .02 * max(0, t - 2) * math.cos(u * 88)
        return (at([.090, .200, .280, .308, .326]) * fold * math.sin(a), at(ys) + .075 * short * v ** 2, at([.082, .122, .160, .188, .206]) * fold * math.cos(a))
    body += on('Chest', [sheet('cape', cape, 32, 6, coat, dark, .010), sheet('capeedge', lambda u, v: tuple(p * (1.008 if i != 1 else 1) for i, p in enumerate(cape(u, .965 + .035 * v))), 32, 1, red, red, .014)])
    hips = stack([(.70, .222, .20), (.80, .20, .176), (.88, .176, .150), (.945, .160, .132)], 2.2); body += on('Hips', [carve('hips', hips, (-.24, .68, -.23), (.24, .97, .23), coat, 280, .006), carve('belt', stack([(.905, .179, .151), (.945, .171, .143)], 2.2, .003), (-.2, .89, -.18), (.2, .96, .18), mat('leather_dark'), 130, .005), box('buckle', (0, -.152, .925), (.052, .012, .046), brass, .004)])
    ring = [(-.115 + .022 * math.sin(a), .868 + .024 * math.cos(a), .163) for a in (WAVE * i / 6 for i in range(7))]; keys = tube('ring', [(x, -z, y) for x, y, z in ring], .003, brass, 3); keys.data.bevel_resolution = 0
    body += on('Hips', [keys] + [rod_(f'key{i}', (-.115 + dx, .845, .167 + i * .003), (-.115 + dx * 2.6, .79 - .012 * i, .182 + i * .004), .0045, 'brass', 6) for i, dx in enumerate((-.008, .001, .010))])
    for s, S in SIDES:
        body += on(f'Thigh.{S}', [bell(f'over{S}', [(.40, .232, .222), (.58, .222, .208), (.74, .206, .188), (.82, .17, .15)], s, coat, dark, columns=16, rows=3)])
        body += on(f'Shin.{S}', [bell(f'under{S}', [(.09, .262, .258), (.25, .245, .238), (.47, .222, .210)], s, coat, dark, columns=16, rows=3), bell(f'hem{S}', [(.088, .265, .261), (.112, .2625, .2585)], s, red, red, columns=16, rows=1)]) + shoe(s, 'satin', thin=1.15)
        a, *_ = arm(s, 'cloth_inspector', .064, .055, 'cloth_inspector', joint_='wood_dark', glove='leather_dark'); body += a
        body += on(f'Forearm.{S}', [carve(f'cuffedge{S}', shift(stack([(.822, .0575, .0595), (.834, .0575, .0595)], flat=.002), s * .195), (s * .195 - .08, .80, -.08), (s * .195 + .08, .86, .08), red, 70, .004)])
    # The lantern hangs from the closed left hand. The clip keeps it upright.
    x, y = AT['Prop.L'].x + .008, AT['Prop.L'].y; at = lambda dx, dy, dz=0: (x + dx, y + dy, dz)
    wire = tube('handle', [(x - .052, 0, y - .075), (x - .040, 0, y - .012), (x, 0, y + .006), (x + .040, 0, y - .012), (x + .052, 0, y - .075)], .0045, mat('iron'), 4); wire.data.bevel_resolution = 1
    cap = lathe('hood', (x, 0, y - .135), [(.066, 0), (.064, .010), (.036, .030), (.030, .052), (.036, .056), (.020, .070), (.004, .074)], mat('iron'), 16); base = lathe('base', (x, 0, y - .262), [(.058, 0), (.062, .010), (.060, .030), (.048, .036)], mat('iron'), 16); glass = lathe('glass', (x, 0, y - .228), [(.040, 0), (.047, .030), (.047, .065), (.038, .094)], mat('glass_glow'), 16)
    light_ = [wire, cap, base, glass] + [rod_(f'bar{i}', at(.054 * math.sin(a), -.235, .054 * math.cos(a)), at(.054 * math.sin(a), -.130, .054 * math.cos(a)), .004, 'iron', 6) for i, a in enumerate(WAVE * (i + .5) / 4 for i in range(4))]
    return {'body': head + body, 'lantern': on('Prop.L', light_)}

if __name__ == '__main__':
    reset()
    export_rig('inspector', inspector())
