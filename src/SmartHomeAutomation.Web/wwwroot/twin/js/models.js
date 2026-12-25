// Baut aus einer Station ein 3D-Objekt. Nur einfache Grundformen: Größe und Lage stimmen, das Aussehen ist angedeutet.
// Ursprung jeder Form ist die Mitte ihrer Unterseite, vorne ist +Z.
import * as THREE from 'three';
import { material, box, cylinder, STEEL } from './shapes.js';
import { createShelf } from './shelf.js';
import { createChain, createTelescope } from './reach.js';
import { Glide } from './glide.js';

const GRIP = 0.07;    // so weit über ihrem Boden greift der Greifer eine Dose
const LEVEL = 0.05;   // so hoch wie das Band, sonst könnte der Schieber keinen Topf darauf schieben
const STRIPE = 0.1;   // Abstand der Streifen auf dem Band, Meter

function createBeltTexture(length) {
    const canvas = document.createElement('canvas');
    canvas.width = 32;
    canvas.height = 4;
    const g = canvas.getContext('2d');
    g.fillStyle = '#2f3438';
    g.fillRect(0, 0, 32, 4);
    g.fillStyle = '#4b5359';
    g.fillRect(0, 0, 4, 4);
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.wrapS = THREE.RepeatWrapping;
    texture.repeat.x = length / STRIPE;
    return texture;
}

// Schrank mit Glastür. In jedem Fach steht ein Behälter mit einer Zutat, je nach Menge verschieden voll, oder eine leere Dose.
// parts: die Regale darin, siehe createShelf. Bei der Kombi zwei.
function createStorage(group, w, h, d, { color, inside, parts, exit }) {
    const moveOpening = createCabinet(group, w, h, d, { color, inside, shelf: parts[0].shelf, exit });
    const show = createShelf(group, w, h, d, { parts, exit });
    const slots = new Map(parts.flatMap(({ shelf, isFrozen }) => Array.from({ length: shelf.columns * shelf.rows }, (_, i) => {
        const container = createContainer();
        const dish = createSteelBox();
        group.add(container.group, dish.group);
        return [keyOf(i + 1, isFrozen), { container, dish }];
    })));

    return ({ station, state, vessels }, seconds) => {
        const items = new Map(station.contents.map(item => [keyOf(item.slot, isCombination(parts) && item.isFrozen), item]));
        moveOpening(state, seconds);
        const dishes = new Map(vessels.map(vessel => [keyOf(vessel.slot, false), vessel]));   // Dosen stehen nie im Gefrierteil der Kombi
        show(state?.shuttle, seconds, (slot, isFrozen, position) => {
            const key = keyOf(slot, isCombination(parts) && isFrozen);
            const { container, dish } = slots.get(keyOf(slot, isFrozen));
            const item = items.get(key);
            // Ist etwas schon unterwegs, zeichnet es scene.js.
            const isTaken = slot === state?.shuttle?.taken && isFrozen === state.shuttle.takenIsFrozen;
            dish.show(isTaken ? null : dishes.get(key));
            dish.group.position.copy(position);
            container.group.visible = Boolean(item) && !item.isOut && !isTaken;
            container.group.position.copy(position);
            if (item)
                container.fill(item);
        });
    };
}

const keyOf = (slot, isFrozen) => `${slot}|${Boolean(isFrozen)}`;
const isCombination = parts => parts.length > 1;

// Gehäuse mit Glastür und einer Öffnung zum Aufzug oder Band. Davor eine Klappe, die nur aufgeht, wenn etwas hindurch muss.
// Zurück kommt move(state, seconds).
function createCabinet(group, w, h, d, { color, inside, shelf, exit }) {
    const wall = 0.02;
    const [body, glass] = [material(color), material(0xffffff, { transparent: true, opacity: 0.14, depthWrite: false })];
    const back = d / 2 - shelf.aisle - shelf.cellDepth - 0.012;   // Rückwand direkt hinter den Fächern, dahinter liegen Kabel
    group.add(box(w - 2 * wall, h - 2 * wall, 0.01, material(inside), 0, wall, back), box(w, h, wall, body, 0, 0, -d / 2 + wall / 2),
        box(w, wall, d, body), box(w, wall, d, body, 0, h - wall));

    // Quer zur Wand: So breit und hoch muss die Öffnung sein, damit eine Dose oder ein Topf durchpasst.
    const hole = { width: shelf.aisle - 0.02, bottom: exit.y - 0.012, height: shelf.cellHeight - 0.005 };
    for (const name of ['left', 'right'])
        createWall(group, { length: d, height: h, thickness: wall, mat: body, hole: exit.wall === name ? { ...hole, center: exit.z } : null },
            (piece, along) => piece.position.set((name === 'left' ? -1 : 1) * (w - wall) / 2, piece.position.y, along));
    createWall(group, { length: w, height: h, thickness: 0.006, mat: glass, turned: true, hole: exit.wall === 'front' ? { ...hole, center: exit.x } : null },
        (piece, along) => piece.position.set(along, piece.position.y, d / 2));
    if (!exit.wall || exit.wall === 'back')
        return () => {};

    // Klappe: fährt nach oben auf. Ist darüber kein Platz, nach unten.
    const isFront = exit.wall === 'front';
    const [steel, orange] = [material(0x8d979f, STEEL), material(0xff8f00)];
    const place = exit.wall === 'left' ? { x: -w / 2 + wall / 2, z: exit.z } : exit.wall === 'right' ? { x: w / 2 - wall / 2, z: exit.z } : { x: exit.x, z: d / 2 };
    const across = (length, height, thickness, mat) => isFront ? box(length, height, thickness, mat) : box(thickness, height, length, mat);
    const shutter = new THREE.Group();
    shutter.add(across(hole.width + 0.01, hole.height + 0.01, 0.026, steel), across(hole.width + 0.01, 0.014, 0.03, orange));
    const travel = hole.bottom + 2 * hole.height + 0.02 < h ? hole.height : -hole.height;
    shutter.position.set(place.x, hole.bottom, place.z);
    group.add(shutter);
    for (const side of [-1, 1]) {   // Führungen links und rechts
        const guide = across(0.008, hole.height * 2, 0.034, steel);
        const shift = side * (hole.width / 2 + 0.004);
        guide.position.set(place.x + (isFront ? shift : 0), hole.bottom + hole.height + Math.min(0, travel), place.z + (isFront ? 0 : shift));
        group.add(guide);
    }

    // Rollen dahinter: Darauf stellt das Shuttle ab, und sie fahren es hinaus.
    const rollers = new THREE.Group();
    const outwards = { left: -1, right: 1, front: 1 }[exit.wall];
    rollers.position.set(exit.x, exit.y, exit.z);
    rollers.rotation.y = isFront ? -Math.PI / 2 : 0;   // x zeigt dann nach vorne
    group.add(rollers);
    const spin = createRollers(rollers, shelf.cellWidth, hole.width - 0.02, -0.001);

    const glide = new Glide();
    return (state, seconds) => {
        shutter.position.y = hole.bottom + glide.to(state?.hatch ?? 0).step(seconds)[0] * travel;
        spin((state?.rollers ?? 0) * outwards, seconds);
    };
}

