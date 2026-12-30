// De baan in 3D. Krijgt het spoorplan een keer en daarna steeds de standen uit Seinhuis.
// Maten in millimeters: x = plan x, z = plan y, y = hoogte.
import * as T from './three/three.module.min.js';
import { OrbitControls } from './three/OrbitControls.js';
import { LAAG, VOORVLAK, KIJKGAT, OPENING, berghoogte as uitLagen } from './berg.js';

const RAIL = 12, TAFEL = { x0: -495, x1: 2205, z0: -192, z1: 908 }; // 270 x 110 cm
const BERG = { ...TAFEL, x1: VOORVLAK };
const soepel = (a, b, v) => { const t = Math.min(1, Math.max(0, (v - a) / (b - a))); return t * t * (3 - 2 * t); };
const punten = pad => pad.slice(1).split('L').map(p => p.split(' ').map(Number));
function toeval(zaad) { return () => { zaad = zaad + 0x6D2B79F5 | 0; let t = Math.imul(zaad ^ zaad >>> 15, 1 | zaad); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }

/** Punten op vaste afstand langs een lijn, met richting. */
function langs(p, stap) {
    const uit = []; let rest = stap / 2;
    for (let i = 1; i < p.length; i++) {
        const dx = p[i][0] - p[i - 1][0], dz = p[i][1] - p[i - 1][1], l = Math.hypot(dx, dz);
        if (l < 1e-6) continue;
        for (; rest <= l; rest += stap) uit.push([p[i - 1][0] + dx * rest / l, p[i - 1][1] + dz * rest / l, Math.atan2(dz, dx)]);
        rest -= l;
    }
    return uit;
}

/** Strook met dwarsdoorsnede [[opzij, hoogte], ...] langs een lijn. */
function strook(p, profiel, hoogte = () => 0) {
    p = p.filter((q, i) => !i || Math.hypot(q[0] - p[i - 1][0], q[1] - p[i - 1][1]) > 0.05);
    const pos = [], idx = [], n = profiel.length;
    p.forEach((q, i) => {
        const a = p[Math.max(0, i - 1)], b = p[Math.min(p.length - 1, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1;
        const nx = -(b[1] - a[1]) / l, nz = (b[0] - a[0]) / l, h = hoogte(q[0], q[1]);
        for (const [o, y] of profiel) pos.push(q[0] + nx * o, y + h, q[1] + nz * o);
        if (i) for (let k = 0; k < n - 1; k++) { const s = (i - 1) * n + k; idx.push(s, s + 1, s + n, s + 1, s + n + 1, s + n); }
    });
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals();
    return g;
}

/** De weg loopt bij de overwegen omhoog tot net onder de bovenkant van de rails. */
const weghoogte = (x, z) => x < 1700 ? 2 : 2 + 9 * (1 - soepel(62, 150, Math.abs(Math.hypot(x - 1610, z - 358) - 389)));

const golf = (x, z) => Math.sin(x * .031 + z * .017) * .5 + Math.sin(x * .013 - z * .043 + 2) * .35 + Math.sin(x * .071 + z * .063 + 1) * .15;
const onthouden = new Map();
function berghoogte(x, z) {
    if (x > VOORVLAK) return 0;
    const k = Math.round(x * 4) * 100003 + Math.round(z * 4);
    let h = onthouden.get(k); if (h === undefined) onthouden.set(k, h = uitLagen(x, z, golf(x * 1.6, z * 1.6)));
    return h;
}
/** Heuvelrand achter het spoor: 5 tot 10 cm hoog, met dennen. */
const RAND = { x0: 60, x1: 1660, z0: TAFEL.z0, z1: -108 };
const heuvelrand = (x, z) => x < RAND.x0 || x > RAND.x1 || z > RAND.z1 ? 0 : (72 + 22 * golf(x * .6, 0) + 8 * golf(x * 2, z * 2)) * soepel(-108, -168, z) * soepel(62, 150, x) * (1 - soepel(1500, 1655, x));
const heuvel = (x, z) => 30 * soepel(330, 440, x) * (1 - soepel(1290, 1420, x)) * soepel(250, 260, z) * (1 - soepel(338, 348, z));

function veld({ x0, x1, z0, z1 }, stap, hoogte, kleur, weg = () => false) {
    const nx = Math.round((x1 - x0) / stap), nz = Math.round((z1 - z0) / stap), pos = [], idx = [], kl = [], k = new T.Color();
    const X = i => x0 + (x1 - x0) * i / nx, Z = j => z0 + (z1 - z0) * j / nz;
    for (let j = 0; j <= nz; j++) for (let i = 0; i <= nx; i++) {
        const x = X(i), z = Z(j), y = hoogte(x, z);
        pos.push(x, y, z);
        const steil = Math.hypot(hoogte(x + 4, z) - hoogte(x - 4, z), hoogte(x, z + 4) - hoogte(x, z - 4)) / 8;
        kleur(k, steil, y, x, z); kl.push(k.r, k.g, k.b);
    }
    for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) {
        if (weg((X(i) + X(i + 1)) / 2, (Z(j) + Z(j + 1)) / 2)) continue;
        const a = j * (nx + 1) + i, c = a + nx + 1; idx.push(a, c, a + 1, a + 1, c, c + 1);
    }
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setAttribute('color', new T.Float32BufferAttribute(kl, 3));
    g.setIndex(idx); g.computeVertexNormals();
    return g;
}

function doek(b, h, teken) { const c = document.createElement('canvas'); c.width = b; c.height = h; teken(c.getContext('2d'), b, h); const t = new T.CanvasTexture(c); t.colorSpace = T.SRGBColorSpace; t.anisotropy = 4; return t; }

export function start(el, plan, dotnet) {
    const renderer = new T.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
    renderer.shadowMap.enabled = true; renderer.shadowMap.type = T.PCFSoftShadowMap;
    renderer.toneMapping = T.ACESFilmicToneMapping;
    el.prepend(renderer.domElement);

    const scene = new T.Scene(), wereld = new T.Group(); scene.add(wereld);
    const camera = new T.PerspectiveCamera(38, 2, 4, 14000);
    const sturing = new OrbitControls(camera, renderer.domElement);
    Object.assign(sturing, { enableDamping: true, maxPolarAngle: 1.5, minDistance: 180, maxDistance: 7500 });

    const lucht = new T.HemisphereLight(0xDDEBFF, 0x7A7A58, 1.5), zon = new T.DirectionalLight(0xFFF1D6, 3);
    zon.position.set(-300, 2100, 1900); zon.target.position.set(845, 0, 350); zon.castShadow = true;
    zon.shadow.mapSize.set(4096, 4096); zon.shadow.bias = -.0004; zon.shadow.normalBias = 1.5;
    Object.assign(zon.shadow.camera, { left: -1650, right: 1650, top: 1100, bottom: -1100, near: 200, far: 5000 });
    scene.add(lucht, zon, zon.target);

    const mat = (color, extra) => new T.MeshStandardMaterial({ color, roughness: .85, ...extra });
    const M = {
        ballast: mat(0x77706A, { side: T.DoubleSide }), biels: mat(0x4A382C), rail: mat(0xB9BEC2, { metalness: .7, roughness: .35, side: T.DoubleSide }),
        asfalt: mat(0x4B5054, { side: T.DoubleSide }), wit: mat(0xF1EEE4), donker: mat(0x22272B), staal: mat(0x6B757C, { metalness: .4, roughness: .5 }),
        steen: mat(0xA79C8B, { side: T.DoubleSide }), perron: mat(0xBDB6A8), glas: mat(0x1E2C36, { roughness: .2, metalness: .3 }), rood: mat(0xC2242B), schoorsteen: mat(0x7A4A3C),
        aan: new T.MeshBasicMaterial({ color: 0xF2B705, side: T.DoubleSide })
    };
    const zet = (g, m, x = 0, y = 0, z = 0, ouder = wereld) => { const o = new T.Mesh(g, m); o.position.set(x, y, z); o.castShadow = o.receiveShadow = true; ouder.add(o); return o; };
    const doos = (b, h, d, m, x, y, z, ouder) => zet(new T.BoxGeometry(b, h, d), m, x, y + h / 2, z, ouder);
    const midden = [(TAFEL.x0 + TAFEL.x1) / 2, (TAFEL.z0 + TAFEL.z1) / 2], maat = [TAFEL.x1 - TAFEL.x0, TAFEL.z1 - TAFEL.z0];
    const rnd = toeval(132);

    // Ondergrond, met een houten rand
    const gras = (k, steil, y, x, z) => steil > .9 ? k.setHex(0x9A907F).multiplyScalar(.92 + .14 * golf(x * 3, z * 3)) : k.setHex(0x7C9A52).multiplyScalar(.95 + .13 * golf(x, z));
    const vk = mat(0xFFFFFF, { vertexColors: true, roughness: 1 });
    doos(maat[0] + 24, 46, maat[1] + 24, mat(0xA77B4C), midden[0], -48, midden[1]);
    zet(veld(TAFEL, 24, () => 0, (k, s, y, x, z) => x < VOORVLAK - 30 && berghoogte(x, z) > 30 ? k.setHex(0x5E564C) : gras(k, s, y, x, z)), vk);
    zet(veld({ x0: 320, x1: 1430, z0: 246, z1: 352 }, 5, (x, z) => heuvel(x, z) - .3, gras), vk);

    // Spoor
    const stukken = Object.fromEntries(Object.entries(plan.stukken).map(([k, v]) => [k, punten(v)]));
    const bielzen = [];
    for (const p of Object.values(stukken)) {
        zet(strook(p, [[-25, 0], [-18, 7], [18, 7], [25, 0]]), M.ballast);
        for (const r of [-8.7, 8.7]) zet(strook(p, [[r - 1.1, 8], [r - 1.1, RAIL], [r + 1.1, RAIL], [r + 1.1, 8]]), M.rail);
        bielzen.push(...langs(p, 9));
    }
    const hulp = new T.Object3D();
    const veel = (g, m, lijst, plaats) => { const o = new T.InstancedMesh(g, m, lijst.length); lijst.forEach((q, i) => { hulp.position.set(0, 0, 0); hulp.rotation.set(0, 0, 0); hulp.scale.set(1, 1, 1); plaats(hulp, q, i); hulp.updateMatrix(); o.setMatrixAt(i, hulp.matrix); }); o.castShadow = o.receiveShadow = true; wereld.add(o); return o; };
    veel(new T.BoxGeometry(4, 2, 30), M.biels, bielzen, (h, [x, z, a]) => { h.position.set(x, 7.6, z); h.rotation.y = -a; });
    doos(8, 26, 40, M.rood, 1384, 6, 61.6); doos(9, 6, 42, M.wit, 1383.5, 15, 61.6);

    // Weg
    const weg = punten(plan.weg);
    // Dicht genoeg opdelen zodat de helling bij de overwegen klopt.
    const wegfijn = langs(weg, 8).map(([x, z]) => [x, z]); wegfijn.push(wegfijn[0]);
    zet(strook(wegfijn, [[-31, -2], [-29, 0], [29, 0], [31, -2]], weghoogte), M.asfalt);
    veel(new T.BoxGeometry(20, .6, 2.2), M.wit, langs(weg, 48).filter(([x, z]) => weghoogte(x, z) < 9), (h, [x, z, a]) => { h.position.set(x, weghoogte(x, z) + .3, z); h.rotation.y = -a; });

    // Heuvelrand achter het spoor
    zet(veld(RAND, 9, heuvelrand, (k, steil, y, x, z) => steil > .75 && golf(x * 2, z * 2) > -.3 ? k.setHex(0x93836C).multiplyScalar(.95 + .12 * golf(x * 3, z * 3)) : gras(k, 0, y, x, z), (x, z) => heuvelrand(x, z) < .5), vk);

    // Tunnelberg, laag voor laag volgens de mallen
    const rots = (k, steil, y, x, z) => steil > .7 ? k.setHex(0x8F8779).multiplyScalar(.9 + .2 * golf(x * 2.3 + y * .2, z * 2.3)) : k.setHex(0x6C8B49).multiplyScalar(.95 + .16 * golf(x, z));
    const bergmat = mat(0xFFFFFF, { vertexColors: true, roughness: 1, side: T.DoubleSide, flatShading: true });
    const kantmat = mat(0x8A8071, { side: T.DoubleSide, roughness: 1 });
    const reeks = (a, b, f, stap = 7) => { const n = Math.max(1, Math.round(Math.abs(b - a) / stap)); return Array.from({ length: n + 1 }, (_, i) => f(a + (b - a) * i / n)); };
    // Een rechte wand langs een tafelrand, van onder tot aan het landschap
    const kant = (lijst, hoogte, m) => { const pos = [], idx = []; lijst.forEach(([x, z], i) => { pos.push(x, 0, z, x, hoogte(x, z), z); if (i) { const a = 2 * i - 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); } }); const g = new T.BufferGeometry(); g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals(); return zet(g, m); };
    kant(reeks(RAND.x0, RAND.x1, x => [x, RAND.z0]), heuvelrand, vk.clone()).material.setValues({ vertexColors: false, color: 0x857C6E, side: T.DoubleSide });
    // Een wand dwars op x, met gaten: vorm in [z, hoogte]
    const wand = (x, z0, z1, gaten) => {
        const s = new T.Shape(); s.moveTo(z0, 0);
        for (const [, z] of reeks(z0, z1, z => [x, z])) s.lineTo(z, Math.max(.1, berghoogte(x, z)));
        s.lineTo(z1, 0); s.closePath();
        for (const gat of gaten) { const h = new T.Path(); gat.forEach(([z, y], i) => i ? h.lineTo(z, y) : h.moveTo(z, y)); h.closePath(); s.holes.push(h); }
        return zet(new T.ShapeGeometry(s).rotateY(-Math.PI / 2), kantmat, x);
    };
    const poorten = [-30.8, 746.8], gat = m => OPENING.map(([o, y]) => [m + o, Math.max(.3, y)]);
    const bergdelen = [
        zet(veld(BERG, 7, berghoogte, rots, (x, z) => berghoogte(x, z) < 1), bergmat),
        kant(reeks(BERG.x0, BERG.x1, x => [x, BERG.z0]), berghoogte, kantmat), kant(reeks(BERG.x0, BERG.x1, x => [x, BERG.z1]), berghoogte, kantmat),
        wand(BERG.x0, BERG.z0, BERG.z1, [[[KIJKGAT.van, KIJKGAT.onder], [KIJKGAT.van, KIJKGAT.boven], [KIJKGAT.tot, KIJKGAT.boven], [KIJKGAT.tot, KIJKGAT.onder]]]),
        wand(VOORVLAK, BERG.z0, 110, [gat(poorten[0])]), wand(VOORVLAK, 606, BERG.z1, [gat(poorten[1])])
    ];
    // Tunnelwanden en plafond, op 50 mm van het hart van de sporen
    const boog = (straal, van, tot) => reeks(van, tot, a => [straal * Math.cos(a), 358 + straal * Math.sin(a)], .06);
    const [boven, onder] = [Math.PI * 1.5, Math.PI / 2], open = Math.asin(253 / 469.6);
    const tunnelwand = (lijst, h) => bergdelen.push(kant(lijst, () => h, kantmat));
    for (const z of [-111.6, 50, 666, 827.6]) tunnelwand([[0, z], [VOORVLAK, z]], 3 * LAAG);
    tunnelwand(boog(308, onder, boven), 3 * LAAG);
    tunnelwand(boog(469.6, onder, Math.PI - open), 3 * LAAG); tunnelwand(boog(469.6, Math.PI + open, boven), 3 * LAAG); tunnelwand(boog(469.6, Math.PI - open, Math.PI + open), LAAG);
    const plafond = (lijst, y) => bergdelen.push(zet(strook(lijst, [[-81, y], [81, y]]), kantmat));
    for (const [a, b, y] of [[onder, Math.PI - open, 3 * LAAG], [Math.PI - open, Math.PI + open, KIJKGAT.boven], [Math.PI + open, boven, 3 * LAAG]]) plafond(boog(388.8, a, b), y);
    // Tussen kijkgat en tunnel: plafond en zijkanten
    const midden_ = reeks(KIJKGAT.van, KIJKGAT.tot, z => [BERG.x0, z]);
    bergdelen.push(zet(strook(midden_, [[-150, KIJKGAT.boven], [0, KIJKGAT.boven]]), kantmat));
    for (const z of [KIJKGAT.van, KIJKGAT.tot]) tunnelwand([[BERG.x0, z], [-469.6 * Math.cos(open), z]], KIJKGAT.boven);
    for (const m of poorten) plafond([[0, m], [VOORVLAK, m]], 3 * LAAG);
    // Portaal 202 x 120 mm, stenen boog, deklijst en sluitsteen
    const poortvorm = (rand, diep) => { const s = new T.Shape(rand.map(([o, y]) => new T.Vector2(-o, y))); s.holes.push(new T.Path(OPENING.map(([o, y]) => new T.Vector2(-o, Math.max(.2, y))))); return new T.ExtrudeGeometry(s, { depth: diep, bevelEnabled: false }).rotateY(Math.PI / 2); };
    for (const m of poorten) {
        zet(poortvorm([[-101, 0], [-101, 120], [101, 120], [101, 0]], 10), M.steen, VOORVLAK, 0, m);
        zet(poortvorm([[-84, 0], [-84, 68], [-76, 80], [-62, 87], [-46, 93.2], [-28, 98.3], [0, 101], [28, 98.3], [46, 93.2], [62, 87], [76, 80], [84, 68], [84, 0]], 5), M.perron, VOORVLAK + 10, 0, m);
        doos(16, 10, 204, M.perron, VOORVLAK + 8, 120, m); doos(8, 18, 17, M.perron, VOORVLAK + 14, 87, m);
    }

    // Huizen
    const groepen = {}; // per lichtgroep de dingen die aan en uit gaan
    const groep = id => groepen[id] ??= { mats: [], dingen: [] };
    const raam = (muur, kozijn = '#F3EEE2') => {
        const kleur = doek(64, 72, (c, b, h) => { c.fillStyle = muur; c.fillRect(0, 0, b, h); c.fillStyle = kozijn; c.fillRect(17, 15, 30, 40); c.fillStyle = '#33434E'; c.fillRect(20, 18, 11, 34); c.fillRect(33, 18, 11, 34); });
        const licht = doek(64, 72, (c, b, h) => { c.fillStyle = '#000'; c.fillRect(0, 0, b, h); c.fillStyle = '#FFD58A'; c.fillRect(20, 18, 11, 34); c.fillRect(33, 18, 11, 34); });
        for (const t of [kleur, licht]) t.wrapS = t.wrapT = T.RepeatWrapping;
        return mat(0xFFFFFF, { map: kleur, emissiveMap: licht, emissive: 0xFFFFFF, emissiveIntensity: 0 });
    };
    const gevels = ['#D9C9A3', '#B9644A', '#E6DFCF', '#9FB0A6', '#C98F5B', '#CDB9B0'].map(k => raam(k));
    groep('B').mats.push(...gevels);
    const daken = [0x7C3B2E, 0x4A4F55, 0x8E4A34, 0x5B4538].map(k => mat(k, { flatShading: true }));
    const dakvorm = (b, h, d) => { const s = new T.Shape(); s.moveTo(-d / 2 - 3, 0); s.lineTo(0, h); s.lineTo(d / 2 + 3, 0); s.closePath(); const g = new T.ExtrudeGeometry(s, { depth: b + 5, bevelEnabled: false }); g.translate(0, 0, -(b + 5) / 2); g.rotateY(Math.PI / 2); return g; };
    const huis = (x, y, z, b, d, h, gevel, dak, { draai = 0, nok = 0, dakh = d * .55 } = {}) => {
        const o = new T.Group(); o.position.set(x, y, z); o.rotation.y = draai; wereld.add(o);
        const g = new T.BoxGeometry(b, h, d), uv = g.attributes.uv, rijen = Math.max(1, Math.round(h / 27));
        for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * Math.max(1, Math.round((i < 8 ? d : b) / 23)), uv.getY(i) * rijen);
        zet(g, gevel, 0, h / 2, 0, o); zet(nok ? dakvorm(d, dakh, b).rotateY(Math.PI / 2) : dakvorm(b, dakh, d), dak, 0, h, 0, o);
        if (rnd() < .6) doos(6, 16, 6, M.schoorsteen, b * .25, h + dakh * .45, d * .12, o);
        return o;
    };
    const rij = (van, tot, z, y, d, sla = () => false) => {
        for (let x = van; x < tot - 40;) {
            const b = Math.min(46 + Math.floor(rnd() * 4) * 12, tot - x), h = 54 + Math.floor(rnd() * 3) * 27 * (b < 80 ? 1 : .5);
            if (!sla(x + b / 2)) huis(x + b / 2, y, z, b, d, h, gevels[Math.floor(rnd() * gevels.length)], daken[Math.floor(rnd() * daken.length)], b < 60 && rnd() < .5 ? { nok: 1, dakh: 28 } : {});
            x += b + (rnd() < .3 ? 14 : 2);
        }
    };
    rij(345, 1395, 371, 0, 44); rij(345, 1395, 226, 0, 42);
    rij(460, 1280, 299, 30, 50, x => Math.abs(x - 860) < 95);
    // Kerk op de heuvel
    const kerk = raam('#CFC3AC', '#8B8070'); groep('B').mats.push(kerk);
    huis(885, 30, 299, 96, 46, 54, kerk, daken[1], { dakh: 40 }); doos(38, 120, 38, kerk, 822, 30, 299);
    zet(new T.ConeGeometry(28, 85, 4).rotateY(Math.PI / 4), daken[1], 822, 192, 299);
    huis(1874, 0, 340, 70, 48, 54, gevels[1], daken[0], { draai: Math.PI / 2 }); huis(1815, 0, 212, 60, 46, 54, gevels[4], daken[1], { draai: .8 }); huis(1815, 0, 504, 60, 46, 54, gevels[2], daken[2], { draai: -.8 });

    // Station
    const baksteen = raam('#A6513C'); groep('A').mats.push(baksteen);
    doos(820, 13, 34, M.perron, 805, 0, 612); doos(820, .8, 3, M.wit, 805, 13, 626);
    huis(805, 0, 552, 190, 58, 54, baksteen, daken[1]); huis(805, 0, 552, 62, 70, 81, baksteen, daken[1], { nok: 1, dakh: 34 });
    for (const x of [650, 960]) { doos(250, 3, 32, M.staal, x, 62, 608); for (const d of [-105, -35, 35, 105]) doos(3, 50, 3, M.staal, x + d, 13, 608); }
    const bord = doek(256, 48, (c, b, h) => { c.fillStyle = '#16407A'; c.fillRect(0, 0, b, h); c.fillStyle = '#fff'; c.font = '600 32px system-ui,sans-serif'; c.textAlign = 'center'; c.fillText('Station', b / 2, 35); });
    doos(74, 14, 2, new T.MeshStandardMaterial({ map: bord }), 805, 57, 589);

    // Lampen met een lichtvlek
    const vlek = doek(64, 64, c => { const g = c.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,222,150,1)'); g.addColorStop(.35, 'rgba(255,205,120,.35)'); g.addColorStop(1, 'rgba(255,190,90,0)'); c.fillStyle = g; c.fillRect(0, 0, 64, 64); });
    const gloed = (r, x, y, z, ouder = wereld, kleur = 0xFFFFFF) => { const s = new T.Sprite(new T.SpriteMaterial({ map: vlek, color: kleur, blending: T.AdditiveBlending, depthWrite: false, transparent: true })); s.scale.setScalar(r); s.position.set(x, y, z); ouder.add(s); return s; };
    const vlekmat = new T.MeshBasicMaterial({ map: vlek, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .6 });
    const bolmat = {};
    for (const [id, lijst] of Object.entries(plan.lampen)) {
        if (id === 'B') continue; // de huizen hebben ramen
        const m = bolmat[id] = mat(0xEDE6D2, { emissive: 0xFFD58A, emissiveIntensity: 0 }); groep(id).mats.push(m);
        for (const [x, z] of lijst) {
            if (id === 'D') continue;
            const v = id === 'A' ? 13 : 0;
            doos(3, 62, 3, M.donker, x, v, z).castShadow = false; zet(new T.SphereGeometry(5, 10, 8), m, x, v + 64, z);
            const plas = new T.Mesh(new T.PlaneGeometry(170, 170).rotateX(-Math.PI / 2), vlekmat); plas.position.set(x, v + 3.5, z); wereld.add(plas);
            groep(id).dingen.push(gloed(60, x, v + 64, z), plas);
        }
    }
    for (const m of poorten) for (const o of [-90, 90]) { zet(new T.SphereGeometry(4, 10, 8), bolmat.D ?? M.wit, VOORVLAK + 13, 92, m + o); groep('D').dingen.push(gloed(70, VOORVLAK + 16, 92, m + o)); }
    for (const [x, z] of [[-60, -20], [-60, 736], [-370, 230], [-370, 486]]) { const l = new T.PointLight(0xFFD9A0, .8, 300, 0); l.position.set(x, 100, z); wereld.add(l); groep('D').dingen.push(l); }

    // Bomen: niet op spoor, weg, stad of station
    const vast = [...Object.values(stukken).flatMap(p => langs(p, 20).map(q => [q[0], q[1], 46])), ...langs(weg, 20).map(q => [q[0], q[1], 50]),
        ...plan.kruisen.map(q => [...q, 60]), [1874, 340, 70], [1815, 212, 65], [1815, 504, 65]];
    const vrij = (x, z) => !(x > 300 && x < 1440 && z > 190 && z < 410) && !(x > 380 && x < 1230 && z > 505 && z < 640) && vast.every(([a, b, r]) => (x - a) ** 2 + (z - b) ** 2 > r * r);
    const bomen = [];
    for (let i = 0; i < 6000 && bomen.length < 330; i++) {
        const plek = rnd(), opBerg = plek < .5, opRand = plek > .85;
        const x = opBerg ? BERG.x0 + 12 + rnd() * (BERG.x1 - BERG.x0 - 20) : opRand ? 90 + rnd() * 1480 : TAFEL.x0 + 20 + rnd() * (maat[0] - 40), z = opRand ? TAFEL.z0 + 8 + rnd() * 60 : TAFEL.z0 + 14 + rnd() * (maat[1] - 28);
        const y = berghoogte(x, z) + heuvelrand(x, z), den = y > 25;
        if (den ? !opRand && Math.max(...[[9, 0], [-9, 0], [0, 9], [0, -9]].map(([a, b]) => Math.abs(berghoogte(x + a, z + b) + heuvelrand(x + a, z + b) - y))) > 11 : !vrij(x, z)) continue;
        if (bomen.every(b => (b[0] - x) ** 2 + (b[2] - z) ** 2 > (den ? 480 : 900))) bomen.push([x, y - 2, z, (den ? .5 : .75) + rnd() * .5, rnd(), den]);
    }
    const loof = bomen.filter(b => !b[5]), kl = new T.Color();
    const stam = lijst => veel(new T.CylinderGeometry(2.5, 3.5, 24, 5), M.biels, lijst, (h, [x, y, z, s]) => { h.position.set(x, y + 11 * s, z); h.scale.setScalar(s); });
    stam(loof);
    const groen = mat(0xFFFFFF, { flatShading: true });
    const d3 = veel(new T.IcosahedronGeometry(19, 1), groen, loof, (h, [x, y, z, s, r]) => { h.position.set(x, y + 37 * s, z); h.scale.set(s, s * 1.15, s); h.rotation.y = r * 6; });
    // Dennen op de berg apart, zodat ze meegaan als je door de berg kijkt
    const bergbomen = [];
    for (const opDeBerg of [true, false]) {
        const den = bomen.filter(b => b[5] && b[0] < BERG.x1 === opDeBerg);
        const kroon = (straal, hoog, y0) => { const m = veel(new T.ConeGeometry(straal, hoog, 7), groen, den, (h, [x, y, z, s]) => { h.position.set(x, y + y0 * s, z); h.scale.setScalar(s); }); den.forEach((b, i) => m.setColorAt(i, kl.setHex(0x3F6A45).multiplyScalar(.8 + b[4] * .4))); return m; };
        const delen = [stam(den), kroon(17, 40, 36), kroon(12, 32, 56)]; if (opDeBerg) bergbomen.push(...delen);
    }
    loof.forEach((b, i) => { kl.setHSL(.24 + b[4] * .07, .42, .26); d3.setColorAt(i, kl); });

    // Knipperende kruisen
    const knipper = new T.MeshStandardMaterial({ color: 0x5A2426, emissive: 0xFF2A1C, emissiveIntensity: 0 }), kruisgloed = [];
    for (const [x, z] of plan.kruisen) {
        const o = new T.Group(); o.position.set(x, 0, z); o.rotation.y = z > 358 ? -Math.PI / 4 : Math.PI * .25 + Math.PI; wereld.add(o);
        doos(4, 78, 4, M.staal, 0, 0, 0, o);
        for (const a of [-.7, .7]) { const p = zet(new T.BoxGeometry(46, 7, 2), M.wit, 0, 74, 3, o); p.rotation.z = a; for (const e of [-18, 18]) zet(new T.BoxGeometry(10, 7, 2.4), M.rood, e, 0, 0, p); }
        doos(18, 18, 5, M.donker, 0, 38, 2, o); zet(new T.SphereGeometry(6, 12, 10), knipper, 0, 47, 5, o); kruisgloed.push(gloed(70, 0, 47, 10, o, 0xFF4A3A));
    }

    // Wissels: gekozen been geel, met een bordje om op te drukken
    const wissels = plan.wissels.map(w => {
        const been = p => { const o = new T.Mesh(strook(punten(p), [[-4, 9.4], [4, 9.4]]), M.aan); wereld.add(o); return o; };
        const c = document.createElement('canvas'); c.width = 256; c.height = 112;
        const t = new T.CanvasTexture(c); t.colorSpace = T.SRGBColorSpace;
        const s = new T.Sprite(new T.SpriteMaterial({ map: t, toneMapped: false })); s.scale.set(118, 52, 1); s.position.set(w.x, 78 + heuvelrand(w.x, w.y), w.y); s.userData.wissel = w.id; wereld.add(s);
        doos(2.5, 54 + heuvelrand(w.x, w.y), 2.5, M.donker, w.x, 0, w.y);
        return { ...w, recht: been(w.recht), af: been(w.af), c, t, s, stand: undefined };
    });
    const bordje = (w, stand) => {
        const c = w.c.getContext('2d'); c.clearRect(0, 0, 256, 112);
        c.fillStyle = '#1B2C38'; c.strokeStyle = stand ? '#F2B705' : '#8FA3AE'; c.lineWidth = 7; c.beginPath(); c.roundRect(5, 5, 246, 102, 22); c.fill(); c.stroke();
        c.fillStyle = '#F4F1E8'; c.font = '650 58px system-ui,sans-serif'; c.fillText(w.id, 26, 77);
        c.strokeStyle = '#F2B705'; c.lineWidth = 11; c.lineCap = 'round'; c.beginPath();
        if (stand == null) { c.moveTo(150, 56); c.lineTo(160, 56); c.moveTo(195, 56); c.lineTo(205, 56); }
        else if (stand) { c.moveTo(140, 76); c.bezierCurveTo(180, 76, 180, 38, 222, 38); }
        else { c.moveTo(140, 56); c.lineTo(222, 56); }
        c.stroke(); w.t.needsUpdate = true;
    };

    // Rijdend materieel op schaal 1:87
    const grijs = mat(0x5B6064, { roughness: .6 }), dakgrijs = mat(0x8A8E8F, { roughness: .7 }), ivoor = mat(0xE8DFC4, { roughness: .5 }), drgroen = mat(0x1F5A3C, { roughness: .5 }), zilver = mat(0xC9CDCF, { metalness: .5, roughness: .4 });
    const wielgeo = new T.CylinderGeometry(6, 6, 19, 16).rotateX(Math.PI / 2), buffergeo = new T.CylinderGeometry(2.6, 2.6, 5, 10).rotateZ(Math.PI / 2);
    /** Een stuk van de bak rondom: profiel = [halve breedte, hoogte] van onder naar boven; neus(y) = hoeveel de kop daar terugwijkt. */
    function schil(l, profiel, neus = () => 0) {
        const pos = [], vlak = (a, b, c, d) => pos.push(...a, ...b, ...c, ...a, ...c, ...d);
        const p = (s, k, [w, y]) => [s * (l / 2 - neus(y)), RAIL + y, k * w];
        for (let i = 1; i < profiel.length; i++) {
            const [a, b] = [profiel[i - 1], profiel[i]];
            vlak(p(-1, 1, a), p(1, 1, a), p(1, 1, b), p(-1, 1, b)); vlak(p(1, -1, a), p(-1, -1, a), p(-1, -1, b), p(1, -1, b));
            vlak(p(1, 1, a), p(1, -1, a), p(1, -1, b), p(1, 1, b)); vlak(p(-1, -1, a), p(-1, 1, a), p(-1, 1, b), p(-1, -1, b));
        }
        const g = new T.BufferGeometry(); g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.computeVertexNormals(); return g;
    }
    const nummer = (tekst, kleur = '#F4F1E8') => new T.MeshStandardMaterial({ transparent: true, map: doek(256, 64, (c, b, h) => { c.fillStyle = kleur; c.font = '700 50px system-ui,sans-serif'; c.textAlign = 'center'; c.fillText(tekst, b / 2, 50); }) });
    const opzij = (o, m, x, y, b, h, w = 17.2) => { for (const k of [-1, 1]) { const v = zet(new T.PlaneGeometry(b, h), m, x, RAIL + y, k * (w + .25), o); if (k < 0) v.rotation.y = Math.PI; v.castShadow = false; } };
    const dakrond = (w, y, top) => [[w, y], [w * .93, y + (top - y) * .45], [w * .72, y + (top - y) * .78], [w * .38, y + (top - y) * .95], [0, top]];
    function onderstel(o, l, afstand, assen, frame = M.donker) {
        for (const s of [-1, 1]) {
            const x = s * afstand / 2, as = assen === 3 ? [-21, 0, 21] : [-15, 15];
            for (const d of as) { zet(wielgeo, M.staal, x + d, RAIL + 6, 0, o); for (const k of [-1, 1]) doos(7, 6, 3, frame, x + d, RAIL + 4, k * 13, o); }
            for (const k of [-1, 1]) doos(as.at(-1) * 2 + 20, 4.5, 2.5, frame, x, RAIL + 8, k * 12.5, o);
        }
        buffers(o, l);
    }
    function buffers(o, l) { for (const s of [-1, 1]) for (const k of [-1, 1]) zet(buffergeo, M.staal, s * (l / 2 - 1), RAIL + 12, k * 10, o); }
    const bouw = {
        // Baureihe 132: rechte zesasser, voorruit wijkt iets terug
        br132(o, l, k) {
            const b = l - 7, neus = y => y < 27 ? 0 : (y - 27) * .28;
            onderstel(o, l, 134, 3); doos(60, 10, 26, M.donker, 0, RAIL + 2, 0, o);
            zet(schil(b, [[16, 11], [17, 15]], neus), grijs, 0, 0, 0, o); zet(schil(b, [[17, 15], [17, 20]], neus), k, 0, 0, 0, o);
            zet(schil(b, [[17.1, 20], [17.1, 23]], neus), ivoor, 0, 0, 0, o); zet(schil(b, [[17, 23], [17, 41]], neus), k, 0, 0, 0, o);
            zet(schil(b, dakrond(17, 41, 51), neus), grijs, 0, 0, 0, o);
            for (const x of [-62, -34, 34, 62]) opzij(o, M.donker, x, 35, 18, 8); for (const x of [-10, 10]) opzij(o, M.glas, x, 35, 11, 8);
            for (const s of [-1, 1]) {
                opzij(o, M.glas, s * 104, 34, 9, 9); opzij(o, grijs, s * 92, 27, .8, 24); opzij(o, zilver, s * 90.4, 25, .8, 16);
                for (const z of [-8, 8]) { const v = zet(new T.BoxGeometry(.8, 10, 14), M.glas, s * (b / 2 - neus(34) + .2), RAIL + 34, z, o); v.rotation.z = s * .27; }
                doos(.8, 3, 11, M.wit, s * (b / 2 + .2), RAIL + 24, 0, o);
            }
            opzij(o, nummer('132'), 0, 27, 24, 6); doos(34, 2.5, 18, M.donker, -30, RAIL + 50, 0, o); doos(22, 3, 14, M.donker, 40, RAIL + 50, 0, o);
            return { x: b / 2 + .6, y: [16.5, 16.5, 43.5], z: [-11, 11, 0], terug: neus(43.5) };
        },
        // NS 1983: fantasieloc van Roco op de bak van de Duitse BR 215
        ns1983(o, l, k) {
            const b = l - 7, neus = y => y < 25 ? (25 - y) * .12 : (y - 25) * .42;
            onderstel(o, l, 98, 2); doos(44, 9, 26, M.donker, 0, RAIL + 2, 0, o);
            zet(schil(b, [[16, 11], [17, 14], [17, 20]], neus), grijs, 0, 0, 0, o); zet(schil(b, [[17, 20], [17, 39]], neus), k, 0, 0, 0, o);
            zet(schil(b, dakrond(17, 39, 49), neus), grijs, 0, 0, 0, o);
            for (const x of [-36, 36]) opzij(o, M.donker, x, 32, 20, 9); for (const x of [-14, 0, 14]) opzij(o, M.glas, x, 32.5, 8, 7);
            for (const s of [-1, 1]) {
                opzij(o, M.glas, s * 74, 32, 11, 9); opzij(o, grijs, s * 62, 27, .8, 22);
                for (const z of [-8, 8]) { const v = zet(new T.BoxGeometry(.8, 10.5, 14.5), M.glas, s * (b / 2 - neus(32.5) + .2), RAIL + 32.5, z, o); v.rotation.z = s * .4; }
            }
            opzij(o, nummer('1983', '#22272B'), 48, 24, 20, 5); opzij(o, nummer('1983', '#22272B'), -48, 24, 20, 5); doos(26, 3, 16, M.donker, 0, RAIL + 48, 0, o);
            return { x: b / 2 + 1, y: [16, 16, 41.5], z: [-11, 11, 0], terug: neus(41.5) };
        },
        // Halberstaedter rijtuig: groen onder, ivoor boven
        halber(o, l) {
            const b = l - 8; onderstel(o, l, 190, 2); doos(70, 7, 20, M.donker, 0, RAIL + 4, 0, o);
            zet(schil(b, [[15.5, 10], [16.3, 14], [16.3, 25]]), drgroen, 0, 0, 0, o); zet(schil(b, [[16.3, 25], [16.3, 38]]), ivoor, 0, 0, 0, o); zet(schil(b, dakrond(16.3, 38, 47)), dakgrijs, 0, 0, 0, o);
            for (let i = 0; i < 10; i++) { const x = -94.5 + i * 21; opzij(o, zilver, x, 31.5, 15.5, 10, 16.3); opzij(o, M.glas, x, 31.5, 13.8, 8.4, 16.5); }
            for (const s of [-1, 1]) { opzij(o, M.donker, s * 118, 25, 1, 26, 16.3); opzij(o, M.glas, s * 112.5, 31.5, 6, 9, 16.3); doos(4, 27, 12, M.donker, s * (b / 2 + 1.5), RAIL + 11, 0, o); }
            for (const x of [-80, -27, 27, 80]) doos(7, 2, 5, dakgrijs, x, RAIL + 46, 0, o);
        },
        gesloten(o, l, k) {
            const b = l - 10; for (const x of [-37, 37]) { zet(wielgeo, M.staal, x, RAIL + 6, 0, o); for (const z of [-12.5, 12.5]) doos(16, 5, 3, M.donker, x, RAIL + 5, z, o); }
            buffers(o, l); doos(b, 4, 30, M.donker, 0, RAIL + 10, 0, o);
            zet(schil(b, [[15.6, 14], [15.6, 39]]), k, 0, 0, 0, o); zet(schil(b + 3, dakrond(16.4, 39, 46)), dakgrijs, 0, 0, 0, o);
            const lat = k.clone(); lat.color.multiplyScalar(.72);
            for (let x = -b / 2 + 6; x <= b / 2 - 5; x += 12) opzij(o, lat, x, 26.5, 1.6, 25, 15.6);
            for (const z of [-1, 1]) { doos(36, 24, 1.6, k, 0, RAIL + 14.5, z * 16.4, o); doos(42, 1.4, 2.6, M.donker, 0, RAIL + 38.5, z * 16.6, o); } for (const x of [-44, 44]) opzij(o, M.donker, x, 34, 14, 5, 15.8);
        },
        // Voor een eigen loc: eenvoudig, in de kleur uit de instellingen
        loc(o, l, k) { const b = l - 6; onderstel(o, l, l * .58, 2); zet(schil(b, [[16, 11], [17, 15], [17, 39]], y => y < 27 ? 0 : (y - 27) * .3), k, 0, 0, 0, o); zet(schil(b, dakrond(17, 39, 49), y => (y - 27) * .3), grijs, 0, 0, 0, o); for (const s of [-1, 1]) { opzij(o, M.glas, s * (b / 2 - 13), 33, 10, 9); const v = zet(new T.BoxGeometry(.8, 9, 28), M.glas, s * (b / 2 - 1.8), RAIL + 33.5, 0, o); v.rotation.z = s * .29; opzij(o, M.donker, s * 34, 32, 24, 9); } return { x: b / 2 + .6, y: [17, 17], z: [-11, 11], terug: 0 }; },
        rijtuig(o, l, k) { const b = l - 6; onderstel(o, l, l * .66, 2); zet(schil(b, [[16, 11], [16.3, 14], [16.3, 23]]), k, 0, 0, 0, o); zet(schil(b, [[16.3, 23], [16.3, 38]]), ivoor, 0, 0, 0, o); zet(schil(b, dakrond(16.3, 38, 47)), dakgrijs, 0, 0, 0, o); for (let x = -84; x <= 84; x += 21) opzij(o, M.glas, x, 30.5, 15, 10, 16.3); }
    };
    function voertuig(n) {
        const o = new T.Group(); wereld.add(o);
        const kop = (bouw[n.soort] ?? bouw.rijtuig)(o, n.lengte, mat(n.kleur, { roughness: .45 }));
        const lampen = [1, -1].map(s => {
            const g = new T.Group(); o.add(g);
            if (kop) kop.y.forEach((y, i) => { const x = s * (kop.x - (i === 2 ? kop.terug : 0)); zet(new T.SphereGeometry(2.1, 8, 6), new T.MeshBasicMaterial({ color: 0xFFF6C2 }), x, RAIL + y, kop.z[i], g).castShadow = false; gloed(30, x + s * 2, RAIL + y, kop.z[i], g); });
            return g;
        });
        o.userData = { lampen, van: null, naar: null, kleur: n.kleur, soort: n.soort }; return o;
    }
    function wagen(kleur) {
        const o = new T.Group(); wereld.add(o);
        doos(54, 11, 25, mat(kleur, { roughness: .4 }), 0, 4, 0, o); doos(30, 10, 22, M.glas, -3, 15, 0, o); doos(26, 1.5, 20, mat(kleur), -3, 25, 0, o);
        for (const x of [-17, 17]) zet(new T.CylinderGeometry(4.5, 4.5, 26, 12).rotateX(Math.PI / 2), M.donker, x, 4.5, 0, o);
        o.userData = { van: null, naar: null, kleur }; return o;
    }
    const treinen = [], autos = []; let vorige = 0, duur = 90;
    const bijwerk = (lijst, nieuw, maak, nu) => {
        while (lijst.length > nieuw.length) wereld.remove(lijst.pop());
        nieuw.forEach((n, i) => {
            if (lijst[i] && (lijst[i].userData.kleur !== n.kleur || lijst[i].userData.soort !== n.soort)) { wereld.remove(lijst[i]); lijst[i] = null; }
            const o = lijst[i] ??= maak(n), u = o.userData, naar = { x: n.x, z: n.y, a: -n.hoek * Math.PI / 180 };
            u.van = u.naar && Math.hypot(o.position.x - naar.x, o.position.z - naar.z) < 300 ? { x: o.position.x, z: o.position.z, a: o.rotation.y } : naar;
            u.naar = naar; u.sinds = nu; u.n = n;
        });
    };
    const beweeg = (o, nu) => { const { van, naar, sinds } = o.userData, t = Math.min(1, (nu - sinds) / duur); let d = (naar.a - van.a) % (2 * Math.PI); if (d > Math.PI) d -= 2 * Math.PI; if (d < -Math.PI) d += 2 * Math.PI; o.position.set(van.x + (naar.x - van.x) * t, 0, van.z + (naar.z - van.z) * t); o.rotation.y = van.a + d * t; };

    // Beeld kiezen
    let mee = null, avond = false, dicht = false, doel = null;
    const beelden = { overzicht: [[845, 1500, 2130], [845, 0, 335]], station: [[250, 330, 1330], [790, 20, 560]], stad: [[380, 420, 960], [900, 40, 300]], overweg: [[1330, 260, 1130], [1830, 10, 590]], tunnel: [[640, 260, 1190], [-60, 90, 600]], berg: [[-1150, 620, 1150], [-190, 90, 370]] };
    function camera_(naam) {
        const loc = /^mee(\d)$/.exec(naam); mee = loc ? +loc[1] : null; sturing.enabled = mee === null;
        camera.fov = mee === null ? 38 : 66; camera.updateProjectionMatrix();
        if (mee !== null) { doel = null; return; }
        const [p, q] = beelden[naam] ?? beelden.overzicht, pos = new T.Vector3(...p), kijk = new T.Vector3(...q);
        // Op een smal scherm verder weg, zodat de hele baan past.
        if (naam === 'overzicht') pos.sub(kijk).multiplyScalar(Math.max(1, 2.3 / camera.aspect)).add(kijk);
        doel = { pos, kijk };
    }
    renderer.domElement.addEventListener('pointerdown', () => doel = null);
    function licht() {
        scene.background = new T.Color(avond ? 0x16263A : 0xC4D9E6); scene.fog = new T.Fog(scene.background, 8000, 14000);
        lucht.intensity = avond ? .95 : 1.5; lucht.color.setHex(avond ? 0x7F9CCB : 0xDDEBFF); zon.intensity = avond ? .9 : 3; zon.color.setHex(avond ? 0x9DB7E8 : 0xFFF1D6);
        lampen();
    }
    let aan = {};
    function lampen() { for (const [id, g] of Object.entries(groepen)) { for (const m of g.mats) m.emissiveIntensity = aan[id] ? (avond ? 1.3 : .75) : 0; for (const d of g.dingen) d.visible = !!aan[id]; } vlekmat.opacity = avond ? .6 : .18; }

    // Op een bordje drukken, maar niet na slepen
    const straal = new T.Raycaster(), muis = new T.Vector2(); let begin = null;
    const raak = e => { const r = renderer.domElement.getBoundingClientRect(); muis.set((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1); straal.setFromCamera(muis, camera); return straal.intersectObjects(wissels.map(w => w.s))[0]?.object.userData.wissel; };
    renderer.domElement.addEventListener('pointerdown', e => begin = [e.clientX, e.clientY]);
    renderer.domElement.addEventListener('pointerup', e => { if (begin && Math.hypot(e.clientX - begin[0], e.clientY - begin[1]) < 6) { const id = raak(e); if (id) dotnet.invokeMethodAsync('OpWissel', id); } begin = null; });
    renderer.domElement.addEventListener('pointermove', e => { if (e.pointerType === 'mouse' && !e.buttons) renderer.domElement.style.cursor = raak(e) ? 'pointer' : 'grab'; });

    const pas = () => { const b = el.clientWidth, h = el.clientHeight; if (!b || !h) return; renderer.setSize(b, h, false); camera.aspect = b / h; camera.updateProjectionMatrix(); };
    const maatkijker = new ResizeObserver(pas); maatkijker.observe(el); pas();
    let zichtbaar = true; const kijker = new IntersectionObserver(r => zichtbaar = r.at(-1).isIntersecting); kijker.observe(el);
    const oog = new T.Vector3(), vooruit = new T.Vector3();
    function beeld(nu) {
        if (!zichtbaar) return;
        for (const o of treinen) { beweeg(o, nu); const n = o.userData.n; o.userData.lampen[0].visible = n.licht && n.vooruit; o.userData.lampen[1].visible = n.licht && !n.vooruit; }
        for (const o of autos) { beweeg(o, nu); o.position.y = weghoogte(o.position.x, o.position.z); }
        const flits = dicht && nu % 900 < 450; knipper.emissiveIntensity = flits ? 2.5 : 0; for (const s of kruisgloed) s.visible = flits;
        if (mee !== null) {
            const loc = treinen[mee * 3];
            if (!loc) { camera_('overzicht'); }
            else {
                // Achteruit rijdt het laatste rijtuig voorop.
                const kant = loc.userData.n.vooruit ? 1 : -1, o = kant > 0 ? loc : treinen[mee * 3 + 2];
                vooruit.set(Math.cos(o.rotation.y) * kant, 0, -Math.sin(o.rotation.y) * kant);
                oog.copy(o.position).addScaledVector(vooruit, o.userData.n.lengte / 2 + 4); camera.position.set(oog.x, RAIL + 44, oog.z);
                camera.lookAt(oog.x + vooruit.x * 300, RAIL + 22, oog.z + vooruit.z * 300);
            }
        } else {
            if (doel) { camera.position.lerp(doel.pos, .09); sturing.target.lerp(doel.kijk, .09); if (camera.position.distanceTo(doel.pos) < 2) doel = null; }
            sturing.update();
        }
        renderer.render(scene, camera);
    }
    for (const w of wissels) { bordje(w, null); w.recht.visible = w.af.visible = false; }
    licht(); camera_('overzicht'); camera.position.copy(doel.pos); sturing.target.copy(doel.kijk); doel = null;
    renderer.setAnimationLoop(beeld);

    return {
        stand(s) {
            const nu = performance.now(); if (vorige) duur = Math.min(220, Math.max(60, duur * .8 + (nu - vorige) * .2)); vorige = nu;
            bijwerk(treinen, s.treinen, voertuig, nu); bijwerk(autos, s.autos, n => wagen(n.kleur), nu);
            for (const w of wissels) { const st = s.wissels[w.id] ?? null; if (st === w.stand) continue; w.stand = st; w.recht.visible = st === false; w.af.visible = st === true; bordje(w, st); }
            dicht = s.dicht; if (JSON.stringify(aan) !== JSON.stringify(s.lichten)) { aan = s.lichten; lampen(); }
        },
        camera: camera_,
        avond(a) { avond = a; licht(); },
        berg(open) { bergmat.transparent = kantmat.transparent = open; bergmat.opacity = kantmat.opacity = open ? .28 : 1; bergmat.depthWrite = kantmat.depthWrite = !open; bergmat.needsUpdate = kantmat.needsUpdate = true; for (const o of bergdelen) o.castShadow = !open; for (const o of bergbomen) o.visible = !open; },
        stop() {
            renderer.setAnimationLoop(null); maatkijker.disconnect(); kijker.disconnect(); sturing.dispose();
            scene.traverse(o => { o.geometry?.dispose(); for (const m of [o.material ?? []].flat()) { m.map?.dispose(); m.emissiveMap?.dispose(); m.dispose(); } });
            renderer.dispose(); renderer.domElement.remove();
        }
    };
}
