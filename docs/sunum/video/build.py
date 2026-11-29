#!/usr/bin/env python3
"""Deterministic HTML sources for the ObiKargo brand-intro segments.

Generates (next to this file):
  map.html        `?t=<seconds>` sets the route-animation state for that instant.
                  Inline SVG only; no CSS transitions, no requestAnimationFrame.
  logo-card.html  static logo card: mark + wordmark, slogan below.
  bg.html         background only; the "from navy" source of the logo fade-in.

Fonts are embedded as base64 (Plus Jakarta Sans variable, latin + latin-ext) so the
pages render offline without a CDN.

Geometry: TUR-hi.geo.json is the Turkey feature of datasets/geo-countries
(Natural Earth, 3640 points). TUR.geo.json (johan/world.geo.json) is kept as a
reference but has only 67 points, too coarse for a 1920 px frame.

Projection: equirectangular with x scaled by cos(mid-lat), fitted into the frame
with margins. UI strings are Turkish; code and comments are English.
"""

import base64
import json
import math
import pathlib

HERE = pathlib.Path(__file__).resolve().parent
FONT_DIR = HERE / 'fonts'
W, H = 1920, 1080

# Same background for every frame of the intro: deep navy toward the brand blue.
BACKGROUND_CSS = """
html, body {
  margin: 0;
  width: 1920px;
  height: 1080px;
  overflow: hidden;
  background:
    radial-gradient(ellipse 1500px 900px at 50% 46%, rgba(37, 84, 235, 0.20), rgba(37, 84, 235, 0) 70%),
    linear-gradient(135deg, #121d4a 0%, #17265f 40%, #1b2f7d 78%, #2554eb 135%);
}
"""

CITIES = [
    # id, name, lat, lon, hub
    ('IST', 'İstanbul', 41.01, 28.97, True),
    ('ANK', 'Ankara', 39.93, 32.86, False),
    ('IZM', 'İzmir', 38.42, 27.14, False),
    ('BRS', 'Bursa', 40.19, 29.06, False),
    ('ESK', 'Eskişehir', 39.78, 30.52, False),
    ('BOL', 'Bolu', 40.74, 31.59, False),
    ('ANT', 'Antalya', 36.90, 30.70, False),
    ('KON', 'Konya', 37.87, 32.48, False),
    ('KAY', 'Kayseri', 38.72, 35.48, False),
    ('SIV', 'Sivas', 39.75, 37.02, False),
    ('TRB', 'Trabzon', 41.00, 39.72, False),
    ('ERZ', 'Erzurum', 39.90, 41.27, False),
    ('MAL', 'Malatya', 38.35, 38.31, False),
    ('DIY', 'Diyarbakır', 37.91, 40.24, False),
    ('GAZ', 'Gaziantep', 37.07, 37.38, False),
    ('MER', 'Mersin', 36.81, 34.64, False),
    ('ADA', 'Adana', 37.00, 35.32, False),
    ('DEN', 'Denizli', 37.78, 29.09, False),
    ('SAM', 'Samsun', 41.29, 36.33, False),
    ('KUT', 'Kütahya', 39.42, 29.98, False),
]

ROUTES = [
    ['IST', 'BOL', 'ANK'],
    ['IST', 'BRS', 'ESK', 'ANK'],
    ['IST', 'IZM', 'DEN'],
    ['ANK', 'KON', 'MER', 'ADA'],
    ['ANK', 'KAY', 'SIV', 'ERZ'],
    ['SIV', 'TRB'],
    ['ADA', 'GAZ', 'DIY'],
    ['ANK', 'KUT'],
]

# Route k starts at k * ROUTE_STEP and draws for ROUTE_DURATION; the last one ends at 1.6 s.
ROUTE_STEP = 0.19
ROUTE_DURATION = 0.27


def font_faces():
    faces = []
    for name, rng in (
        ('plus-jakarta-sans-latin-ext-wght-normal.woff2',
         'U+0100-02BA,U+02BD-02C5,U+02C7-02CC,U+02CE-02D7,U+02DD-02FF,U+0304,U+0308,U+0329,'
         'U+1D00-1DBF,U+1E00-1E9F,U+1EF2-1EFF,U+2020,U+20A0-20AB,U+20AD-20C0,U+2113,U+2C60-2C7F,U+A720-A7FF'),
        ('plus-jakarta-sans-latin-wght-normal.woff2',
         'U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+0304,U+0308,U+0329,'
         'U+2000-206F,U+20AC,U+2122,U+2191,U+2193,U+2212,U+2215,U+FEFF,U+FFFD'),
    ):
        data = base64.b64encode((FONT_DIR / name).read_bytes()).decode('ascii')
        faces.append(
            "@font-face {\n"
            "  font-family: 'Plus Jakarta Sans Variable';\n"
            "  font-style: normal;\n"
            "  font-weight: 200 800;\n"
            "  font-display: block;\n"
            f"  src: url(data:font/woff2;base64,{data}) format('woff2');\n"
            f"  unicode-range: {rng};\n"
            "}"
        )
    return '\n'.join(faces)