// Eine Wand aus bis zu vier Stücken um ein Loch herum. put(stück, versatz) stellt jedes an seinen Platz.
function createWall(group, { length, height, thickness, mat, hole, turned = false }, put) {
    const add = (from, to, bottom, top) => {
        if (to - from < 0.001 || top - bottom < 0.001)
            return;
        const piece = turned ? box(to - from, top - bottom, thickness, mat, 0, bottom) : box(thickness, top - bottom, to - from, mat, 0, bottom);
        put(piece, (from + to) / 2);
        group.add(piece);
    };
    const [start, end] = [-length / 2, length / 2];
    if (!hole) {
        add(start, end, 0, height);
        return;
    }
    const [left, right, top] = [hole.center - hole.width / 2, hole.center + hole.width / 2, hole.bottom + hole.height];
    add(start, end, 0, hole.bottom);
    add(start, end, top, height);
    add(start, left, hole.bottom, top);
    add(right, end, hole.bottom, top);
}

// Voll sind 1 kg, 1 l oder 10 Stück. Nur fürs Bild.
const fillLevel = ({ amount, unit }) => Math.min(1, amount / ({ Kilogram: 1, Liter: 1, Piece: 10 }[unit] ?? 1000));

// Jedes Produkt behält seine Farbe, egal in welchem Schrank es steht.
function hueOf(id) {
    let hash = 0;
    for (const char of id)
        hash = (hash * 31 + char.charCodeAt(0)) % 360;
    return hash / 360;
}

// Der kürzere Weg herum, im Bogenmaß.
const shortestTurn = angle => Math.atan2(Math.sin(angle), Math.cos(angle));

// Schwenkarm in der Höhe y, an dessen Ende etwas herausfließt. Auf dem Server: SwingArm.cs.
// Er ist ein Teleskoprohr mit einem Schlauch darin: Hinten geparkt ist er kurz, sonst steckte er in der Wand. Erst kurz vor dem Topf schiebt ihn eine
// Kurvenführung heraus, einen eigenen Motor braucht das nicht.
// Zurück kommt move(state, seconds, isFlowing). Ohne isFlowing fließt es, solange der Arm über dem Topf steht.
function createArm(group, y, content, thickness) {
    const [parked, full] = [0.08, 0.4];   // voll ausgefahren reicht er bis zur Mitte des Topfs
    const bar = new THREE.Group();
    const steel = material(0xcfd8dc, STEEL);
    const tip = new THREE.Group();
    tip.add(cylinder(0.012, 0.016, 0.04, steel, 0, -0.04));
    const stream = cylinder(thickness, thickness, y - 0.1, content, 0, 0.06 - y);
    tip.add(stream);
    const tube = createTelescope(parked, full, 0.013);
    bar.add(tube.group, tip);
    bar.position.y = y;
    bar.rotation.y = Math.PI;
    group.add(bar);
    return (state, seconds, isFlowing) => {
        const target = THREE.MathUtils.degToRad(state?.arm ?? 180);
        const rest = shortestTurn(target - bar.rotation.y);
        bar.rotation.y += rest * Math.min(1, seconds * 5);
        // 0 = geparkt, 1 = zeigt zur Seite. Ausgefahren wird erst auf dem letzten Stück.
        const turned = 1 - Math.abs(shortestTurn(bar.rotation.y)) / Math.PI;
        const length = parked + (full - parked) * THREE.MathUtils.clamp((turned * 2 - 0.65) / 0.35, 0, 1);
        tip.position.z = length;
        tube.set(length);
        stream.visible = (isFlowing ?? Boolean(state?.commandId)) && Math.abs(rest) < 0.1 && Math.abs(state?.arm ?? 180) < 179;
    };
}

// Was rieselt, statt zu fließen: einzelne Körner, die um drop Meter fallen und etwas auseinanderfliegen. Ursprung ist oben.
// Zurück kommt { group, move(isFalling, seconds) }. Was schon fällt, fällt zu Ende.
function createGrains(mat, { drop, spread = 0.012, size = 0.003, count = 28 }) {
    const group = new THREE.Group();
    const grains = Array.from({ length: count }, (_, i) => {
        const grain = new THREE.Mesh(new THREE.BoxGeometry(size, size, size), mat);
        const [angle, radius] = [Math.random() * 2 * Math.PI, Math.sqrt(Math.random()) * spread];
        grain.userData = { x: Math.cos(angle) * radius, z: Math.sin(angle) * radius, time: -i / count };   // fangen nacheinander an
        grain.visible = false;
        group.add(grain);
        return grain;
    });
    const duration = Math.sqrt(2 * drop / 9.81) * 1.6;   // etwas langsamer als in echt, sonst sieht man nichts
    return {
        group,
        move(isFalling, seconds) {
            for (const grain of grains) {
                const { x, z } = grain.userData;
                if (!isFalling && !grain.visible)
                    continue;
                grain.userData.time += seconds / duration;
                const part = grain.userData.time;
                grain.visible = part >= 0 && part < 1;
                if (part >= 1)
                    grain.userData.time = part % 1;
                if (part >= 1 && isFalling)
                    grain.visible = true;
                const fallen = grain.userData.time;
                grain.position.set(x * (0.4 + 0.6 * fallen), -drop * fallen * fallen, z * (0.4 + 0.6 * fallen));
                grain.rotation.set(fallen * 9 + x * 300, fallen * 7, 0);
            }
        },
    };
}

// Angetriebene Rollen, quer zur Fahrtrichtung (Länge length, entlang x). Zurück kommt spin(richtung, seconds).
export function createRollers(group, length, width, y) {
    const steel = new THREE.MeshStandardMaterial({ color: 0xaab4bc, ...STEEL, flatShading: true });   // Kanten, damit man sieht, dass sie sich drehen
    const count = Math.max(2, Math.round(length / 0.04));
    const rollers = Array.from({ length: count }, (_, i) => {
        const roller = new THREE.Mesh(new THREE.CylinderGeometry(0.014, 0.014, width, 7), steel);
        roller.rotation.x = Math.PI / 2;
        const holder = new THREE.Group();
        holder.position.set(((i + 0.5) / count - 0.5) * length, y - 0.014, 0);
        holder.add(roller);
        group.add(holder);
        return holder;
    });
    return (direction, seconds) => {
        for (const roller of rollers)
            roller.rotation.z -= direction * seconds * 9;
    };
}

