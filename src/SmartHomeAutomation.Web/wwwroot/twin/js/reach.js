// Was sich ausfahren lässt. Nichts davon wird einfach länger: Man sieht, wo der eingefahrene Teil steckt.
import * as THREE from 'three';
import { material, cylinder, STEEL } from './shapes.js';

const PITCH = 0.018;   // Länge eines Kettenglieds, Meter

// Schubkette: Ihre Glieder lassen sich nur in eine Richtung knicken. Aufgerollt passt sie in ein kleines Gehäuse, ausgefahren ist sie
// steif wie eine Stange und kann schieben und ziehen. So gehen auch elektrische Dachfenster auf.
// Fährt entlang +z aus dem Ursprung heraus, die Trommel sitzt dort, wo drum sie hinstellt. Zurück kommt { group, set(länge) }.
export function createChain(longest, { width = 0.024, drum }) {
    const group = new THREE.Group();
    const [light, dark] = [material(0xcfd8dc, STEEL), material(0x78858e, STEEL)];
    const links = Array.from({ length: Math.ceil(longest / PITCH) + 1 }, (_, i) => {
        const link = new THREE.Mesh(new THREE.BoxGeometry(width * (i % 2 ? 0.75 : 1), 0.016, PITCH * 0.94), i % 2 ? dark : light);
        group.add(link);
        return link;
    });

    // Gehäuse mit offener Seite, darin die Trommel. Die Speichen zeigen, dass sie sich dreht.
    const radius = 0.034;
    const reel = new THREE.Group();
    reel.position.set(drum.x ?? 0, drum.y ?? 0, drum.z ?? 0);
    const coil = cylinder(radius, radius, width, dark);
    coil.position.y = 0;
    const spokes = [0, 1].map(i => {
        const spoke = new THREE.Mesh(new THREE.BoxGeometry(0.008, width + 0.006, radius * 1.7), material(0xff8f00));
        spoke.rotation.y = i * Math.PI / 2;
        return spoke;
    });
    const axle = new THREE.Group();
    axle.add(coil, ...spokes);
    reel.rotation.z = Math.PI / 2;   // Achse quer zur Kette
    reel.add(axle);
    group.add(reel);

    return {
        group,
        set(length) {
            links.forEach((link, i) => {
                link.position.z = length - (i + 0.5) * PITCH;
                link.visible = link.position.z > 0;
            });
            axle.rotation.y = length / radius;
        },
    };
}

// Teleskoprohr aus gleich langen Stücken, jedes etwas dünner als das davor. Innen passt ein Schlauch hindurch.
// Fährt entlang +z aus. set(länge) mit shortest <= länge <= longest.
export function createTelescope(shortest, longest, radius) {
    const group = new THREE.Group();
    const count = Math.ceil(longest / shortest) + 1;   // eins mehr, damit sie sich überlappen
    const tubes = Array.from({ length: count }, (_, i) => {
        const r = radius * (1 - 0.1 * i);
        const tube = new THREE.Mesh(new THREE.CylinderGeometry(r, r, shortest, 12), material(i % 2 ? 0xaab4bc : 0xcfd8dc, STEEL));
        tube.rotation.x = Math.PI / 2;
        group.add(tube);
        return tube;
    });
    return {
        group,
        set(length) {
            const step = (length - shortest) / (count - 1);
            tubes.forEach((tube, i) => { tube.position.z = shortest / 2 + i * step; });
        },
    };
}
