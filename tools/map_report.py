#!/usr/bin/env python3
"""Mide cómo de bueno es un mapa para jugar por equipos, sin abrir el juego.

Uso: tools/map_report.py [--draw carpeta] [mapa.tscn…]     (sin mapas, todos los de scenes/modes)

Casillas de 64 px. Se ve en 360 grados y solo tapan las paredes, así que la vista entre dos casillas es
una línea recta entre sus centros. Las bases se eligen igual que en ObjectiveMode.Bases.
"""
import argparse, heapq, math, re, statistics as st
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SPEED = 240 / 64          # casillas por segundo (game_settings.tres)
SHOTGUN = 850 * .42 / 64  # alcance de la escopeta
SMOKE = 2 * 130 / 64      # lo que tapa un humo de lado a lado


def load(path):
    text = Path(path).read_text()
    rows = [r.rstrip() for r in re.search(r'Layout = "([^"]*)"', text).group(1).split("\n") if r.strip()]
    places = re.search(r'Places = "([^"]*)"', text)
    return rows, [l.strip() for l in places.group(1).split("\n") if l.strip()] if places else []


class Map:
    def __init__(self, name, rows, places=()):
        self.name, self.rows, self.places = name, rows, places
        self.w, self.h = len(rows[0]), len(rows)
        self.free = [(x, y) for y, r in enumerate(rows) for x, c in enumerate(r) if c != "#"]
        self.open = set(self.free)
        self.spawns = [c for c in self.free if rows[c[1]][c[0]] == "S"]
        pairs = [(a, b) for a in self.spawns for b in self.spawns]
        self.bases = min(pairs, key=lambda p: (-math.dist(*p), *p[0]))
        near = lambda s, i: math.dist(s, self.bases[i]) < math.dist(s, self.bases[1 - i])
        self.teams = [[s for s in self.spawns if near(s, i)] for i in (0, 1)]
        self.views()

    def sees(self, a, b):
        """Recorre las casillas entre dos centros. Por una esquina justa no se ve si alguno de los lados es pared."""
        (x, y), (dx, dy) = a, (b[0] - a[0], b[1] - a[1])
        sx, sy, nx, ny, ix, iy = (dx > 0) - (dx < 0), (dy > 0) - (dy < 0), abs(dx), abs(dy), 0, 0
        while ix < nx or iy < ny:
            side = (1 + 2 * ix) * ny - (1 + 2 * iy) * nx
            if side == 0:
                if (x + sx, y) not in self.open or (x, y + sy) not in self.open: return False
                x, y, ix, iy = x + sx, y + sy, ix + 1, iy + 1
            elif side < 0: x, ix = x + sx, ix + 1
            else: y, iy = y + sy, iy + 1
            if (x, y) not in self.open: return False
        return True

    def views(self):
        self.seen = {c: {c} for c in self.free}
        for i, a in enumerate(self.free):
            for b in self.free[i + 1:]:
                if self.sees(a, b): self.seen[a].add(b); self.seen[b].add(a)
        self.share = {c: len(v) / len(self.free) for c, v in self.seen.items()}

    def steps(self, c, closed=()):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            n = (c[0] + dx, c[1] + dy)
            if n in self.open and n not in closed and (c[0] + dx, c[1]) in self.open and (c[0], c[1] + dy) in self.open:
                yield n, math.hypot(dx, dy)

    def walk(self, sources, closed=()):
        """Distancia andando desde unas casillas, y por dónde se llega."""
        dist, came, heap = {s: 0 for s in sources}, {}, [(0, s) for s in sources]
        while heap:
            d, c = heapq.heappop(heap)
            if d > dist[c]: continue
            for n, cost in self.steps(c, closed):
                if d + cost < dist.get(n, 1e9) - 1e-9:
                    dist[n], came[n] = d + cost, c
                    heapq.heappush(heap, (d + cost, n))
        return dist, came

    def routes(self):
        """El camino más corto entre bases; luego, sin pasar a menos de 2 casillas de los anteriores (salvo cerca de las bases), otro, y así."""
        a, b = self.bases
        closed, found = set(), []
        while len(found) < 8:
            dist, came = self.walk([a], closed)
            if b not in dist: break
            path = [b]
            while path[-1] != a: path.append(came[path[-1]])
            found.append((dist[b] / SPEED, path))
            closed |= {c for c in self.free for p in path if max(abs(c[0] - p[0]), abs(c[1] - p[1])) <= 1
                       and min(math.dist(c, a), math.dist(c, b)) > 5}
        return found

    def narrowest(self):
        """Casillas que habría que tapar, como poco, para separar las dos bases (corte mínimo, sin contar las pegadas a ellas)."""
        first, last = ({c for c in self.free if math.dist(c, base) <= 4} for base in self.bases)
        around = lambda c: [n for n in ((c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)) if n in self.open]
        after, before, total = {}, {}, 0   # por cada casilla usada, la siguiente y la anterior de su camino
        while True:
            # (casilla, True) es salir de ella; (casilla, False), haber entrado en una ya usada: solo se puede deshacer su camino.
            came = {(c, True): None for c in first}
            queue, end = list(came), None
            for c, leaving in queue:
                if leaving: nexts = [(n, n not in before) for n in around(c) if n not in first and after.get(c) != n]
                else: nexts = [(before[c], True)] if before[c] not in first else []
                if not leaving or c in before: nexts += [(before[c], True)] if c in before and before[c] not in first else []
                for n in nexts:
                    if n not in came: came[n] = (c, leaving); queue.append(n)
                    if n[0] in last: end = n; break
                if end: break
            if not end: return total
            steps = [end]
            while came[steps[-1]]: steps.append(came[steps[-1]])
            steps.reverse()
            edges = {(c, n) for c, n in after.items()} | {(c, n) for n, c in before.items()}
            for (c, _), (n, _) in zip(steps, steps[1:]):
                if (n, c) in edges: edges.discard((n, c))
                else: edges.add((c, n))
            after = {c: n for c, n in edges if c not in first}
            before = {n: c for c, n in edges if n not in last}
            total += 1

    def lanes(self):
        """Tramos rectos sin tapar, de pared a pared, en horizontal y en vertical; uno por cada franja de casillas seguidas iguales."""
        def runs(lines):
            last, out = set(), []
            for line in lines:
                now, start = set(), None
                for i, ok in enumerate(line + [False]):
                    if ok and start is None: start = i
                    if not ok and start is not None: now.add((start, i - start)); start = None
                out += [n for s, n in now - last if n >= 4]
                last = now
            return out
        return sorted(runs([[(x, y) in self.open for x in range(self.w)] for y in range(self.h)])
                      + runs([[(x, y) in self.open for y in range(self.h)] for x in range(self.w)]))

    def chokes(self):
        """Pasos de 1 a 4 casillas entre dos paredes que se abren a los dos lados: lo que un humo llega a tapar."""
        found = []
        for axis in (0, 1):
            at = lambda u, v: ((v, u) if axis else (u, v)) in self.open   # u: hacia donde se cruza, v: a lo ancho
            width, height = (self.h, self.w) if axis else (self.w, self.h)
            def gaps(u):
                out, start = [], None
                for v in range(height):
                    if at(u, v) and start is None: start = v
                    if not at(u, v) and start is not None: out.append((start, v)); start = None
                return out
            for u in range(1, width - 1):
                for a, b in gaps(u):
                    wider = lambda n: not all(at(n, v) for v in (a, b - 1)) or at(n, a - 1) or at(n, b)
                    if b - a <= 4 and any(all(at(u + s, v) for v in range(a, b)) and (at(u + s, a - 1) or at(u + s, b)) for s in (-1, 1)) \
                       and all(at(u + s, v) for s in (-1, 1) for v in range(a, b)):
                        if not any(f[0] == axis and f[1] == u - 1 and f[2:] == (a, b) for f in found): found.append((axis, u, a, b))
        return found

    def contact(self, one, two):
        """Segundos hasta que alguien que sale de un lado puede ver a alguien del otro, corriendo los dos a buscarse."""
        da, db = self.walk(one)[0], self.walk(two)[0]
        return min(max(da[a], db[b]) for a in self.free for b in self.seen[a] if a in da and b in db) / SPEED

    def report(self):
        s, half = sorted(self.share.values()), {}
        da, db = (self.walk([b])[0] for b in self.bases)
        mine = [[c for c in self.free if x[c] < y[c] - .01] for x, y in ((da, db), (db, da))]
        worst = max(self.share, key=self.share.get)
        lanes, routes = self.lanes(), self.routes()
        far = max(math.dist(a, b) for a in self.free for b in self.seen[a])
        wall = {c: min(math.dist(c, (x, y)) for y in range(self.h) for x in range(self.w) if (x, y) not in self.open) for c in self.free}
        middle = min(self.free, key=lambda c: math.dist(c, ((self.w - 1) / 2, (self.h - 1) / 2)))
        peeks = sum(b in self.seen[a] for a in self.teams[0] for b in self.teams[1])
        return {
            "casillas libres": len(self.free),
            "se ve de media %": round(100 * st.mean(s)),
            "la que más ve %": f"{100 * s[-1]:.0f} {worst}",
            "casillas que ven >35 %": f"{100 * sum(v > .35 for v in s) / len(s):.0f} %",
            "vista más larga": f"{far:.0f}",
            f"tramos 4-{SHOTGUN + 1:.0f}/8-14/15+": "/".join(str(sum(lo <= n <= hi for n in lanes)) for lo, hi in ((4, 7), (8, 14), (15, 99))),
            "tramo más largo": lanes[-1],
            "hueco sin cubrirse": f"{max(wall.values()):.1f}",
            "rutas entre bases (s)": " ".join(f"{t:.0f}" for t, _ in routes),
            "corte mínimo (casillas)": self.narrowest(),
            "pasos que tapa un humo": len(self.chokes()),
            "contacto entre equipos (s)": f"{self.contact(*self.teams):.1f}",
            "contacto entre bases (s)": f"{self.contact([self.bases[0]], [self.bases[1]]):.1f}",
            "apariciones rivales que se ven": peeks,
            "apariciones por lado": "/".join(str(len(t)) for t in self.teams),
            "terreno de cada lado %": "/".join(f"{100 * len(m) / len(self.free):.0f}" for m in mine),
            "se ve desde cada lado %": "/".join(f"{100 * st.mean(self.share[c] for c in m):.0f}" for m in mine),
            "al centro (s)": "/".join(f"{d[middle] / SPEED:.1f}" for d in (da, db)),
        }

    def draw(self, folder):
        """Plano: paredes, calor según lo que se ve desde cada casilla, rutas, bases, apariciones y nombres."""
        from PIL import Image, ImageDraw, ImageFont
        k = 32
        try: font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 17)
        except OSError: font = ImageFont.load_default()
        im = Image.new("RGB", (self.w * k, self.h * k + 40), "#10151c")
        d = ImageDraw.Draw(im)
        for x, y in self.free:
            t = min(1, self.share[x, y] / .5)
            d.rectangle([x * k, y * k, x * k + k - 1, y * k + k - 1], fill=tuple(int(a + (b - a) * t) for a, b in zip((236, 231, 218), (226, 92, 60))))
        for (_, path), color in zip(self.routes(), ("#1b6fd0", "#1b9a5a", "#8a3ec2", "#b8860b", "#444444", "#777777", "#999999", "#aaaaaa")):
            d.line([(x * k + k / 2, y * k + k / 2) for x, y in path], fill=color, width=3)
        for (x, y), color in [(s, c) for t, c in zip(self.teams, ("#1559b7", "#b3261e")) for s in t]:
            r = 13 if (x, y) in self.bases else 8
            d.ellipse([x * k + k / 2 - r, y * k + k / 2 - r, x * k + k / 2 + r, y * k + k / 2 + r], fill=color, outline="white", width=2)
        for x, y in [(x, y) for x, y in self.free if self.rows[y][x] == "X"]: d.ellipse([x * k + 7, y * k + 7, x * k + 25, y * k + 25], fill="#e0a100", outline="black")
        for line in self.places:
            name, at = line.split(":")
            x, y, w, h = map(int, at.split())
            d.text(((x + w / 2) * k, (y + h / 2) * k), name, font=font, fill="#101010", stroke_width=3, stroke_fill="#ffffff", anchor="mm")
        d.text((12, self.h * k + 20), f"{self.name}: más rojo, más se ve desde ahí. Grandes: bases. Líneas: rutas distintas", font=font, fill="white", anchor="lm")
        Path(folder).mkdir(parents=True, exist_ok=True)
        im.save(Path(folder) / f"{self.name}.png")


if __name__ == "__main__":
    args = argparse.ArgumentParser()
    args.add_argument("maps", nargs="*")
    args.add_argument("--draw")
    args = args.parse_args()
    files = args.maps or sorted(f for f in (ROOT / "scenes/modes").glob("*.tscn") if f.stem not in ("Arena01", "Laboratorio"))
    maps = [Map(Path(f).stem, *load(f)) for f in files]
    table = [m.report() for m in maps]
    print(f"{'':32}" + "".join(f"{m.name[:13]:>15}" for m in maps))
    for key in table[0]: print(f"{key:32}" + "".join(f"{str(t[key]):>15}" for t in table))
    if args.draw:
        for m in maps: m.draw(args.draw)