// Dosierlöffel: eine kleine glatte Schale, die sich um den Arm (z) umdreht. set(tilt in Grad, gramm)
function createSpoon(powder) {
    const [width, depth, length] = [0.04, 0.02, 0.05];
    const group = new THREE.Group();
    const steel = material(0xdfe6ea, { ...STEEL, side: THREE.DoubleSide });
    group.add(box(width, 0.002, length, steel, 0, -depth / 2), box(0.012, 0.012, 0.02, material(0xff8f00), 0, -0.006, -length / 2 - 0.008));   // orange: der Servo
    for (const side of [-1, 1])
        group.add(box(0.002, depth, length, steel, side * width / 2, -depth / 2), box(width, depth, 0.002, steel, 0, -depth / 2, side * length / 2));
    const heap = new THREE.Mesh(new THREE.ConeGeometry(0.019, 1, 20), powder);   // Höhe 1, wird unten skaliert
    group.add(heap);
    return {
        group,
        set(tilt, grams) {
            group.rotation.z = THREE.MathUtils.degToRad(tilt);
            const height = Math.min(1, Math.sqrt(grams / 20)) * depth;
            heap.visible = grams > 0.05;
            heap.scale.y = Math.max(0.002, height);
            heap.position.y = -depth / 2 + 0.002 + heap.scale.y / 2;
        },
    };
}

