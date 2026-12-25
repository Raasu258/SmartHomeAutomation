// Regal mit gleich großen Fächern und einem Shuttle, das davor fährt. Auf dem Server: ShelfGrid.cs, daher kommen alle Maße.
import * as THREE from 'three';
import { material, box, cylinder, STEEL } from './shapes.js';
import { Glide } from './glide.js';

const BOARD = 0.006;

// Fach → Mitte seiner Unterseite, vom Schrank aus gesehen. Wie ShelfGrid.PositionOf.
function positionOf({ columns, rows, cellWidth, cellHeight, bottom }, slot) {
    const row = Math.min(rows - 1, Math.floor((slot - 1) / columns));
    return { x: ((slot - 1) % columns - (columns - 1) / 2) * cellWidth, y: bottom + row * cellHeight };
}

// Wie ShelfGrid.SideOf: reach 0 = im Gang, 1 = im Fach.
const sideOf = ({ aisle, cellDepth }, reach, depth) => depth / 2 - aisle / 2 - reach * (aisle + cellDepth) / 2;

// parts: [{ shelf, isFrozen }], bei der Kombi zwei. exit: wo die Luke ist.
// Zurück kommt show(state, seconds, place): fährt das Shuttle und ruft place(slot, isFrozen, position) für jedes Fach auf.
// position = wo sein Inhalt gerade ist, im Fach oder auf der Gabel.
export function createShelf(group, w, h, d, { parts, exit }) {
    const { shelf } = parts[0];
    const homes = parts.flatMap(({ shelf, isFrozen }) => {
        createBoards(group, shelf, d, isFrozen);
        return Array.from({ length: shelf.columns * shelf.rows }, (_, i) => {
            const { x, y } = positionOf(shelf, i + 1);
            const home = new THREE.Vector3(x, y, sideOf(shelf, 1, d));
            return { slot: i + 1, isFrozen, home, flap: isFrozen ? createFlap(group, shelf, home) : null };
        });
    });

    // Die Luke leuchtet ein wenig, damit man sieht, wo etwas herauskommt.
    group.add(box(shelf.cellWidth + 0.02, 0.008, shelf.aisle * 0.9, material(0x66bb6a, { emissive: 0x43a047, emissiveIntensity: 0.6 }), exit.x, exit.y - 0.012, sideOf(shelf, 0, d)));

    const shuttle = createShuttle(group, w, h, d, shelf);
    const glide = new Glide();
    return (state, seconds, place) => {
        const { along, height, reach, container, isFrozen, isPouring } = state ?? { along: exit.x, height: exit.y, reach: 0 };
        const [x, y, out] = glide.to(along, height, reach).step(seconds);
        const fork = new THREE.Vector3(x, y, sideOf(shelf, out, d));
        shuttle(fork, isPouring);
        for (const item of homes) {
            const isOnFork = item.slot === container && item.isFrozen === isFrozen;
            place(item.slot, item.isFrozen, isOnFork ? fork : item.home);
            if (item.flap) {
                const isOpen = out > 0.1 && Math.abs(item.home.x - x) < 0.02 && Math.abs(item.home.y - y) < 0.02;
                item.flap.rotation.x += ((isOpen ? -1.4 : 0) - item.flap.rotation.x) * Math.min(1, seconds * 10);
            }
        }
    };
}

// Böden und Trennwände. Um Gefrorenes herum sind sie dick und hell, das ist die Dämmung.
function createBoards(group, { columns, rows, cellWidth, cellHeight, cellDepth, bottom, aisle }, d, isFrozen) {
    const mat = isFrozen ? material(0xe8f4fb) : material(0xb9c2c9, STEEL);
    const [width, height] = [columns * cellWidth, rows * cellHeight];
    const z = d / 2 - aisle - cellDepth / 2;
    for (let row = 0; row <= rows; row++) {
        const isEdge = isFrozen && row === rows;
        group.add(box(width, isEdge ? 0.02 : BOARD, cellDepth, mat, 0, bottom + row * cellHeight - BOARD, z));
    }
    for (let column = 0; column <= columns; column++)
        group.add(box(BOARD, height, cellDepth, mat, (column - columns / 2) * cellWidth, bottom, z));
}

// Isolierte Klappe vor einem gefrorenen Fach, oben eingehängt. Das Shuttle drückt sie auf, danach fällt sie zu.
function createFlap(group, { cellWidth, cellHeight, cellDepth }, home) {
    const flap = new THREE.Group();
    flap.position.set(home.x, home.y + cellHeight - 0.01, home.z + cellDepth / 2 + 0.004);
    flap.add(box(cellWidth - 0.01, cellHeight - 0.014, 0.008, material(0xa9d6f0, { transparent: true, opacity: 0.45, depthWrite: false }), 0, 0.012 - cellHeight));
    group.add(flap);
    return flap;
}

// Oben und unten eine Schiene, dazwischen der Mast. Er fährt zur Seite, der Schlitten daran hoch und runter.
function createShuttle(group, w, h, d, shelf) {
    const [orange, steel] = [material(0xff8f00), material(0x6b747c, STEEL)];
    const z = sideOf(shelf, 0, d);
    const mastZ = d / 2 - 0.014;   // ganz vorne, damit hinter ihm Platz für die Ladung ist
    for (const y of [0.012, h - 0.034])
        group.add(box(w - 0.04, 0.012, 0.012, steel, 0, y, mastZ));
    const mast = box(0.016, h - 0.06, 0.012, orange, 0, 0.024, mastZ);
    const carriage = new THREE.Group();
    carriage.add(box(shelf.cellWidth * 0.7, 0.02, 0.014, orange, 0, -0.016, mastZ - z));
    const fork = new THREE.Group();
    for (const side of [-1, 1])
        fork.add(box(0.012, 0.005, shelf.aisle, orange, side * shelf.cellWidth * 0.28, -0.006));
    const stream = cylinder(0.008, 0.008, 0.08, material(0xd9b26a), 0, -0.08);
    carriage.add(fork, stream);
    group.add(mast, carriage);
    return (position, isPouring) => {
        mast.position.x = position.x;
        carriage.position.set(position.x, position.y, z);
        fork.position.z = position.z - z;
        stream.visible = Boolean(isPouring);
    };
}