def page(title, css, body):
    return (
        '<!doctype html>\n<html lang="tr">\n<head>\n<meta charset="utf-8">\n'
        f'<title>{title}</title>\n<style>\n{font_faces()}\n{css}</style>\n</head>\n'
        f'<body>\n{body}\n</body>\n</html>\n'
    )


class Projection:
    """Equirectangular projection with cos(mid-lat) x scaling, fitted into the frame."""

    def __init__(self, rings, margin_x=100, margin_y=110):
        lons = [pt[0] for ring in rings for pt in ring]
        lats = [pt[1] for ring in rings for pt in ring]
        self.lon_min, self.lon_max = min(lons), max(lons)
        self.lat_min, self.lat_max = min(lats), max(lats)
        self.kx = math.cos(math.radians((self.lat_min + self.lat_max) / 2))
        wu = (self.lon_max - self.lon_min) * self.kx
        hu = self.lat_max - self.lat_min
        self.s = min((W - 2 * margin_x) / wu, (H - 2 * margin_y) / hu)
        self.ox = (W - wu * self.s) / 2
        self.oy = (H - hu * self.s) / 2

    def __call__(self, lon, lat):
        return (self.ox + (lon - self.lon_min) * self.kx * self.s,
                self.oy + (self.lat_max - lat) * self.s)


def svg_path(points):
    return 'M' + ' '.join(f'{x:.1f} {y:.1f}' for x, y in points) + 'Z'