// Jede Funktion bekommt die leere Gruppe und die Maße, und gibt optional update(live, seconds) zurück.
const SHAPES = {
    Doser(group, w, h, d, station) {
        const radius = Math.min(w, d) * 0.4;
        const hopperHeight = h * 0.45;
        const hopperY = h - hopperHeight;
        const liquid = ['Milliliter', 'Liter'].includes(station.unit);
        const content = material(liquid ? 0x4fa3d9 : 0xd9b26a);

        group.add(box(w, LEVEL, d, material(0x9aa3ab, STEEL)));
        group.add(box(w * 0.3, h, d * 0.1, material(0x9aa3ab, STEEL), 0, 0, -d * 0.45));
        group.add(cylinder(radius, radius, hopperHeight, material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false }), 0, hopperY));
        group.add(cylinder(radius * 0.7, radius * 0.15, h * 0.08, material(0x6b747c, STEEL), 0, hopperY - h * 0.08));

        const fill = cylinder(radius * 0.94, radius * 0.94, 1, content);   // Höhe 1, wird unten skaliert
        const stream = cylinder(0.008, 0.008, h * 0.4, content, 0, hopperY - h * 0.48);
        const grains = createGrains(content, { drop: h * 0.4, size: 0.005 });
        grains.group.position.y = hopperY - h * 0.08;
        group.add(fill, stream, grains.group);

        return ({ state }, seconds) => {
            const level = state?.level == null ? 0 : Math.min(1, state.level / station.capacity);
            fill.visible = level > 0.001;
            fill.scale.y = Math.max(0.001, level * hopperHeight * 0.96);
            fill.position.y = hopperY + fill.scale.y / 2;
            stream.visible = liquid && Boolean(state?.commandId);
            grains.move(!liquid && Boolean(state?.commandId), seconds);
        };
    },

    // Teller mit Gewürzgläsern. Was gebraucht wird, dreht sich nach vorne zum Arm, und der schwenkt über den Topf.
    SpiceRack(group, w, h, d, station) {
        const steel = material(0x9aa3ab, STEEL);
        const radius = Math.min(w, d) * 0.36;
        const jar = { radius: Math.PI * radius / station.places * 0.8, height: h * 0.28, y: h * 0.68 };
        group.add(cylinder(radius * 1.1, radius * 1.2, 0.03, steel), cylinder(0.015, 0.015, h * 0.9, steel));
        const plate = new THREE.Group();
        plate.add(cylinder(radius * 1.25, radius * 1.25, 0.012, steel, 0, jar.y - 0.012));
        group.add(plate);
        const glass = material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false });
        const fills = Array.from({ length: station.places }, (_, i) => {
            const angle = -i / station.places * 2 * Math.PI;
            const [x, z] = [Math.sin(angle) * radius, Math.cos(angle) * radius];
            const fill = cylinder(jar.radius * 0.9, jar.radius * 0.9, 1, material(0xffffff));   // Höhe 1, wird unten skaliert
            fill.position.set(x, 0, z);
            plate.add(cylinder(jar.radius, jar.radius, jar.height, glass, x, jar.y, z), fill,
                cylinder(jar.radius, jar.radius, 0.012, material(0x37474f), x, jar.y + jar.height, z));
            return fill;
        });

        // Auslass unter dem vorderen Behälter, darunter wartet der Löffel. Zum Topf fährt ihn der Arm aus, auf dem letzten Stück des Wegs.
        const powder = material(0xffffff);
        const [low, parked, full] = [jar.y - 0.06, radius, 0.4];
        group.add(cylinder(0.012, 0.007, 0.022, material(0x37474f), 0, jar.y - 0.034, radius));
        const filling = createGrains(powder, { drop: 0.018, spread: 0.005, size: 0.002, count: 12 });
        filling.group.position.set(0, jar.y - 0.034, radius);
        const arm = new THREE.Group();
        arm.position.y = low;
        const tube = createTelescope(parked - 0.02, full - 0.02, 0.009);
        const spoon = createSpoon(powder);
        const falling = createGrains(powder, { drop: 0.13, spread: 0.022 });
        falling.group.position.y = -0.01;
        const tip = new THREE.Group();
        tip.add(spoon.group, falling.group);
        arm.add(tube.group, tip);
        group.add(filling.group, arm);
        const glide = new Glide();
        let swung = 0;
        let turned = null;
        return ({ station, state }, seconds) => {
            fills.forEach((fill, i) => {
                const item = station.contents.find(c => c.slot === i + 1);
                fill.visible = Boolean(item);
                if (!item)
                    return;
                fill.material.color.setHSL(hueOf(item.productId), 0.6, 0.55);
                fill.scale.y = jar.height * 0.95 * Math.max(0.08, Math.min(1, item.amount / 500));
                fill.position.y = jar.y + fill.scale.y / 2;
            });
            const slot = Math.round(state?.rail ?? 1);
            const inFront = station.contents.find(c => c.slot === slot);
            if (inFront)
                powder.color.setHSL(hueOf(inFront.productId), 0.6, 0.55);
            const target = ((state?.rail ?? 1) - 1) / station.places * 2 * Math.PI;
            turned = turned === null ? target : turned + shortestTurn(target - turned) * Math.min(1, seconds * 4);
            plate.rotation.y = turned;

            swung += shortestTurn(THREE.MathUtils.degToRad(state?.arm ?? 0) - swung) * Math.min(1, seconds * 5);
            arm.rotation.y = swung;
            const out = THREE.MathUtils.clamp((Math.abs(THREE.MathUtils.radToDeg(swung)) - 45) / 35, 0, 1);
            const length = parked + (full - parked) * out;
            tube.set(length - 0.02);
            tip.position.z = length;
            const { tilt, grams, isFilling, isPouring } = state?.spoon ?? { tilt: 0, grams: 0 };
            const [angle, amount] = glide.to(tilt, grams).step(seconds);
            spoon.set(angle, amount);
            filling.move(isFilling, seconds);
            falling.move(isPouring || amount > 0.05 && angle > 90, seconds);
        };
    },

    // Hinten die Flaschen mit ihren Pumpen, davor das Steigrohr mit dem Schwenkarm. Wasser, Öl und Essig nehmen denselben Weg.
    Spout(group, w, h, d, station) {
        const steel = material(0xb0b8be, STEEL);
        const valve = material(0x1565c0, { emissive: 0x4fc3f7, emissiveIntensity: 0 });
        group.add(box(w, 0.015, d, material(0x9aa3ab, STEEL)), cylinder(0.014, 0.014, h * 0.9, steel, 0, 0, d * 0.1), box(0.05, 0.07, 0.05, valve, 0, h * 0.12, d * 0.1));
        const bottle = { radius: d * 0.34, height: h * 0.4 };
        const bottles = Array.from({ length: station.places }, (_, i) => {
            const x = ((i + 0.5) / station.places - 0.5) * w * 1.3;
            const fill = cylinder(bottle.radius * 0.9, bottle.radius * 0.9, 1, material(0xffffff));
            const pump = material(0x37474f, { emissive: 0xff8f00, emissiveIntensity: 0 });
            fill.position.set(x, 0, 0);
            group.add(cylinder(bottle.radius, bottle.radius, bottle.height, material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false }), x, 0.015),
                cylinder(bottle.radius * 0.35, bottle.radius, 0.05, material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false }), x, bottle.height + 0.015),
                box(0.04, 0.04, 0.04, pump, x, bottle.height + 0.07), fill);
            return { fill, pump };
        });

        const liquid = material(0x4fa3d9);
        const arm = createArm(group, h * 0.86, liquid, 0.008);
        return ({ station, state }, seconds) => {
            let pumping = false;
            bottles.forEach(({ fill, pump }, i) => {
                const item = station.contents.find(c => c.slot === i + 1);
                fill.visible = Boolean(item);
                const isOn = state?.signals?.[i === 0 ? 'Pump' : 'SecondPump'] > 0;
                pump.emissiveIntensity = isOn ? 0.9 : 0;
                if (!item)
                    return;
                fill.material.color.setHSL(hueOf(item.productId), 0.6, 0.5);
                fill.scale.y = bottle.height * 0.95 * Math.max(0.05, Math.min(1, item.amount / 750));
                fill.position.y = 0.015 + fill.scale.y / 2;
                if (isOn) {
                    pumping = true;
                    liquid.color.copy(fill.material.color);
                }
            });
            if (!pumping)
                liquid.color.setHex(0x4fa3d9);
            valve.emissiveIntensity = state?.flow > 0 ? 0.8 : 0;
            arm(state, seconds, state?.signals ? pumping || state.flow > 0 : undefined);
        };
    },

    // Säule, oben der Arm, daran an einer Schubkette das Sieb. Der Schlauch läuft vom Sieb über die Trommel zur Pumpe am Fuß. Geparkt hängt
    // das Sieb hinten in seinem Becken, darüber der Hahn zum Spülen. Auf dem Server: DrainArm.cs.
    Drain(group, w, h, d) {
        const [parked, longest, top] = [0.08, 0.66, 0.5];
        const [steel, dark, orange] = [material(0xb0b8be, STEEL), material(0x37474f), material(0xff8f00)];
        group.add(box(w, 0.012, d, material(0x9aa3ab, STEEL)), cylinder(0.011, 0.011, top - 0.03, steel));

        // Becken, dahinter der Hahn. Zwischen ihm und dem Wasser ist Luft.
        const basin = material(0xcfd8dc, { ...STEEL, side: THREE.DoubleSide });
        group.add(cylinder(0.038, 0.034, 0.075, basin, 0, 0.012, -parked, true), cylinder(0.034, 0.034, 0.004, basin, 0, 0.012, -parked));
        const spray = cylinder(0.004, 0.012, 0.07, material(0x4fa3d9, { transparent: true, opacity: 0.8 }), 0, 0.075, -parked - 0.018);
        group.add(cylinder(0.006, 0.006, 0.15, steel, 0, 0, -parked - 0.044), box(0.01, 0.01, 0.034, steel, 0, 0.145, -parked - 0.031), spray);

        // Pumpe: Rollen drücken den Schlauch gegen das Gehäuse und schieben das Wasser vor sich her.
        const pump = new THREE.Group();
        pump.position.set(0, 0.055, d / 2 - 0.045);
        const housing = cylinder(0.036, 0.036, 0.03, dark);
        housing.rotation.x = Math.PI / 2;
        housing.position.set(0, 0, 0);
        const rotor = new THREE.Group();
        for (let i = 0; i < 3; i++) {
            const angle = i / 3 * 2 * Math.PI;
            const roller = cylinder(0.009, 0.009, 0.008, orange);
            roller.rotation.x = Math.PI / 2;
            roller.position.set(Math.cos(angle) * 0.02, Math.sin(angle) * 0.02, 0.018);
            rotor.add(roller);
        }
        pump.add(housing, rotor);
        group.add(pump);

        // Schlauchtrommel: gibt so viel Schlauch her, wie Arm und Sieb gerade brauchen.
        const hose = material(0xd7e3e8, { transparent: true, opacity: 0.85 });
        const reel = new THREE.Group();
        reel.position.set(0, 0.3, 0.042);
        const coil = cylinder(0.032, 0.032, 0.03, hose);
        coil.position.y = 0;
        reel.rotation.z = Math.PI / 2;
        const spoke = box(0.008, 0.034, 0.06, orange, 0, -0.017);
        reel.add(coil, spoke);
        group.add(reel, cylinder(0.006, 0.006, 0.18, hose, 0, 0.09, 0.062), cylinder(0.006, 0.006, 0.19, hose, 0, 0.31, 0.02));

        // Der Arm, um die Säule drehbar. Der Schlauch liegt auf der Kette und hängt neben der zweiten hinunter.
        const boom = new THREE.Group();
        boom.position.y = top;
        const [arm, drop] = [createChain(longest, { drum: { y: 0.036 } }), createChain(0.5, { width: 0.016, drum: { y: 0.036 } })];
        drop.group.rotation.x = Math.PI / 2;   // fährt nach unten aus
        const along = cylinder(0.006, 0.006, 1, hose);
        along.rotation.x = Math.PI / 2;
        const down = cylinder(0.006, 0.006, 1, hose);
        const strainer = new THREE.Group();
        strainer.add(cylinder(0.02, 0.032, 0.012, steel, 0, 0.018), cylinder(0.032, 0.032, 0.018, material(0x90a4ae, { ...STEEL, wireframe: true })), cylinder(0.031, 0.031, 0.002, dark));
        boom.add(arm.group, drop.group, along, down, strainer);
        group.add(boom);

        const glide = new Glide();
        let turned = null;
        return ({ state }, seconds) => {
            const { reach, height, isPumping, isRinsing } = state?.strainer ?? { reach: parked, height: 0.03 };
            const [length, bottom] = glide.to(reach, height).step(seconds);
            const target = THREE.MathUtils.degToRad(state?.arm ?? 180);
            turned = turned === null ? target : turned + shortestTurn(target - turned) * Math.min(1, seconds * 5);
            boom.rotation.y = turned;
            arm.set(length);
            const fall = Math.max(0, top - bottom - 0.03);
            drop.group.position.z = length;
            drop.set(fall);
            strainer.position.set(0, bottom - top, length);
            along.scale.y = length;
            along.position.set(0, 0.014, length / 2);
            down.scale.y = fall + 0.014;
            down.position.set(0.014, 0.014 - down.scale.y / 2, length);
            spoke.rotation.y = (length + fall) / 0.032;
            if (isPumping)
                rotor.rotation.z -= seconds * 9;
            spray.visible = Boolean(isRinsing);
        };
    },

    // Von hinten nach vorne: Leitung, Magnetventil (blau, leuchtet, wenn offen), Durchflussmesser (Zeiger dreht sich), Auslauf.
    Water(group, w, h, d) {
        const steel = material(0xb0b8be, STEEL);
        const valve = material(0x1565c0, { emissive: 0x4fc3f7, emissiveIntensity: 0 });
        const y = h * 0.8;
        group.add(box(w, LEVEL, d, material(0x9aa3ab, STEEL)));
        group.add(cylinder(0.014, 0.014, y, steel, 0, 0, -d * 0.45));
        group.add(box(0.028, 0.028, d * 0.5, steel, 0, y - 0.014, -d * 0.22));
        group.add(box(0.07, 0.09, 0.06, valve, 0, y - 0.02, -d * 0.36));
        group.add(cylinder(0.014, 0.014, 0.05, steel, 0, y - 0.05, d * 0.02));

        const meter = new THREE.Group();   // Zifferblatt, schaut nach vorne
        meter.position.set(0, y + 0.05, -d * 0.12);
        const face = cylinder(0.045, 0.045, 0.02, material(0xfafafa));
        face.rotation.x = Math.PI / 2;
        face.position.y = 0;
        const needle = box(0.006, 0.07, 0.004, material(0xd32f2f), 0, -0.035, 0.014);
        meter.add(face, needle);
        group.add(meter);

        const stream = cylinder(0.01, 0.01, y - 0.09, material(0x4fa3d9), 0, 0.04, d * 0.02);
        group.add(stream);
        return ({ state }, seconds) => {
            const flowing = state?.flow > 0;
            stream.visible = flowing;
            valve.emissiveIntensity = state?.commandId ? 0.8 : 0;
            if (flowing)
                needle.rotation.z -= seconds * state.flow;
        };
    },

    Hob(group, w, h, d) {
        const plate = material(0x3a3a3a, { emissive: 0xff3b10, emissiveIntensity: 0 });
        group.add(box(w, h, d, material(0x15181b, { roughness: 0.2 })));
        group.add(cylinder(Math.min(w, d) * 0.4, Math.min(w, d) * 0.4, 0.004, plate, 0, h));
        return ({ state }, seconds) => {
            const target = state?.commandId ? 1.2 : 0;
            plate.emissiveIntensity += (target - plate.emissiveIntensity) * Math.min(1, seconds * 3);   // glüht langsam auf
        };
    },

    Mixer(group, w, h, d) {
        const steel = material(0x9aa3ab, STEEL);
        group.add(box(w, LEVEL, d, steel));
        group.add(box(w * 0.3, h, d * 0.1, steel, 0, 0, -d * 0.45));
        group.add(box(w * 0.2, h * 0.12, d * 0.6, steel, 0, h * 0.88, -d * 0.2));
        const whisk = new THREE.Group();
        whisk.add(cylinder(0.008, 0.008, h * 0.6, steel, 0, h * 0.28));
        whisk.add(box(w * 0.35, h * 0.1, 0.01, steel, 0, h * 0.18));
        group.add(whisk);
        return ({ state }, seconds) => {
            if (state?.commandId)
                whisk.rotation.y += seconds * 8;
        };
    },

    // Brücke an zwei Schienen: Sie fährt zur Seite, daran ein Wagen nach vorne und hinten, daran der Arm mit der Klaue.
    Gripper(group, w, h, d) {
        const [steel, orange] = [material(0x7d878f, STEEL), material(0xff8f00)];
        for (const side of [-1, 1])
            group.add(box(w, h * 0.35, 0.025, steel, 0, h * 0.6, side * (d / 2 - 0.0125)));
        const bridge = new THREE.Group();
        bridge.add(box(0.06, 0.035, d, steel, 0, h * 0.25));
        const wagon = new THREE.Group();
        wagon.add(box(0.08, 0.05, 0.08, orange, 0, h * 0.1));
        const mast = createChain(0.6, { width: 0.034, drum: { y: 0.05, z: -0.03 } });
        mast.group.rotation.x = Math.PI / 2;   // fährt nach unten aus
        mast.group.position.y = h * 0.1;
        const claw = new THREE.Group();
        claw.add(box(0.19, 0.012, 0.03, orange, 0, 0.1));
        const fingers = [-1, 1].map(side => {
            const finger = new THREE.Group();
            finger.add(box(0.01, 0.11, 0.03, orange), box(0.012, 0.03, 0.05, material(0x37474f), 0, -0.015));
            finger.userData.side = side;
            claw.add(finger);
            return finger;
        });
        const stream = cylinder(0.012, 0.006, 0.09, material(0xe8e0d0), 0, -0.15);
        const grains = createGrains(material(0xd9b26a), { drop: 0.12, spread: 0.03, size: 0.006 });
        grains.group.position.y = -0.05;
        claw.add(stream, grains.group);
        wagon.add(mast.group, claw);
        bridge.add(wagon);
        group.add(bridge);

        const glide = new Glide();
        let gap = 0.1;
        return ({ state }, seconds) => {
            const { along, side, height, isClosed, isPouring } = state?.gripper ?? { along: 0, side: 0, height: -0.12 };
            const [x, z, y] = glide.to(along, side, height).step(seconds);
            bridge.position.x = x;
            wagon.position.z = z;
            claw.position.y = y;
            const top = y + 0.112;
            mast.set(Math.max(0, h * 0.1 - top));
            gap += ((isClosed ? 0.072 : 0.09) - gap) * Math.min(1, seconds * 8);
            for (const finger of fingers)
                finger.position.x = finger.userData.side * gap;
            const isLiquid = Boolean(state?.box?.isLiquid);
            stream.visible = Boolean(isPouring) && isLiquid;
            grains.move(Boolean(isPouring) && !isLiquid, seconds);
        };
    },

    // Das Gummi läuft in die Richtung, in die sich Topf oder Dose gerade bewegen.
    Transporter(group, w, h, d, station) {
        const steel = material(0x7d878f, STEEL);
        const texture = createBeltTexture(w);
        const belt = material(0xffffff, { map: texture, roughness: 0.9, metalness: 0 });
        group.add(box(w, h * 0.96, d * 0.86, belt));
        for (const side of [-1, 1]) {
            group.add(box(w, h * 1.3, d * 0.05, steel, 0, 0, side * d * 0.46));
            const roller = cylinder(h / 2, h / 2, d * 0.86, steel);
            roller.rotation.x = Math.PI / 2;
            roller.position.set(side * w / 2, h / 2, 0);
            group.add(roller);
        }

        // Der Schieber: Wagen auf dem Rahmen, daraus fährt eine Schubkette, vorne sitzt der Magnet. Auf dem Server: BeltSlider.cs.
        const home = 0.13;
        const [rail, slider] = [box(w, 0.012, 0.02, steel, 0, h * 0.4), new THREE.Group()];
        const chain = createChain(0.45, { drum: { y: -0.075 } });   // Trommel unter dem Rand des Bands, dort ist Platz
        chain.group.position.y = h + 0.045;
        const magnet = box(0.09, 0.05, 0.018, material(0x37474f, { emissive: 0x2196f3, emissiveIntensity: 0 }));
        const housing = material(0xff8f00);
        for (const side of [-1, 1])   // zwei Wangen, dazwischen sieht man die Trommel
            slider.add(box(0.008, 0.125, 0.075, housing, side * 0.024, h - 0.072));
        slider.add(box(0.056, 0.012, 0.03, housing, 0, h + 0.053), chain.group, magnet);
        group.add(rail, slider);
        const glide = new Glide();

        const angle = THREE.MathUtils.degToRad(station.placement.rotation);
        let last = null;
        let speed = 0;
        return ({ state }, seconds) => {
            const moving = state?.box ?? state?.pots?.find(pot => !pot.at);
            if (!moving && state?.motor?.speed > 0) {   // leer, beim Testen
                speed = state.motor.speed;
            } else if (!moving || state?.motor?.speed === 0) {
                last = null;
            } else {
                const along = moving.x * Math.cos(angle) - moving.z * Math.sin(angle);
                if (last !== null && Math.abs(along - last) > 0.005)
                    speed = Math.sign(along - last) * 0.25;
                last = along;
            }
            if (!state?.commandId)
                speed = 0;
            texture.offset.x -= speed * seconds / STRIPE;

            const { along, reach, side, isHolding } = state?.slider ?? { along: 0, reach: 0, side: 1 };
            const [x, out] = glide.to(along, reach).step(seconds);
            rail.position.z = slider.position.z = side * home;
            slider.position.x = x;
            magnet.position.set(0, h + 0.045, -side * (out + 0.009));
            chain.group.rotation.y = side > 0 ? Math.PI : 0;   // fährt immer zur Station hin aus
            chain.set(out);
            magnet.material.emissiveIntensity = isHolding ? 1 : 0;
        };
    },

    // Offener Schacht: vier Pfosten, Kabine an zwei Schienen, oben der Motor.
    Lift(group, w, h, d) {
        const steel = material(0x7d878f, STEEL);
        for (const x of [-1, 1])
            for (const z of [-1, 1])
                group.add(box(0.02, h, 0.02, steel, x * (w / 2 - 0.01), 0, z * (d / 2 - 0.01)));
        for (const y of [0, h - 0.02])
            group.add(box(w, 0.02, d, steel, 0, y));
        for (const x of [-1, 1])
            group.add(box(0.012, h, 0.012, material(0xb0b8be, STEEL), x * w * 0.3, 0, -d / 2 + 0.02));   // Führung hinten
        const motor = cylinder(0.04, 0.04, 0.09, material(0x263238), 0, h - 0.13, -d * 0.3);
        group.add(motor);
        group.add(box(w - 0.01, h - 0.04, 0.004, material(0x90caf9, { transparent: true, opacity: 0.1, depthWrite: false }), 0, 0.02, d / 2));

        const cabin = new THREE.Group();
        const orange = material(0xff8f00);
        for (const side of [-1, 1])
            cabin.add(box(w - 0.06, 0.03, 0.012, orange, 0, -0.03, side * (d - 0.08) / 2));
        const spin = createRollers(cabin, w - 0.06, d - 0.1, 0);
        cabin.add(box(w - 0.06, 0.25, 0.012, orange, 0, 0, -d / 2 + 0.05));
        const rope = box(0.006, 1, 0.006, material(0x111111));   // Höhe 1, wird unten skaliert
        group.add(cabin, rope);

        const glide = new Glide();
        return ({ station, state }, seconds) => {
            const [height] = glide.to((state?.height ?? station.placement.y + 0.95) - station.placement.y).step(seconds);
            cabin.position.y = height;
            spin(state?.rollers ?? 0, seconds);
            rope.scale.y = Math.max(0.01, h - 0.1 - height - 0.25);
            rope.position.set(0, height + 0.25 + rope.scale.y / 2, -d / 2 + 0.05);
        };
    },

    // Unten die Maschine, darüber ein offenes Gestell. Der Korb fährt zum Beladen auf Höhe des Bands und zum Spülen hinunter.
    Dishwasher(group, w, h, d) {
        const [wall, bodyHeight] = [0.02, h * 0.54];
        const steel = material(0x9aa3ab, STEEL);
        group.add(box(w, wall, d, steel), box(w, bodyHeight, wall, steel, 0, 0, -d / 2 + wall / 2));
        for (const side of [-1, 1]) {
            group.add(box(wall, bodyHeight, d, steel, side * (w - wall) / 2));
            group.add(box(0.02, (side > 0 ? h : h * 0.8) - bodyHeight, 0.02, steel, side * (w / 2 - 0.01), bodyHeight, -d / 2 + 0.01));
        }
        group.add(box(w - 2 * wall, bodyHeight - wall, 0.006, material(0x90caf9, { transparent: true, opacity: 0.18, depthWrite: false }), 0, wall, d / 2));
        const water = box(w - 0.05, bodyHeight * 0.75, d - 0.05, material(0x4fa3d9, { transparent: true, opacity: 0.4, depthWrite: false }), 0, 0.03);
        const lid = new THREE.Group();   // Scharnier hinten
        lid.position.set(0, bodyHeight, -d / 2 + 0.01);
        lid.add(box(w, 0.015, d, steel, 0, 0, d / 2));
        group.add(water, lid);

        // Der Wendearm hängt an einer Schiene rechts oben: nach vorne bis übers Band, hinunter, zur Seite. Die Klaue dreht alles um.
        const orange = material(0xff8f00);
        const railX = w / 2 - 0.02;
        group.add(box(0.025, 0.02, d + 0.16, steel, railX, h - 0.02, 0.08));
        const [drop, boom] = [createChain(0.6, { drum: { y: 0.045 } }), createChain(0.4, { drum: { y: 0.045 } })];   // hinunter und zur Seite
        drop.group.rotation.x = Math.PI / 2;
        boom.group.rotation.y = -Math.PI / 2;
        const claw = new THREE.Group();
        claw.add(box(0.02, 0.05, 0.05, orange, 0.085, -0.025), box(0.012, 0.012, 0.17, orange, 0.075, -0.006));
        group.add(drop.group, boom.group, claw);

        const rack = new THREE.Group();
        const wire = material(0x1565c0);
        rack.add(box(w - 0.06, 0.006, d - 0.08, material(0x1565c0, { transparent: true, opacity: 0.5 })));
        for (const side of [-1, 1]) {
            rack.add(box(0.008, 0.06, d - 0.08, wire, side * (w / 2 - 0.034)));
            rack.add(box(w - 0.06, 0.06, 0.008, wire, 0, 0, side * (d / 2 - 0.044)));
        }
        // Alles steht kopfüber, sonst bliebe Wasser darin. Plätze 1 bis 3 links, 4 bis 6 rechts, ein Topf braucht eine ganze Seite.
        const turned = child => {
            child.rotation.x = Math.PI;
            rack.add(child);
            return child;
        };
        const pots = [1, 4].map(slot => ({ slot, pot: turned(createPot()) }));
        const boxes = Array.from({ length: 6 }, (_, i) => {
            const dish = createSteelBox();
            turned(dish.group).position.set((i < 3 ? -1 : 1) * w * 0.22, 0.1, (i % 3 - 1) * d * 0.27);
            return dish;
        });
        for (const { slot, pot } of pots)
            pot.position.set((slot === 1 ? -1 : 1) * w * 0.22, 0.14, 0);
        group.add(rack);

        const [glide, armGlide] = [new Glide(), new Glide()];
        let time = 0;
        return ({ station, state, vessels }, seconds) => {
            const [height] = glide.to((state?.height ?? station.placement.y + h * 0.79) - station.placement.y).step(seconds);
            rack.position.y = height;
            const { along, side, height: bottom } = state?.gripper ?? { along: 0, side: -d / 2 + 0.1, height: h * 0.85 };
            const [x, z, y] = armGlide.to(along, side, bottom + GRIP).step(seconds);
            claw.position.set(x, y, z);
            boom.group.position.set(railX, y, z);
            boom.set(Math.max(0, railX - x - 0.09));
            drop.group.position.set(railX, h - 0.02, z);
            drop.set(Math.max(0, h - 0.02 - y));
            const isInside = height + 0.16 < bodyHeight;
            lid.rotation.x = isInside ? 0 : -Math.PI / 2;
            time += seconds;
            water.visible = Boolean(state?.commandId) && isInside;
            water.material.opacity = 0.35 + 0.12 * Math.sin(time * 9);
            for (const { slot, pot } of pots)
                pot.visible = vessels.some(v => v.kind === 'Pot' && v.slot === slot);
            boxes.forEach((dish, i) => dish.show(vessels.find(v => v.kind === 'Box' && v.slot === i + 1)));
        };
    },

    // Platine im offenen Gehäuse. Blau blinkend = läuft, rot = abgestürzt, dunkel = meldet sich nicht.
    Controller(group, w, h, d) {
        const led = material(0x37474f, { emissive: 0x000000 });
        group.add(box(w, h, d * 0.4, material(0xeceff1), 0, 0, -d * 0.3));
        group.add(box(w * 0.62, h * 0.84, d * 0.12, material(0x14361f), 0, h * 0.08, 0));
        group.add(box(w * 0.4, h * 0.3, d * 0.2, material(0xb0b8be, STEEL), 0, h * 0.56, d * 0.1));   // Funkmodul
        group.add(box(w * 0.18, h * 0.08, d * 0.25, material(0x8d979f, STEEL), 0, h * 0.08, d * 0.1));   // USB
        for (const side of [-1, 1])
            group.add(box(w * 0.05, h * 0.7, d * 0.25, material(0x111111), side * w * 0.27, h * 0.15, d * 0.1));   // Pins
        group.add(box(w * 0.12, w * 0.12, d * 0.2, led, w * 0.12, h * 0.32, d * 0.12));
        let time = 0;
        return ({ state }, seconds) => {
            time += seconds;
            led.emissive.setHex(!state ? 0x000000 : state.error ? 0xff1744 : time % 1 < 0.5 ? 0x2979ff : 0x000000);
        };
    },

    Serving(group, w, h, d) {
        group.add(box(w, h, d, material(0x43a047)));
    },

    Counter(group, w, h, d) {
        const top = Math.min(0.04, h);
        if (h > top)
            group.add(box(w, h - top, d * 0.95, material(0xe4e0d8)));
        group.add(box(w, top, d, material(0x8a6b4f), 0, h - top));
    },

    Cupboard: (group, w, h, d, { shelf }, exit) =>
        createStorage(group, w, h, d, { color: 0xe4e0d8, inside: 0xf5efe2, exit, parts: [{ shelf, isFrozen: false }] }),
    Fridge: (group, w, h, d, { shelf }, exit) =>
        createStorage(group, w, h, d, { color: 0xcfd6db, inside: 0xf2f8fb, exit, parts: [{ shelf, isFrozen: false }] }),
    Freezer: (group, w, h, d, { shelf }, exit) =>
        createStorage(group, w, h, d, { color: 0xb8c9d6, inside: 0xd9ecf7, exit, parts: [{ shelf, isFrozen: true }] }),
    // Oben gekühlt, unten gefroren. Das Shuttle fährt vor beiden, im kühlen Teil.
    FridgeFreezer: (group, w, h, d, { shelf, freezerShelf }, exit) =>
        createStorage(group, w, h, d, { color: 0xcfd6db, inside: 0xf2f8fb, exit, parts: [{ shelf, isFrozen: false }, { shelf: freezerShelf, isFrozen: true }] }),

    PotStorage(group, w, h, d, { shelf }, exit) {
        const moveOpening = createCabinet(group, w, h, d, { color: 0xe4e0d8, inside: 0xf5efe2, shelf, exit });
        const show = createShelf(group, w, h, d, { parts: [{ shelf, isFrozen: false }], exit });
        const pots = Array.from({ length: shelf.columns * shelf.rows }, () => createPot());
        group.add(...pots);
        return ({ state, vessels }, seconds) => {
            moveOpening(state, seconds);
            show(state?.shuttle, seconds, (slot, _, position) => {
                pots[slot - 1].visible = slot !== state?.shuttle?.taken && vessels.some(v => v.slot === slot);
                pots[slot - 1].position.copy(position);
            });
        };
    },

    Sink(group, w, h, d) {
        group.add(box(w, h, d, material(0xe4e0d8)));
        group.add(box(w * 0.8, 0.005, d * 0.7, material(0x8d979f, STEEL), 0, h));
        group.add(box(w * 0.6, 0.006, d * 0.5, material(0x5c6770, STEEL), 0, h));
        group.add(cylinder(0.012, 0.012, 0.25, material(0xb0b8be, STEEL), 0, h, -d * 0.4));
        group.add(box(0.02, 0.02, d * 0.35, material(0xb0b8be, STEEL), 0, h + 0.24, -d * 0.24));
    },

    Wall(group, w, h, d) {
        group.add(box(w, h, d, material(0xf3efe6, { transparent: true, opacity: 0.55 })));
    },
};

