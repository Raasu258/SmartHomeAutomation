// Die 3D-Ansicht: Szene, Kamera, Auswählen und Verschieben. Kennt die Api nicht, sondern meldet nur, was passiert ist
// (onSelect, onMove). show(live) zeichnet den Stand vom Server.
import * as THREE from 'three';
import { OrbitControls } from '../lib/OrbitControls.js';
import { createModel, createPot, createBox, createPipe, createLabel } from './models.js';
import { KINDS, describeState } from './kinds.js';

const SNAP = 0.05;          // Raster beim Verschieben, Meter
const CLICK_TOLERANCE = 5;  // Pixel: darunter ist es ein Klick, darüber ein Ziehen

// Bekommen nur ein Schild, wenn sie ausgewählt sind oder etwas nicht stimmt. Sonst sieht man vor Schildern die Küche nicht.
const QUIET = ['Transporter', 'Cupboard', 'Fridge', 'Freezer'];

export class KitchenScene {
    onSelect = () => {};
    onMove = () => {};       // (id, x, z)
    canMove = false;         // nur im Baumodus

    #container; #renderer; #controls; #outline;
    #scene = new THREE.Scene();
    #camera = new THREE.PerspectiveCamera(45, 1, 0.2, 60);
    #items = new Map();      // Id → { live, key, group, update, label }
    #pot = createPot();
    #potTarget = null;
    #box = createBox();
    #boxTarget = null;       // { position, tilt, turn }
    #pipes = { key: '', items: [] };
    #selectedId = null;
    #drag = null;            // { id, plane, offset, moved, startX, startY }
    #lastFrame = performance.now();
    #framed = false;

