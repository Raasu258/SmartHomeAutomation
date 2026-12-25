// Verbindungen zwischen den Stationen: Wasserleitung, Abfluss, Rollenbahnen von der Luke zum Band oder Aufzug und Kabel zu den Steuerungen.
// Ihr Weg steht nicht im Bauplan, sondern ergibt sich daraus, wo die Stationen stehen.
import * as THREE from 'three';
import { material, box, STEEL } from './shapes.js';
import { handsOver, isOnMains } from './kinds.js';
import { createRollers } from './models.js';

export class Links {
    #scene; #key = ''; #links = [];   // { id, group, update? }

    constructor(scene) {
        this.#scene = scene;
    }

    show(live) {
        // Neu bauen nur, wenn etwas verschoben, dazugekommen oder weg ist.
        const key = JSON.stringify(live.stations.map(({ station: s }) => [s.id, s.placement, s.access, s.controllerId]));
        if (key !== this.#key) {
            this.#key = key;
            this.#clear();
            this.#build(live.stations.map(s => s.station));
        }
        for (const { id, update } of this.#links)
            update?.(live.stations.find(s => s.station.id === id)?.state, live);
    }

    animate(seconds) {
        for (const { animate } of this.#links)
            animate?.(seconds);
    }

    #build(stations) {
        const sinks = stations.filter(s => s.kind === 'Sink').map(s => s.placement);
        const controllers = stations.filter(s => s.kind === 'Controller');
        stations.filter(s => s.controllerId).forEach((device, lane) => {
            const index = controllers.findIndex(c => c.id === device.controllerId);
            this.#add(device.id, createCable(routeToDevice(controllers[index].placement, bodyOf(device), lane), CABLES[index % CABLES.length]));
        });
        for (const station of stations) {
            if (isOnMains(station.kind) && sinks.length > 0)
                this.#add(station.id, createPipe(routeFromSink(station.placement, sinks)));
            if (station.kind === 'Drain' && sinks.length > 0)
                this.#add(station.id, createWastePipe(routeToSink(station.placement, sinks)));
            if (handsOver(station.kind) && station.kind !== 'Dishwasher' && station.access?.isConnected && gapOf(station, stations))   // sie hat einen Wendearm
                this.#add(station.id, createFeeder(...gapOf(station, stations), station.access.liftId));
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

// Graues Abflussrohr. Leuchtet, während gepumpt wird.
function createWastePipe(points) {
    const grey = material(0x90979c, { emissive: 0x2196f3, emissiveIntensity: 0 });
    return {
        group: createTube(points, 0.014, grey),
        update(state) {
            grey.emissiveIntensity = state?.flow > 0 ? 0.5 : 0;
        },
    };
}

// An der Wand entlang zur Spüle, dicht unter der Wasserleitung. Es endet offen über dem Becken: So kann aus dem Abfluss nichts zurücklaufen.
function routeToSink(drain, sinks) {
    const sink = nearest(sinks, drain);
    const start = backOf(drain);
    const [x, y, z] = [sink.x + Math.sign(drain.x - sink.x) * sink.width * 0.22, drain.y + 0.075, sink.z - sink.depth / 2 + 0.03];
    const inside = sink.z - sink.depth * 0.18;
    return [
        new THREE.Vector3(start.x, y, start.z),
        new THREE.Vector3(start.x, y, z),
        new THREE.Vector3(x, y, z),
        new THREE.Vector3(x, y, inside),
        new THREE.Vector3(x, sink.y + sink.height + 0.03, inside),
    ];
}

const nearest = (places, { x, z }) => places.toSorted((a, b) => Math.hypot(a.x - x, a.z - z) - Math.hypot(b.x - x, b.z - z))[0];

// Von der nächsten Spüle hoch, an der Wand entlang, dann von hinten in den Wasseranschluss.
function routeFromSink(water, sinks) {
    const sink = nearest(sinks, water);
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

// ---- Rollenbahn: bringt etwas von der Luke eines Schranks aufs Band oder in den Aufzug ----

// Der Abstand zwischen der Öffnung und dem Band oder der Kabine. null = so dicht, dass die Rollen von beiden reichen.
function gapOf(station, stations) {
    const [hatch, exit] = [hatchOf(station, stations), exitOf(station, stations)];
    const way = exit.clone().sub(hatch);
    const lift = stations.find(s => s.id === station.access.liftId);
    const belt = stations.find(s => s.kind === 'Transporter');
    const inside = station.shelf ? station.shelf.cellWidth / 2 + 0.02 : 0.08;
    const beyond = lift ? lift.placement.width / 2 - 0.03 : wallOf(station, stations) === 'front' ? belt.placement.depth / 2 : 0;
    if (way.length() - inside - beyond < 0.05)
        return null;
    const direction = way.clone().normalize();
    return [hatch.clone().addScaledVector(direction, inside), exit.clone().addScaledVector(direction, -beyond)];
}

function createFeeder(from, to, liftId) {
    const group = new THREE.Group();
    const [length, width] = [from.distanceTo(to), 0.15];
    const spin = createRollers(group, length, width, 0);
    for (const side of [-1, 1])
        group.add(box(length, 0.03, 0.008, material(0x7d878f, STEEL), 0, -0.03, side * width / 2));
    group.position.copy(from).lerp(to, 0.5);
    group.rotation.y = -Math.atan2(to.z - from.z, to.x - from.x);   // x zeigt von der Luke hinaus
    let direction = 0;
    return {
        group,
        update(state, live) {
            // Am Aufzug laufen sie mit, wenn die Kabine auf dieser Höhe steht und dort etwas hinein- oder hinausrollt.
            const lift = live.stations.find(s => s.station.id === liftId)?.state;
            const isLiftHere = lift?.rollers && Math.abs(lift.height - from.y) < 0.03;
            direction = state?.rollers || (isLiftHere ? -lift.rollers : 0);
        },
        animate: seconds => spin(direction, seconds),
    };
}

// Wohin ein Schrank etwas hinausschiebt: in den Aufzug oder aufs Band. null = ohne Band
function exitOf({ placement, access }, stations) {
    const belt = stations.find(s => s.kind === 'Transporter')?.placement;
    if (!belt)
        return null;
    const surface = belt.y + belt.height;
    const lift = stations.find(s => s.id === access?.liftId)?.placement;
    const { x, z } = lift ?? closestOnBelt(belt, placement);
    // Dieselbe Rechnung wie BeltAccess.HatchHeight auf dem Server.
    const lowest = placement.y + 0.05;
    const y = Math.min(Math.max(surface, lowest), Math.max(lowest, placement.y + placement.height - 0.25));
    return new THREE.Vector3(x, y, z);
}

// Durch welche Wand es hinausgeht: die, hinter der Aufzug oder Band liegen.
export function wallOf(station, stations) {
    const exit = exitOf(station, stations);
    if (!exit)
        return null;
    const { x, z, width, rotation } = station.placement;
    const angle = THREE.MathUtils.degToRad(rotation);
    const [dx, dz] = [exit.x - x, exit.z - z];
    const along = dx * Math.cos(angle) - dz * Math.sin(angle);
    if (Math.abs(along) > width / 2)
        return along < 0 ? 'left' : 'right';
    return dx * Math.sin(angle) + dz * Math.cos(angle) < 0 ? 'back' : 'front';
}

// Die Luke: der Punkt im Schrank, der dem Ausgang am nächsten ist. Wie SimulatedKitchen.HandoverPoint.
export function hatchOf(station, stations) {
    const exit = exitOf(station, stations);
    if (!exit)
        return null;
    const { x, z, width, depth, rotation } = station.placement;
    const angle = THREE.MathUtils.degToRad(rotation);
    const [sin, cos] = [Math.sin(angle), Math.cos(angle)];
    const [dx, dz] = [exit.x - x, exit.z - z];
    const { shelf } = station;
    const wall = shelf ? shelf.cellWidth / 2 + 0.02 : 0.08;
    const [maxAlong, maxSide] = [Math.max(0, width / 2 - wall), Math.max(0, depth / 2 - wall)];
    const along = THREE.MathUtils.clamp(dx * cos - dz * sin, -maxAlong, maxAlong);
    // Schränke: im Gang vor den Fächern, direkt hinter der Öffnung.
    const side = shelf ? depth / 2 - shelf.aisle / 2 : THREE.MathUtils.clamp(dx * sin + dz * cos, -maxSide, maxSide);
    return new THREE.Vector3(x + along * cos + side * sin, exit.y, z - along * sin + side * cos);
}

// ---- Kabel von der Steuerung zum Gerät ----

const CABLES = [0xff8f00, 0x8e24aa, 0x00897b, 0x3949ab, 0xc2185b, 0x5d4037];   // jede Steuerung hat ihre Farbe

// Leuchtet, wenn das Gerät arbeitet, und wird grau, wenn es sich nicht meldet.
function createCable(points, color) {
    const mat = material(color, { emissive: color, emissiveIntensity: 0 });
    return {
        group: createTube(points, 0.004, mat),
        update(state) {
            mat.color.setHex(state ? color : 0x757575);
            mat.emissiveIntensity = state?.commandId ? 0.9 : 0;
        },
    };
}

// Über der Spülmaschine ist nur ein offenes Gestell, der Anschluss sitzt unten am Gehäuse.
const bodyOf = ({ kind, placement }) => kind === 'Dishwasher' ? { ...placement, height: placement.height * 0.54 } : placement;

// Unter der Steuerung heraus, an der Wand entlang bis über das Gerät, hinunter, dann von hinten hinein.
// lane: Jedes Kabel liegt ein Stück tiefer, damit man sie auseinanderhalten kann.
function routeToDevice(controller, device, lane) {
    const y = controller.y - 0.03 - lane * 0.014;
    const x = controller.x + ((lane % 7) - 3) * 0.016;
    const end = backOf(device);
    const endY = Math.min(Math.max(y, device.y + 0.03), device.y + device.height - 0.03);
    return [
        new THREE.Vector3(x, controller.y, controller.z),
        new THREE.Vector3(x, y, controller.z),
        new THREE.Vector3(end.x, y, controller.z),
        new THREE.Vector3(end.x, endY, controller.z),
        new THREE.Vector3(end.x, endY, end.z),
    ];
}

// Dieselbe Rechnung wie BeltTrack.ClosestTo auf dem Server.
function closestOnBelt(belt, { x, z }) {
    const angle = THREE.MathUtils.degToRad(belt.rotation);
    const [ax, az] = [Math.cos(angle), -Math.sin(angle)];
    const along = THREE.MathUtils.clamp((x - belt.x) * ax + (z - belt.z) * az, -belt.width / 2, belt.width / 2);
    return { x: belt.x + along * ax, z: belt.z + along * az };
}