// exit: nur Schränke. Wo es zum Band hinausgeht, von der Mitte der Unterseite aus gesehen.
export function createModel(station, exit = { x: 0, y: 0, z: 0, wall: null }) {
    const group = new THREE.Group();
    const { width, height, depth } = station.placement;
    const shape = SHAPES[station.kind] ?? SHAPES.Counter;   // neuere Api als Webseite: lieber ein Klotz als nichts
    const update = shape(group, width, height, depth, station, exit) ?? (() => {});
    group.traverse(child => { child.castShadow = child.receiveShadow = child.isMesh && !child.material.transparent; });
    return { group, update };
}

// Behälter mit einer Zutat, im Schrank oder unterwegs zum Topf.
export function createContainer() {
    const [width, height, depth] = [0.12, 0.12, 0.13];
    const group = new THREE.Group();
    const content = box(width * 0.92, 1, depth * 0.92, material(0xffffff));   // Höhe 1, wird unten skaliert
    group.add(box(width, height, depth, material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false })),
        box(width * 0.5, 0.02, 0.004, material(0x37474f), 0, height * 0.75, depth / 2), content);   // Griff für die Gabel
    return {
        group,
        fill(item) {
            content.material.color.setHSL(hueOf(item.productId), 0.7, 0.5);
            content.scale.y = height * 0.95 * Math.max(0.06, fillLevel(item));
            content.position.y = 0.003 + content.scale.y / 2;
        },
    };
}