def build_map():
    geo = json.loads((HERE / 'TUR-hi.geo.json').read_text())['features'][0]['geometry']
    rings = [ring for poly in geo['coordinates'] for ring in poly]
    proj = Projection(rings)
    country = ' '.join(svg_path([proj(lon, lat) for lon, lat in ring]) for ring in rings)

    cities = []
    for cid, name, lat, lon, hub in CITIES:
        x, y = proj(lon, lat)
        cities.append({'id': cid, 'name': name, 'lat': lat, 'lon': lon, 'x': round(x, 2), 'y': round(y, 2), 'hub': hub})

    routes = []
    for k, stops in enumerate(ROUTES):
        routes.append({'stops': stops, 'start': round(k * ROUTE_STEP, 4), 'dur': ROUTE_DURATION})

    city_layers = []
    for c in cities:
        city_layers.append(
            f'<g id="city-{c["id"]}" transform="translate({c["x"]} {c["y"]})">'
            '<circle class="ripple" r="8" fill="none" stroke="#ffffff" stroke-width="2" opacity="0"/>'
            '<circle class="halo" r="14" fill="#ffffff" opacity="0" filter="url(#blurDot)"/>'
            '<circle class="core" r="5" fill="#ffffff" fill-opacity="0.38"/>'
            '</g>'
        )
    route_paths = []
    lead_dots = []
    for k in range(len(routes)):
        route_paths.append(
            f'<path id="route-{k}" class="route" d="" fill="none" stroke="#2554eb" stroke-width="4" '
            'stroke-linecap="round" stroke-linejoin="round" visibility="hidden"/>'
        )
        lead_dots.append(
            f'<g id="lead-{k}" class="lead" opacity="0">'
            '<circle r="13" fill="#f26a14" opacity="0.6" filter="url(#blurDot)"/>'
            '<circle r="7" fill="#f26a14"/>'
            '<circle r="2.6" fill="#ffe3cf"/>'
            '</g>'
        )

    script = """
const CITIES = __CITIES__;
const ROUTES = __ROUTES__;

const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
const ease = (u) => 1 - Math.pow(1 - u, 3);          // ease-out cubic
const easeInv = (p) => 1 - Math.pow(1 - p, 1 / 3);

// Precompute polyline geometry (px) for every route.
ROUTES.forEach((r) => {
  const byId = Object.fromEntries(CITIES.map((c) => [c.id, c]));
  r.pts = r.stops.map((id) => ({ x: byId[id].x, y: byId[id].y }));
  r.cum = [0];
  for (let i = 1; i < r.pts.length; i++) {
    const a = r.pts[i - 1], b = r.pts[i];
    r.cum.push(r.cum[i - 1] + Math.hypot(b.x - a.x, b.y - a.y));
  }
  r.len = r.cum[r.cum.length - 1];
  r.d = 'M' + r.pts.map((p) => p.x.toFixed(2) + ' ' + p.y.toFixed(2)).join(' L');
});

// A city lights up the moment the first route that passes through it reaches its position.
CITIES.forEach((c) => {
  c.tReach = Infinity;
  ROUTES.forEach((r) => {
    r.stops.forEach((id, i) => {
      if (id === c.id) c.tReach = Math.min(c.tReach, r.start + r.dur * easeInv(r.cum[i] / r.len));
    });
  });
});

function pointAt(r, dist) {
  for (let i = 1; i < r.pts.length; i++) {
    if (dist <= r.cum[i] || i === r.pts.length - 1) {
      const a = r.pts[i - 1], b = r.pts[i];
      const seg = r.cum[i] - r.cum[i - 1];
      const f = seg > 0 ? clamp((dist - r.cum[i - 1]) / seg, 0, 1) : 1;
      return { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f };
    }
  }
  return r.pts[r.pts.length - 1];
}

function setAttrs(el, attrs) {
  for (const k in attrs) el.setAttribute(k, String(attrs[k]));
}

// Sets the complete visual state for time t (seconds). Pure function of t.
function setState(t) {
  ROUTES.forEach((r, i) => {
    const u = clamp((t - r.start) / r.dur, 0, 1);
    const p = ease(u);
    const path = document.getElementById('route-' + i);
    setAttrs(path, {
      d: r.d,
      'stroke-dasharray': r.len.toFixed(2),
      'stroke-dashoffset': (r.len * (1 - p)).toFixed(2),
      visibility: u > 0 ? 'visible' : 'hidden',
    });
    const lead = document.getElementById('lead-' + i);
    if (u <= 0) {
      lead.setAttribute('opacity', '0');
    } else {
      const q = u < 1 ? pointAt(r, p * r.len) : r.pts[r.pts.length - 1];
      const fadeOut = u < 1 ? 1 : clamp(1 - (t - (r.start + r.dur)) / 0.12, 0, 1);
      const fadeIn = clamp(u * 6, 0, 1);
      setAttrs(lead, {
        transform: 'translate(' + q.x.toFixed(2) + ' ' + q.y.toFixed(2) + ')',
        opacity: (fadeIn * fadeOut).toFixed(3),
      });
    }
  });

  CITIES.forEach((c) => {
    const g = document.getElementById('city-' + c.id);
    const core = g.querySelector('.core');
    const halo = g.querySelector('.halo');
    const ripple = g.querySelector('.ripple');
    const base = c.hub ? 10 : 6.5;
    const age = t - c.tReach;
    if (age < 0) {
      setAttrs(core, { r: c.hub ? 7 : 4.75, 'fill-opacity': 0.38 });
      setAttrs(halo, { opacity: 0 });
      setAttrs(ripple, { opacity: 0 });
      return;
    }
    const pop = 1 + 0.7 * Math.max(0, 1 - age / 0.18);
    const rp = clamp(age / 0.17, 0, 1);
    setAttrs(core, { r: (base * pop).toFixed(2), 'fill-opacity': 1 });
    setAttrs(halo, { r: (base * 2.4).toFixed(2), opacity: 0.32 });
    setAttrs(ripple, { r: (base + 34 * rp).toFixed(2), opacity: (0.6 * (1 - rp)).toFixed(3) });
  });
}

const params = new URLSearchParams(location.search);
setState(parseFloat(params.get('t') || '0'));
document.documentElement.setAttribute('data-ready', '1');
"""

    svg = f"""<svg id="map" xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
<defs>
  <filter id="blur6" filterUnits="userSpaceOnUse" x="0" y="0" width="{W}" height="{H}">
    <feGaussianBlur stdDeviation="6"/>
  </filter>
  <filter id="blurDot" x="-150%" y="-150%" width="400%" height="400%">
    <feGaussianBlur stdDeviation="6"/>
  </filter>
  <filter id="routeGlow" filterUnits="userSpaceOnUse" x="0" y="0" width="{W}" height="{H}">
    <feGaussianBlur stdDeviation="7" result="b"/>
    <feComponentTransfer result="g"><feFuncA type="linear" slope="0.55"/></feComponentTransfer>
    <feMerge><feMergeNode in="g"/><feMergeNode in="SourceGraphic"/></feMerge>
  </filter>
</defs>
<g id="country">
  <path d="{country}" fill="none" stroke="#2554eb" stroke-width="10" opacity="0.35" filter="url(#blur6)"/>
  <path d="{country}" fill="#1b2f7d" fill-opacity="0.6" stroke="#2554eb" stroke-width="2.5" stroke-linejoin="round"/>
</g>
<g id="routes" filter="url(#routeGlow)">
  {chr(10).join('  ' + p for p in route_paths)}
</g>
<g id="leads">
  {chr(10).join('  ' + p for p in lead_dots)}
</g>
<g id="cities">
  {chr(10).join('  ' + p for p in city_layers)}
</g>
</svg>"""

    css = BACKGROUND_CSS + """
body { font-family: 'Plus Jakarta Sans Variable', sans-serif; }
svg { display: block; }
"""
    html = page('ObiKargo harita', css, svg + f'\n<script>{script.replace("__CITIES__", json.dumps(cities, ensure_ascii=False)).replace("__ROUTES__", json.dumps(routes))}</script>')
    (HERE / 'map.html').write_text(html)
    return proj, country