    // Wirft, wenn der Browser kein WebGL kann.
    constructor(container) {
        this.#container = container;
        this.#renderer = new THREE.WebGLRenderer({ antialias: true });
        this.#renderer.setPixelRatio(Math.min(2, devicePixelRatio));
        this.#renderer.shadowMap.enabled = true;
        container.append(this.#renderer.domElement);

        this.#scene.background = new THREE.Color(0xdfe5e8);
        this.#scene.fog = new THREE.Fog(0xdfe5e8, 10, 22);   // blendet den Boden aus, statt ihn abzuschneiden
        this.#scene.add(new THREE.HemisphereLight(0xffffff, 0x9a917f, 2));
        const sun = new THREE.DirectionalLight(0xffffff, 2);
        sun.position.set(3, 6, 5);
        sun.castShadow = true;
        sun.shadow.mapSize.set(2048, 2048);
        Object.assign(sun.shadow.camera, { left: -6, right: 6, top: 6, bottom: -6 });
        sun.shadow.bias = -0.0005;
        this.#scene.add(sun);

        const floor = new THREE.Mesh(new THREE.PlaneGeometry(40, 40), new THREE.MeshStandardMaterial({ color: 0xc9c3b8 }));
        floor.rotation.x = -Math.PI / 2;
        floor.position.y = -0.01;
        floor.receiveShadow = true;
        const grid = new THREE.GridHelper(40, 40, 0x9e988c, 0xb7b1a6);   // ein Kästchen = 1 m
        this.#scene.add(floor, grid, this.#pot, this.#box.group);
        this.#pot.visible = this.#box.group.visible = false;
        this.#box.group.rotation.order = 'YXZ';   // erst zum Topf drehen, dann kippen

        this.#camera.position.set(0, 2.6, 5);
        this.#controls = new OrbitControls(this.#camera, this.#renderer.domElement);
        this.#controls.target.set(0, 1, 0);
        this.#controls.maxPolarAngle = Math.PI / 2 - 0.02;   // nicht unter den Boden

        const canvas = this.#renderer.domElement;
        canvas.addEventListener('pointerdown', e => this.#pointerDown(e));
        canvas.addEventListener('pointermove', e => this.#pointerMove(e));
        canvas.addEventListener('pointerup', e => this.#pointerUp(e));
        canvas.addEventListener('pointercancel', () => this.#cancelDrag());

        new ResizeObserver(() => this.#resize()).observe(container);
        this.#renderer.setAnimationLoop(now => this.#frame(now));
    }

    show(live) {
        const ids = new Set(live.stations.map(s => s.station.id));
        for (const id of [...this.#items.keys()])
            if (!ids.has(id)) this.#remove(id);

        for (const entry of live.stations) {
            // Neu bauen nur, wenn sich die Form ändert. Verschieben und Zustand gehen ohne.
            const { station } = entry;
            const { width, height, depth } = station.placement;
            const key = [station.kind, width, height, depth, station.unit, station.capacity].join('|');
            if (this.#items.get(station.id)?.key !== key) {
                this.#remove(station.id);
                this.#add(entry, key);
            }
            const item = this.#items.get(station.id);
            item.live = entry;
            if (this.#drag?.id !== station.id)
                place(item.group, station.placement);
            this.#updateLabel(item);
        }

        this.#potTarget = this.#findPot(live);
        this.#boxTarget = this.#findBox(live);
        this.#showPipes(live);
        this.#markSelected();
        if (!this.#framed && live.stations.length > 0) {
            this.#framed = true;
            this.frameAll();
        }
    }

    select(id) {
        this.#selectedId = id;
        this.#markSelected();
        for (const item of this.#items.values())
            this.#updateLabel(item);
    }

    // Kamera so weit weg, dass alles zu sehen ist.
    frameAll() {
        const bounds = new THREE.Box3();
        for (const { group } of this.#items.values())
            bounds.expandByObject(group);
        if (bounds.isEmpty())
            return;
        const center = bounds.getCenter(new THREE.Vector3());
        const size = bounds.getSize(new THREE.Vector3());
        const halfFov = THREE.MathUtils.degToRad(this.#camera.fov / 2);
        const distance = Math.max(size.y, size.x / this.#camera.aspect) / 2 / Math.tan(halfFov) + size.z / 2;
        this.#controls.target.copy(center);
        this.#camera.position.copy(center).add(new THREE.Vector3(0, 0.4, 1).normalize().multiplyScalar(distance * 1.15));
    }

    // Wohin die Kamera schaut, auf dem Boden. Dort landen neue Sachen.
    get focus() {
        return { x: snap(this.#controls.target.x), z: snap(this.#controls.target.z) };
    }

    #add(live, key) {
        const { group, update } = createModel(live.station);
        const label = createLabel();
        const potHeight = ['Hob', 'Serving'].includes(live.station.kind) ? 0.17 : 0;   // sonst verdeckt es den Topf
        label.sprite.position.y = live.station.placement.height + potHeight + 0.12;
        group.add(label.sprite);
        group.userData.id = live.station.id;
        this.#scene.add(group);
        this.#items.set(live.station.id, { live, key, group, update, label });
    }

    #remove(id) {
        const item = this.#items.get(id);
        if (!item)
            return;
        this.#scene.remove(item.group);
        item.label.dispose();
        item.group.traverse(child => {   // Three.js gibt Grafikspeicher nicht von selbst frei
            if (child.isMesh) {
                child.geometry.dispose();
                child.material.map?.dispose();
                child.material.dispose();
            }
        });
        this.#items.delete(id);
    }

    #updateLabel({ live, label }) {
        const { station } = live;
        const { text, tone } = live.isDevice ? describeState(live) : { text: '', tone: '' };
        label.sprite.visible = station.id === this.#selectedId || station.kind === 'Serving'
            || (live.isDevice && (!QUIET.includes(station.kind) || tone === 'bad'));
        label.set(station.name, text, tone);
    }

    #markSelected() {
        this.#outline?.removeFromParent();
        this.#outline?.dispose();
        this.#outline = null;
        const item = this.#items.get(this.#selectedId);
        if (!item)
            return;
        const { width, height, depth } = item.live.station.placement;
        const box = new THREE.Box3(new THREE.Vector3(-width / 2, 0, -depth / 2), new THREE.Vector3(width / 2, height, depth / 2));
        this.#outline = new THREE.Box3Helper(box, 0xff6f00);
        item.group.add(this.#outline);
    }

    // Der Transport meldet, wo der Topf ist. Ohne Transport stellt ihn ein Mensch dorthin, wo gerade gearbeitet wird.
    #findPot(live) {
        const surface = station => station.placement.y + (['Hob', 'Serving'].includes(station.kind) ? station.placement.height : 0.02);
        const places = live.stations.map(s => s.station)
            .filter(s => s.kind === 'Serving' || (KINDS[s.kind]?.device && !QUIET.includes(s.kind)));

        const moving = live.stations.find(s => s.state?.potX != null);
        if (moving) {
            const { potX: x, potZ: z } = moving.state;
            const distance = s => Math.hypot(s.placement.x - x, s.placement.z - z);
            const at = places.find(s => distance(s) < 0.02);
            return new THREE.Vector3(x, at ? surface(at) : beltSurface(moving.station), z);
        }
        const run = live.run;
        if (!run || !['Cooking', 'WaitingForPerson', 'Faulted'].includes(run.status))
            return null;
        const worked = run.steps.slice(0, run.currentStep + 1).reverse().find(step => places.some(s => s.id === step.stationId));
        const at = places.find(s => s.id === worked?.stationId);
        return at ? new THREE.Vector3(at.placement.x, surface(at), at.placement.z) : null;
    }

    #findBox(live) {
        const belt = live.stations.find(s => s.state?.box);
        if (!belt)
            return null;
        const { x, z, isFull, isTipping } = belt.state.box;
        this.#box.setFull(isFull);
        const position = new THREE.Vector3(x, beltSurface(belt.station), z);
        const pot = this.#potTarget;
        if (!isTipping || !pot)
            return { position, tilt: 0, turn: 0 };

        // Über den Rand des Topfs heben und zu ihm hin auskippen.
        const turn = Math.atan2(pot.x - x, pot.z - z);
        const above = new THREE.Vector3(pot.x - Math.sin(turn) * 0.13, pot.y + 0.24, pot.z - Math.cos(turn) * 0.13);
        return { position: above, tilt: 2, turn };
    }

    // Jeder Wasseranschluss bekommt eine Leitung von der nächsten Spüle. Neu gebaut wird nur, wenn etwas verschoben wurde.
    #showPipes(live) {
        const sinks = live.stations.filter(s => s.station.kind === 'Sink').map(s => s.station.placement);
        const waters = live.stations.filter(s => s.station.kind === 'Water');
        const key = JSON.stringify([sinks, waters.map(w => w.station.placement)]);
        if (key !== this.#pipes.key) {
            for (const { group } of this.#pipes.items) {
                group.removeFromParent();
                group.traverse(child => { child.geometry?.dispose(); child.material?.dispose(); });
            }
            this.#pipes = { key, items: sinks.length === 0 ? [] : waters.map(({ station }) => {
                const pipe = createPipe(route(station.placement, sinks));
                this.#scene.add(pipe.group);
                return { id: station.id, ...pipe };
            }) };
        }
        for (const { id, update } of this.#pipes.items)
            update(waters.find(w => w.station.id === id)?.state);
    }

    #frame(now) {
        const seconds = Math.min(0.1, (now - this.#lastFrame) / 1000);
        this.#lastFrame = now;
        for (const item of this.#items.values())
            item.update(item.live, seconds);

        // Der Server meldet den Topf nur einmal pro Sekunde. Dazwischen gleitet er hin.
        if (this.#potTarget) {
            if (this.#pot.visible)
                this.#pot.position.lerp(this.#potTarget, Math.min(1, seconds * 4));
            else
                this.#pot.position.copy(this.#potTarget);
        }
        this.#pot.visible = this.#potTarget !== null;
        this.#moveBox(seconds);

        this.#controls.update();
        this.#renderer.render(this.#scene, this.#camera);
    }

    #moveBox(seconds) {
        const { group } = this.#box;
        const target = this.#boxTarget;
        if (target) {
            const step = group.visible ? Math.min(1, seconds * 4) : 1;
            group.position.lerp(target.position, step);
            group.rotation.x += (target.tilt - group.rotation.x) * step;
            if (target.tilt > 0)
                group.rotation.y = target.turn;
        }
        group.visible = target !== null;
    }

    #resize() {
        const { clientWidth: width, clientHeight: height } = this.#container;
        if (width === 0 || height === 0)
            return;
        this.#renderer.setSize(width, height);
        this.#camera.aspect = width / height;
        this.#camera.updateProjectionMatrix();
    }

    // ---- Auswählen und Verschieben ----

    #ray(event) {
        const area = this.#renderer.domElement.getBoundingClientRect();
        const pointer = new THREE.Vector2(
            (event.clientX - area.left) / area.width * 2 - 1, -(event.clientY - area.top) / area.height * 2 + 1);
        const raycaster = new THREE.Raycaster();
        raycaster.setFromCamera(pointer, this.#camera);
        return raycaster;
    }

    #hit(event) {
        const meshes = [];
        for (const { group } of this.#items.values())
            group.traverse(child => { if (child.isMesh && child.visible) meshes.push(child); });
        const hit = this.#ray(event).intersectObjects(meshes, false)[0];
        if (!hit)
            return null;
        let object = hit.object;
        while (!object.userData.id) object = object.parent;
        return { id: object.userData.id, point: hit.point };
    }

    #pointerDown(event) {
        const hit = this.#hit(event);
        this.#drag = { id: null, clickedId: hit?.id ?? null, moved: false, startX: event.clientX, startY: event.clientY };

        // Ziehen lässt sich nur, was schon ausgewählt ist. Sonst verschiebt man beim Drehen der Ansicht aus Versehen die Wand.
        if (this.canMove && hit && hit.id === this.#selectedId) {
            const { position } = this.#items.get(hit.id).group;
            this.#drag.id = hit.id;
            this.#drag.plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), -hit.point.y);
            this.#drag.offset = { x: position.x - hit.point.x, z: position.z - hit.point.z };
            this.#controls.enabled = false;
            this.#renderer.domElement.setPointerCapture(event.pointerId);
        }
    }

    #pointerMove(event) {
        const drag = this.#drag;
        if (!drag)
            return;
        drag.moved ||= Math.hypot(event.clientX - drag.startX, event.clientY - drag.startY) > CLICK_TOLERANCE;
        if (!drag.id || !drag.moved)
            return;
        const point = this.#ray(event).ray.intersectPlane(drag.plane, new THREE.Vector3());
        if (point) {
            const { position } = this.#items.get(drag.id).group;
            position.x = snap(point.x + drag.offset.x);
            position.z = snap(point.z + drag.offset.z);
        }
    }

    #pointerUp() {
        const drag = this.#drag;
        this.#cancelDrag();
        if (!drag)
            return;
        if (!drag.moved)
            this.onSelect(drag.clickedId);
        else if (drag.id && this.#items.has(drag.id)) {
            const { position } = this.#items.get(drag.id).group;
            this.onMove(drag.id, position.x, position.z);
        }
    }

    #cancelDrag() {
        this.#drag = null;
        this.#controls.enabled = true;
    }
}

const beltSurface = belt => belt.placement.y + belt.placement.height;

// Von der Spüle hoch, an der Wand entlang, dann von hinten in den Wasseranschluss.
function route(water, sinks) {
    const distance = sink => Math.hypot(sink.x - water.x, sink.z - water.z);
    const sink = sinks.toSorted((a, b) => distance(a) - distance(b))[0];
    const angle = THREE.MathUtils.degToRad(water.rotation);
    const back = water.depth * 0.45;   // dort beginnt das Rohr im Modell des Wasseranschlusses
    const end = { x: water.x - Math.sin(angle) * back, z: water.z - Math.cos(angle) * back };
    const z = sink.z - sink.depth / 2 + 0.03;
    const y = water.y + 0.12;
    const side = Math.sign(water.x - sink.x) * sink.width * 0.3;
    return [
        new THREE.Vector3(sink.x + side, sink.y + sink.height, z),
        new THREE.Vector3(sink.x + side, sink.y + sink.height + 0.12, z),
        new THREE.Vector3(end.x, y, z),
        new THREE.Vector3(end.x, y, end.z),
    ];
}

function place(group, placement) {
    group.position.set(placement.x, placement.y, placement.z);
    group.rotation.y = THREE.MathUtils.degToRad(placement.rotation);
}

// Runden auf 2 Stellen, sonst steht 0.15000000000000002 in der Datenbank.
const snap = value => Number((Math.round(value / SNAP) * SNAP).toFixed(2));