// Lässt sich um den Punkt kippen, an dem der Greifer zupackt (GripperRail.GripHeight).
export function createTiltable(model) {
    const [group, pivot] = [new THREE.Group(), new THREE.Group()];
    pivot.position.y = GRIP;
    model.group.position.y = -GRIP;
    pivot.add(model.group);
    group.add(pivot);
    return { ...model, group, pivot };
}

export function createPot() {
    const pot = new THREE.Group();
    const steel = material(0xb9c2c9, { ...STEEL, side: THREE.DoubleSide });
    pot.add(cylinder(0.11, 0.11, 0.13, steel, 0, 0, 0, true));
    pot.add(cylinder(0.11, 0.11, 0.006, steel));
    for (const side of [-1, 1])   // zwei Griffe außen, innen bleibt der Topf frei
        pot.add(box(0.034, 0.012, 0.05, material(0x2b2f33), side * 0.124, 0.1));
    pot.traverse(child => { child.castShadow = child.isMesh; });
    return pot;
}

// Ein Topf, in dem man sieht, wie viel darin ist: unten das Feste, darüber Wasser.
export function createFilledPot() {
    const group = createPot();
    const layer = (color, options) => {
        const mesh = cylinder(0.106, 0.106, 1, material(color, options));   // Höhe 1, wird unten skaliert
        mesh.scale.y = 0.001;
        group.add(mesh);
        return mesh;
    };
    const [food, water] = [layer(0xe0a53f), layer(0x5fb4dc, { transparent: true, opacity: 0.75, roughness: 0.15 })];
    const show = (mesh, height, step) => {
        mesh.scale.y += (Math.max(0.0005, Math.min(0.12, height)) - mesh.scale.y) * step;
        mesh.position.y = 0.007 + mesh.scale.y / 2;
        mesh.visible = mesh.scale.y > 0.001;
    };
    return {
        group,
        fill(filled, clear, step) {   // Meter. clear: so viel davon ist klares Wasser
            show(food, filled - clear, step);
            show(water, filled, step);
            water.visible &&= clear > 0.002;   // der Rest am Boden fällt zwischen den Nudeln nicht auf
        },
    };
}

