// Die 3D-Ansicht: Szene, Kamera, Auswählen und Verschieben. Kennt die Api nicht, sondern meldet nur, was passiert ist
// (onSelect, onMove). show(live) zeichnet den Stand vom Server.
import * as THREE from 'three';
import { OrbitControls } from '../lib/OrbitControls.js';
import { createModel, createFilledPot, createBox, createContainer, createTiltable, createLabel } from './models.js';
import { Links, hatchOf, wallOf } from './links.js';
import { KINDS, describeState, handsOver } from './kinds.js';
import { isActive } from './cookPanel.js';
import { Glide, markReport } from './glide.js';

const SNAP = 0.05;          // Raster beim Verschieben, Meter
const CLICK_TOLERANCE = 5;  // Pixel: darunter ist es ein Klick, darüber ein Ziehen

// Bekommen nur ein Schild, wenn sie ausgewählt sind oder etwas nicht stimmt. Sonst sieht man vor Schildern die Küche nicht.
const isQuiet = kind => ['Transporter', 'Controller', 'Lift', 'Gripper', 'Drain'].includes(kind) || handsOver(kind);

export class KitchenScene {
    onSelect = () => {};
    onMove = () => {};       // (id, x, z)
    canMove = false;         // nur im Baumodus

    #container; #renderer; #controls; #outline;
    #scene = new THREE.Scene();
    #camera = new THREE.PerspectiveCamera(45, 1, 0.2, 60);
    #items = new Map();      // Id → { live, key, group, update, label }
    #pots = [];              // { model, target, glide }: ein Topf im Bild und wohin er gleitet
    #boxes = [];             // dasselbe für Dosen, target: siehe findBoxes
    #containers = [];        // und für Behälter, die selbst zum Topf fahren
    #links = new Links(this.#scene);
    #selectedId = null;
    #workplace = null;         // wo Greifer, Abgießer oder Löffel gerade arbeiten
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
        this.#scene.add(floor, grid);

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
        markReport();
        this.#workplace = findWorkingArm(live);
        const ids = new Set(live.stations.map(s => s.station.id));
        for (const id of [...this.#items.keys()])
            if (!ids.has(id)) this.#remove(id);

        for (const entry of live.stations) {
            // Neu bauen nur, wenn sich die Form ändert. Verschieben und Zustand gehen ohne.
            const { station } = entry;
            const { width, height, depth } = station.placement;
            const exit = handsOver(station.kind) ? findExit(station, live.stations.map(s => s.station)) : undefined;
            const key = [station.kind, width, height, depth, station.unit, station.capacity, station.places, JSON.stringify(exit)].join('|');
            if (this.#items.get(station.id)?.key !== key) {
                this.#remove(station.id);
                this.#add(entry, key, exit);
            }
            const item = this.#items.get(station.id);
            // Was darin auf einem Platz steht. Was herumfährt, zeichnen #pots und #boxes.
            item.live = { ...entry, vessels: live.vessels.filter(v => v.stationId === station.id && v.slot != null) };
            if (this.#drag?.id !== station.id)
                place(item.group, station.placement);
            this.#updateLabel(item);
        }

        const pots = this.#findPots(live);
        const boxes = findBoxes(live, pots.map(p => p.position));
        const create = model => {
            const tiltable = createTiltable(model);
            tiltable.group.rotation.order = 'YXZ';   // erst drehen, dann kippen
            return tiltable;
        };
        this.#assign(this.#pots, pots, target => target.position, () => create(createFilledPot()));
        this.#assign(this.#boxes, boxes.filter(b => !b.item), target => target.position, () => create(createBox()));
        this.#assign(this.#containers, boxes.filter(b => b.item), target => target.position, () => create(createContainer()));
        this.#links.show(live);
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

    #add(live, key, exit) {
        const { group, update } = createModel(live.station, exit);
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
        // Unter Greifer, Abgießer und Löffel ist das Schild genau dort im Weg, wo man hinsehen will.
        const isCovering = this.#workplace && Math.hypot(this.#workplace.x - station.placement.x, this.#workplace.z - station.placement.z) < 0.5;
        label.sprite.visible = station.id === this.#selectedId || tone === 'bad'
            || !isCovering && (station.kind === 'Serving' || live.isDevice && !isQuiet(station.kind));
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

    // Die Geräte melden, wo die Töpfe sind. Ohne Band stellt ihn ein Mensch dorthin, wo gerade gearbeitet wird.
    #findPots(live) {
        const stations = live.stations.map(s => s.station);
        const surface = station => station.placement.y + (['Hob', 'Serving'].includes(station.kind) ? station.placement.height : 0.05);
        const pots = live.stations.flatMap(({ station: holder, state }) => (state?.pots ?? []).map(({ x, y, z, at, tilt, filled, water }) => {
            const station = stations.find(s => s.id === at);
            return { filled, water, position: new THREE.Vector3(x, station ? surface(station) : y, z), tilt: THREE.MathUtils.degToRad(tilt), turn: THREE.MathUtils.degToRad(tilt ? holder.placement.rotation : 0) };
        }));
        if (stations.some(s => s.kind === 'Transporter') || !isActive(live.run))
            return pots;

        const places = stations.filter(s => KINDS[s.kind]?.device && !isQuiet(s.kind));
        const worked = live.run.steps.findLast(step => step.state !== 'Open' && places.some(s => s.id === step.stationId));
        const at = places.find(s => s.id === worked?.stationId);
        return at ? [{ position: new THREE.Vector3(at.placement.x, surface(at), at.placement.z), tilt: 0, turn: 0 }] : [];
    }

    // Verteilt die gemeldeten Orte auf die Modelle: jeder Ort an das nächste. So gleitet ein Topf weiter, statt mit einem
    // anderen den Platz zu tauschen. Was übrig bleibt, kommt weg, was fehlt, dazu.
    #assign(items, targets, positionOf, create) {
        const free = items.splice(0);
        for (const target of targets) {
            const position = positionOf(target);
            const distance = item => item.model.group.position.distanceTo(position);
            const nearest = free.toSorted((a, b) => distance(a) - distance(b))[0];
            if (nearest) {
                free.splice(free.indexOf(nearest), 1);
                items.push(Object.assign(nearest, { target }));
                continue;
            }
            const model = create();
            model.group.position.copy(position);
            this.#scene.add(model.group);
            items.push({ model, target, glide: new Glide() });
        }
        for (const { model } of free) {
            this.#scene.remove(model.group);
            model.group.traverse(child => { child.geometry?.dispose(); child.material?.dispose(); });
        }
    }

    #frame(now) {
        const seconds = Math.min(0.25, (now - this.#lastFrame) / 1000);
        this.#lastFrame = now;
        for (const item of this.#items.values())
            item.update(item.live, seconds);
        this.#links.animate(seconds);

        // Dosen kippen etwas weicher, als sie fahren.
        const step = Math.min(1, seconds * 4);
        for (const { model, target, glide } of this.#pots) {
            const [x, y, z, tilt] = glide.to(...target.position, target.tilt).step(seconds);
            model.group.position.set(x, y, z);
            model.group.rotation.y = target.turn;
            model.pivot.rotation.x = tilt;
            model.fill(target.filled ?? 0, target.water ?? 0, step);
        }
        for (const { model, target, glide } of [...this.#boxes, ...this.#containers]) {
            model.setFull?.(target.isFull);
            if (target.item)
                model.fill(target.item);
            const [x, y, z, tilt] = glide.to(...target.position, target.tilt).step(seconds);
            model.group.position.set(x, y, z);
            model.pivot.rotation.x = tilt;
            model.group.rotation.x += (target.flip - model.group.rotation.x) * step;
            model.group.rotation.y = target.turn;
        }

        this.#controls.update();
        this.#renderer.render(this.#scene, this.#camera);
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

// Wo es aus einem Schrank hinausgeht, aus Sicht des Schranks.
function findExit(station, stations) {
    const { placement } = station;
    const hatch = hatchOf(station, stations);
    if (!hatch)
        return { x: 0, y: 0, z: 0, wall: null };
    const angle = THREE.MathUtils.degToRad(placement.rotation);
    const [dx, dz] = [hatch.x - placement.x, hatch.z - placement.z];
    const round = value => Number(value.toFixed(3));
    return {
        x: round(dx * Math.cos(angle) - dz * Math.sin(angle)), y: round(hatch.y - placement.y), z: round(dx * Math.sin(angle) + dz * Math.cos(angle)),
        wall: wallOf(station, stations),
    };
}

function findWorkingArm(live) {
    const working = live.stations.find(s => (s.state?.gripper || s.state?.strainer || s.state?.spoon) && s.state.commandId);
    if (!working)
        return null;
    const { station: { placement }, state: { gripper, strainer, arm } } = working;
    const reach = strainer?.reach ?? 0.4;   // der Löffel steht am Topf immer gleich weit draußen
    const angle = THREE.MathUtils.degToRad(placement.rotation);
    const turned = THREE.MathUtils.degToRad(arm ?? 0);
    const { along, side } = gripper ?? { along: Math.sin(turned) * reach, side: Math.cos(turned) * reach };
    return {
        x: placement.x + along * Math.cos(angle) + side * Math.sin(angle),
        z: placement.z - along * Math.sin(angle) + side * Math.cos(angle),
    };
}

// Wo Dosen und Behälter sind. tilt: so schräg hält sie der Greifer. item: Es ist der Behälter mit dieser Zutat.
function findBoxes(live, pots) {
    const contents = live.stations.flatMap(s => s.station.contents);
    return live.stations.filter(s => s.state?.box).map(({ station, state: { box: { x, y, z, isFull, isTipping, tilt, productId } } }) => {
        const position = new THREE.Vector3(x, y, z);
        const item = productId ? contents.find(c => c.productId === productId && c.isOut) ?? contents.find(c => c.productId === productId) ?? { productId, amount: 0 } : null;
        const turn = THREE.MathUtils.degToRad(['Gripper', 'Dishwasher'].includes(station.kind) ? station.placement.rotation : 0);
        const pot = isTipping && pots.toSorted((a, b) => a.distanceTo(position) - b.distanceTo(position))[0];
        if (!pot)
            return { position, tilt: THREE.MathUtils.degToRad(tilt), flip: 0, turn, isFull, item };

        // Ohne Greifer kippt das Band selbst. Vereinfacht: Die Dose steht dann einfach über dem Topf.
        const towards = Math.atan2(pot.x - x, pot.z - z);
        const above = new THREE.Vector3(pot.x - Math.sin(towards) * 0.13, pot.y + 0.24, pot.z - Math.cos(towards) * 0.13);
        return { position: above, tilt: 0, flip: 2, turn: towards, isFull, item };
    });
}

function place(group, placement) {
    group.position.set(placement.x, placement.y, placement.z);
    group.rotation.y = THREE.MathUtils.degToRad(placement.rotation);
}

// Runden auf 2 Stellen, sonst steht 0.15000000000000002 in der Datenbank.
const snap = value => Number((Math.round(value / SNAP) * SNAP).toFixed(2));
