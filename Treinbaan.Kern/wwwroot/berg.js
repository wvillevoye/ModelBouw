// De tunnelberg van XPS: zeven lagen van 40 mm, uit de mallen "tunnelberg-mallen-A4".
// Maten in mm, zelfde assen als het spoorplan. De eerste mallen (25 december) hadden 115 mm recht spoor tussen de bochten;
// hier is de berg smaller gemaakt. De mal van 30 december past ook op het spoorplan; daar is de berg bovenaan iets breder dan hier.
export const LAAG = 40, VOORVLAK = 50;
const voorranden = [[[50,100],[6,114],[14,158],[-44,183],[-67,236],[-114,278],[-120,422],[-103,476],[-57,499],[-38,548],[21,565],[15,605],[50,615]],[[50,90],[-5,105],[-2,153],[-53,178],[-81,229],[-120,276],[-130,421],[-116,481],[-69,508],[-43,552],[8,574],[5,610],[50,626]],[[50,80],[46,80],[-18,103],[-12,146],[-57,171],[-90,222],[-134,270],[-143,426],[-123,486],[-75,513],[-55,562],[-10,577],[-10,620],[50,636]],[[44,70],[-26,95],[-25,139],[-69,161],[-98,219],[-144,266],[-159,423],[-139,494],[-88,521],[-60,570],[-15,584],[-27,625],[44,646]]];
const omtrekken = [[[-150,859],[-260,825],[-345,855],[-420,823],[-474,785],[-480,688],[-468,608],[-481,507],[-470,431],[-480,250],[-467,158],[-481,65],[-472,-32],[-446,-104],[-360,-145],[-250,-109],[-140,-142],[-50,-111],[-26,-118],[-46,-52],[-28,28],[-38,51],[-80,64],[-80,120],[-104,132],[-142,197],[-189,253],[-202,426],[-183,517],[-125,544],[-96,596],[-69,608],[-78,653],[-44,662],[-34,698],[-48,757],[-30,834],[-60,827]],[[-230,798],[-330,809],[-398,782],[-446,727],[-450,617],[-436,532],[-455,440],[-440,233],[-454,141],[-441,38],[-420,-42],[-350,-91],[-230,-80],[-149,-92],[-134,-42],[-160,28],[-212,99],[-262,183],[-282,276],[-262,440],[-268,524],[-205,600],[-150,757],[-175,805]],[[-345,742],[-408,676],[-420,575],[-404,482],[-424,284],[-408,183],[-422,99],[-385,13],[-320,-40],[-264,-42],[-262,56],[-248,114],[-300,191],[-330,276],[-296,541],[-262,608],[-300,659],[-298,754]]];
/** Per laag de omtrek van boven gezien. Laag 1 tot 4 lopen door tot voorbij de tafelrand. */
const lagen = [...voorranden.map(v => [[-900, -900], [300, -900], [300, v[0][1]], ...v, [300, v.at(-1)[1]], [300, 1700], [-900, 1700]]), ...omtrekken];
/** Kijkgat aan de kopse kant, in laag 2, 3 en 4. */
export const KIJKGAT = { van: 103, tot: 609, onder: LAAG, boven: 4 * LAAG - 14 };
/** Tunnelopening van het portaal: [opzij, hoogte]. */
export const OPENING = [[-73, 0], [-73, 68], [-62, 74.6], [-48, 81], [-33, 85.8], [-18, 88.8], [0, 90], [18, 88.8], [33, 85.8], [48, 81], [62, 74.6], [73, 68], [73, 0]];

/** Afstand tot de rand, positief binnen de omtrek. */
function binnen(p, x, z) {
    let d = Infinity, in_ = false;
    for (let i = 0, k = p.length - 1; i < p.length; k = i++) {
        const [ax, az] = p[k], [bx, bz] = p[i], dx = bx - ax, dz = bz - az;
        const t = Math.min(1, Math.max(0, ((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz || 1)));
        d = Math.min(d, Math.hypot(x - ax - dx * t, z - az - dz * t));
        if (az > z !== bz > z && x < dx * (z - az) / dz + ax) in_ = !in_;
    }
    return in_ ? d : -d;
}
/** Hoogte van de afgewerkte berg: elke laag loopt schuin af, met een klein plateau erop. */
export function berghoogte(x, z, golf) {
    let h = 0;
    for (const l of lagen) {
        const t = Math.min(1, Math.max(0, (binnen(l, x, z) + golf * 7 + 7) / 16));
        if (t === 0) continue;
        h += LAAG * t * t * (3 - 2 * t);
    }
    return h + (h > 20 ? golf * 6 : 0);
}
