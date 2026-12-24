// Verbindungen zwischen den Stationen: Wasserleitung und Rutschen vom Schrank aufs Band.
// Sie stehen nicht im Bauplan, sondern ergeben sich daraus, wo die Stationen stehen.
import * as THREE from 'three';
import { material, box, STEEL } from './shapes.js';
import { isStorage } from './kinds.js';

export class Links {
    #scene; #key = ''; #links = [];   // { id, group, update? }

    constructor(scene) {
        this.#scene = scene;
    }

    show(live) {
        // Neu bauen nur, wenn etwas verschoben, dazugekommen oder weg ist.
        const key = JSON.stringify(live.stations.map(({ station: s }) => [s.id, s.placement, s.isAtBelt]));
        if (key !== this.#key) {
            this.#key = key;
            this.#clear();
            this.#build(live.stations.map(s => s.station));
        }
        for (const { id, update } of this.#links)
            update?.(live.stations.find(s => s.station.id === id)?.state);
    }

    #build(stations) {
        const sinks = stations.filter(s => s.kind === 'Sink').map(s => s.placement);
        const belt = stations.find(s => s.kind === 'Transporter')?.placement;
        for (const station of stations) {
            if (station.kind === 'Water' && sinks.length > 0)
                this.#add(station.id, createPipe(routeFromSink(station.placement, sinks)));
            if (isStorage(station.kind) && station.isAtBelt)
                this.#add(station.id, createChute(...routeToBelt(station.placement, belt)));
        }
    }

    #add(id, link) {
        this.#scene.add(link.group);
        this.#links.push({ id, ...link });
    }

    #clear() {
        for (const { group } of this.#links) {
            group.removeFromParent();
            group.traverse(child => { child.geometry?.dispose(); child.material?.dispose(); });
        }
        this.#links = [];
    }
}

// Rohr oder Kabel durch mehrere Punkte, mit runden Ecken.
function createTube(points, radius, mat) {
    const group = new THREE.Group();
    for (let i = 1; i < points.length; i++) {
        const [from, to] = [points[i - 1], points[i]];
        const length = from.distanceTo(to);
        if (length < 0.001)
            continue;
        const tube = new THREE.Mesh(new THREE.CylinderGeometry(radius, radius, length, 12), mat);
        tube.position.copy(from).lerp(to, 0.5);
        tube.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), to.clone().sub(from).normalize());
        const joint = new THREE.Mesh(new THREE.SphereGeometry(radius * 1.4, 12, 8), mat);
        joint.position.copy(to);
        group.add(tube, joint);
    }
    return group;
}

// ---- Wasser ----

// Der rote Hebel ist der Absperrhahn. Wie bei echten: längs zum Rohr = offen, quer = zu.
function createPipe(points) {
    const copper = material(0xb87333, { ...STEEL, emissive: 0x2196f3, emissiveIntensity: 0 });
    const group = createTube(points, 0.012, copper);
    const tap = new THREE.Group();
    tap.position.copy(points[0]).lerp(points[1], 0.5);
    const lever = box(0.018, 0.1, 0.012, material(0xd32f2f), 0, 0, 0.03);
    tap.add(box(0.05, 0.04, 0.04, material(0x9aa3ab, STEEL), 0, -0.02), lever);
    group.add(tap);
    return {
        group,
        update(state) {
            copper.emissiveIntensity = state?.flow > 0 ? 0.5 : 0;
            lever.rotation.z = state?.pressure === 0 ? Math.PI / 2 : 0;
        },
    };
}

// Von der nächsten Spüle hoch, an der Wand entlang, dann von hinten in den Wasseranschluss.
function routeFromSink(water, sinks) {
    const distance = sink => Math.hypot(sink.x - water.x, sink.z - water.z);
    const sink = sinks.toSorted((a, b) => distance(a) - distance(b))[0];
    const end = backOf(water);
    const z = sink.z - sink.depth / 2 + 0.03;
    const y = water.y + 0.12;
    const x = sink.x + Math.sign(water.x - sink.x) * sink.width * 0.3;
    return [
        new THREE.Vector3(x, sink.y + sink.height, z),
        new THREE.Vector3(x, sink.y + sink.height + 0.12, z),
        new THREE.Vector3(end.x, y, z),
        new THREE.Vector3(end.x, y, end.z),
    ];
}

// Dort sitzen bei allen Geräten Rohr und Gestell.
function backOf(place) {
    const angle = THREE.MathUtils.degToRad(place.rotation);
    const back = place.depth * 0.45;
    return { x: place.x - Math.sin(angle) * back, z: place.z - Math.cos(angle) * back };
}

// ---- Rutsche: Hier kommt die Dose aus dem Schrank aufs Band ----

function createChute(from, to) {
    const group = new THREE.Group();
    const acrylic = material(0x90caf9, { transparent: true, opacity: 0.35, depthWrite: false });
    const length = from.distanceTo(to);
    const width = 0.15;
    group.add(box(width, 0.006, length, acrylic));
    for (const side of [-1, 1])
        group.add(box(0.006, 0.04, length, acrylic, side * width / 2));
    group.position.copy(from).lerp(to, 0.5);
    group.lookAt(to);
    return { group };
}

function routeToBelt(storage, belt) {
    const end = closestOnBelt(belt, storage);
    const [dx, dz] = [end.x - storage.x, end.z - storage.z];
    const distance = Math.hypot(dx, dz) || 1;
    // Bis dorthin reicht der Schrank selbst (als Kreis gerechnet, das genügt fürs Bild).
    const inside = Math.min(distance * 0.9, Math.min(storage.width, storage.depth) / 2);
    const top = belt.y + belt.height;
    const y = Math.min(Math.max(top + 0.25, storage.y + 0.02), storage.y + storage.height - 0.05);
    return [
        new THREE.Vector3(storage.x + dx / distance * inside, y, storage.z + dz / distance * inside),
        new THREE.Vector3(end.x, top + 0.01, end.z),
    ];
}

// Dieselbe Rechnung wie BeltTrack.ClosestTo auf dem Server.
function closestOnBelt(belt, { x, z }) {
    const angle = THREE.MathUtils.degToRad(belt.rotation);
    const [ax, az] = [Math.cos(angle), -Math.sin(angle)];
    const along = THREE.MathUtils.clamp((x - belt.x) * ax + (z - belt.z) * az, -belt.width / 2, belt.width / 2);
    return { x: belt.x + along * ax, z: belt.z + along * az };
}