// Eine leere Dose im Schrank oder im Spülkorb. Braun = schon benutzt. Einfacher als createBox, weil es viele davon gibt.
function createSteelBox() {
    const group = new THREE.Group();
    const steel = material(0xb9c2c9, STEEL);
    group.add(box(0.12, 0.09, 0.12, steel), box(0.105, 0.002, 0.105, material(0x59636b), 0, 0.0895));   // der dunkle Fleck ist die Öffnung
    group.visible = false;
    return {
        group,
        show(vessel) {
            group.visible = Boolean(vessel);
            if (vessel)
                steel.color.setHex(vessel.soil === 'Clean' ? 0xb9c2c9 : 0xa1784f);
        },
    };
}

// Die Dose aus Edelstahl, in der eine Zutat zum Topf fährt.
export function createBox() {
    const group = new THREE.Group();
    const wall = material(0xb9c2c9, { ...STEEL, side: THREE.DoubleSide });
    const size = 0.13;
    const height = 0.09;
    group.add(box(size, 0.005, size, wall));
    for (const side of [-1, 1])
        group.add(box(0.004, height, size, wall, side * size / 2), box(size, height, 0.004, wall, 0, 0, side * size / 2));
    const fill = box(size * 0.92, height * 0.7, size * 0.92, material(0xd9a441), 0, 0.006);
    group.add(fill);
    return { group, setFull: isFull => { fill.visible = isFull; } };
}

