// Fächer an einer Schiene, die im Schrank im Kreis läuft (Paternoster). Auf dem Server: Carousel.cs.
import * as THREE from 'three';
import { material, box, STEEL } from './shapes.js';

const SPEED = 3;   // so schnell gleitet die Anzeige der gemeldeten Stellung hinterher

// Rechteckiger Weg. at(s) = Punkt nach s Metern, von unten links im Uhrzeigersinn.
class Loop {
    constructor(left, right, bottom, top) {
        const corners = [[left, bottom], [left, top], [right, top], [right, bottom]];
        this.sides = corners.map((from, i) => {
            const to = corners[(i + 1) % 4];
            return { from, to, length: Math.hypot(to[0] - from[0], to[1] - from[1]) };
        });
        this.length = this.sides.reduce((sum, side) => sum + side.length, 0);
    }

    at(s) {
        s = ((s % this.length) + this.length) % this.length;
        for (const { from, to, length } of this.sides) {
            if (s <= length)
                return { x: from[0] + (to[0] - from[0]) * s / length, y: from[1] + (to[1] - from[1]) * s / length };
            s -= length;
        }
        return { x: this.sides[0].from[0], y: this.sides[0].from[1] };
    }

    closestTo({ x, y }) {
        let best = 0;
        let distance = Infinity;
        for (let s = 0; s < this.length; s += 0.02) {
            const point = this.at(s);
            const d = Math.hypot(point.x - x, point.y - y);
            if (d < distance)
                [best, distance] = [s, d];
        }
        return best;
    }
}

// Baut Schiene und Aufhängungen für `places` Fächer in einen Schrank (w × h, Tiefe d).
// exit: wo die Luke ist, aus Sicht des Schranks. hang: wie weit der Inhalt unter der Schiene hängt.
// Zurück kommt show(position, seconds, place): ruft place(fach, x, y) für jedes Fach auf, y = Unterkante des Inhalts.
export function createCarousel(group, w, h, d, { places, exit, side, hang }) {
    const loop = new Loop(-w / 2 + side, w / 2 - side, hang + 0.03, h - 0.04);
    const hatch = loop.closestTo({ x: exit.x, y: exit.y + hang });
    const spacing = loop.length / places;

    const steel = material(0x6b747c, STEEL);
    for (const { from, to, length } of loop.sides) {
        const isUpright = from[0] === to[0];
        const middle = [(from[0] + to[0]) / 2, (from[1] + to[1]) / 2];
        const rail = box(isUpright ? 0.012 : length + 0.012, isUpright ? length : 0.012, 0.012, steel, middle[0], middle[1] - (isUpright ? length / 2 : 0.006), -d * 0.32);
        group.add(rail);
    }

    // Die Luke leuchtet ein wenig, damit man sieht, wo etwas herauskommt.
    const at = loop.at(hatch);
    group.add(box(0.16, 0.008, d * 0.5, material(0x66bb6a, { emissive: 0x43a047, emissiveIntensity: 0.6 }), at.x, at.y - hang - 0.012, d * 0.1));

    let shown = null;
    return function show(position, seconds, place) {
        if (position != null) {
            shown ??= position;
            const way = (((position - shown) % places) + places) % places;   // kürzer herum
            shown += (way <= places / 2 ? way : way - places) * Math.min(1, seconds * SPEED);
        }
        for (let i = 1; i <= places; i++) {
            const point = loop.at(hatch + (i - (shown ?? 1)) * spacing);
            place(i, point.x, point.y - hang);
        }
    };
}