def build_logo_card():
    # Mark: same geometry as web/src/components/Logo.tsx, scaled to 220 px (32 -> 220, x6.875).
    css = BACKGROUND_CSS + """
body { font-family: 'Plus Jakarta Sans Variable', sans-serif; }
.stage { position: relative; width: 1920px; height: 1080px; }
.glow {
  position: absolute; left: 378px; top: 56px; width: 700px; height: 700px; border-radius: 50%;
  background: radial-gradient(circle, rgba(37, 84, 235, 0.50) 0%, rgba(37, 84, 235, 0.18) 40%, rgba(37, 84, 235, 0) 70%);
}
.lockup {
  position: absolute; left: 0; right: 0; top: 326px; height: 220px;
  display: flex; align-items: center; justify-content: center; gap: 52px;
}
.mark { width: 220px; height: 220px; display: block; flex: none; filter: drop-shadow(0 18px 36px rgba(18, 29, 74, 0.55)); }
.wordmark {
  font-size: 150px; line-height: 1; font-weight: 800; letter-spacing: -0.025em; color: #ffffff; white-space: nowrap;
}
.wordmark span { color: #fb8a3c; }
.slogan {
  position: absolute; left: 0; right: 0; top: 632px; text-align: center;
  font-size: 88px; line-height: 1.25; font-weight: 800; letter-spacing: -0.02em; color: #ffffff; white-space: nowrap;
}
.slogan span { color: #fb8a3c; }
"""
    body = """<div class="stage">
  <div class="glow"></div>
  <div class="lockup">
    <svg class="mark" viewBox="0 0 32 32" fill="none" xmlns="http://www.w3.org/2000/svg">
      <rect width="32" height="32" rx="9" fill="#1d42d8"/>
      <path d="M8 12.5 16 8l8 4.5v7L16 24l-8-4.5v-7Z" fill="#ffffff"/>
      <path d="m8 12.5 8 4.5 8-4.5M16 17v7" stroke="#1d42d8" stroke-width="1.6"/>
      <path d="m12 10.25 8 4.5" stroke="#f26a14" stroke-width="2.2"/>
    </svg>
    <div class="wordmark">Obi<span>Kargo</span></div>
  </div>
  <div class="slogan">Kargonuz <span>otobüsle</span> yola çıksın.</div>
</div>"""
    (HERE / 'logo-card.html').write_text(page('ObiKargo', css, body))
    (HERE / 'bg.html').write_text(page('ObiKargo', BACKGROUND_CSS, ''))


if __name__ == '__main__':
    proj, country = build_map()
    build_logo_card()
    print(f'projection: scale={proj.s:.2f} px/deg, kx={proj.kx:.4f}, '
          f'lon {proj.lon_min:.2f}-{proj.lon_max:.2f}, lat {proj.lat_min:.2f}-{proj.lat_max:.2f}')
    print('country path chars:', len(country))
    for cid, name, lat, lon, hub in CITIES:
        x, y = proj(lon, lat)
        print(f'  {name:12s} {x:7.1f} {y:7.1f}')