// Schild, das immer zur Kamera schaut. Der Text ist ein kleines Bild auf einer Canvas, so breit wie nötig.
const LABEL = { minWidth: 256, maxWidth: 560, height: 112, metersPerPixel: 0.0015, titleFont: '600 46px system-ui, sans-serif', font: '38px system-ui, sans-serif' };

export function createLabel() {
    const canvas = document.createElement('canvas');
    canvas.height = LABEL.height;
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.generateMipmaps = false;   // sonst wird die Schrift aus der Entfernung matschig
    texture.minFilter = THREE.LinearFilter;
    const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture, depthTest: false, transparent: true }));
    sprite.renderOrder = 1;

    let drawn = null;
    const COLORS = { '': '#ffffff', busy: '#ffcc80', bad: '#ff8a80' };
    return {
        sprite,
        set(title, text, tone) {
            const key = `${title}|${text}|${tone}`;
            if (key === drawn)
                return;
            drawn = key;
            const g = canvas.getContext('2d');
            g.font = LABEL.titleFont;
            const titleWidth = g.measureText(title).width;
            g.font = LABEL.font;
            const space = LABEL.maxWidth - 24;
            while (g.measureText(text).width > space)
                text = text.slice(0, -2).trimEnd() + '…';
            canvas.width = Math.min(LABEL.maxWidth, Math.max(LABEL.minWidth, titleWidth + 24, g.measureText(text).width + 24));   // leert sie auch
            texture.dispose();   // andere Größe, sonst behält die Grafikkarte die alte
            sprite.scale.set(canvas.width * LABEL.metersPerPixel, LABEL.height * LABEL.metersPerPixel, 1);
            const middle = canvas.width / 2;

            g.fillStyle = 'rgba(20, 24, 28, .8)';
            g.beginPath();
            g.roundRect(0, 0, canvas.width, canvas.height, 16);
            g.fill();
            g.textAlign = 'center';
            g.fillStyle = '#ffffff';
            g.font = LABEL.titleFont;
            g.fillText(title, middle, text ? 48 : 72, space);   // letzter Wert: höchstens so breit, sonst staucht er
            g.fillStyle = COLORS[tone];
            g.font = LABEL.font;
            g.fillText(text, middle, 94);
            texture.needsUpdate = true;
        },
        dispose() {
            texture.dispose();
            sprite.material.dispose();
        },
    };
}
