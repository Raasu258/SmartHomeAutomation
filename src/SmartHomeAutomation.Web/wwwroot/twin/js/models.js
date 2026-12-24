// Baut aus einer Station ein 3D-Objekt. Nur einfache Grundformen: Größe und Lage stimmen, das Aussehen ist angedeutet.
// Ursprung jeder Form ist die Mitte ihrer Unterseite, vorne ist +Z.
import * as THREE from 'three';

const material = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.6, metalness: 0.1, ...options });
const STEEL = { roughness: 0.35, metalness: 0.6 };

function box(w, h, d, mat, x = 0, y = 0, z = 0) {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
    mesh.position.set(x, y + h / 2, z);
    return mesh;
}

function cylinder(rTop, rBottom, h, mat, x = 0, y = 0, z = 0, open = false) {
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(rTop, rBottom, h, 32, 1, open), mat);
    mesh.position.set(x, y + h / 2, z);
    return mesh;
}

// Jede Funktion bekommt die leere Gruppe und die Maße, und gibt optional update(live, seconds) zurück.
const SHAPES = {
    Doser(group, w, h, d, station) {
        const radius = Math.min(w, d) * 0.4;
        const hopperHeight = h * 0.45;
        const hopperY = h - hopperHeight;
        const liquid = ['Milliliter', 'Liter'].includes(station.unit);
        const content = material(liquid ? 0x4fa3d9 : 0xd9b26a);

        group.add(box(w, 0.02, d, material(0x9aa3ab, STEEL)));
        group.add(box(w * 0.3, h, d * 0.1, material(0x9aa3ab, STEEL), 0, 0, -d * 0.45));
        group.add(cylinder(radius, radius, hopperHeight, material(0xffffff, { transparent: true, opacity: 0.3, depthWrite: false }), 0, hopperY));
        group.add(cylinder(radius * 0.7, radius * 0.15, h * 0.08, material(0x6b747c, STEEL), 0, hopperY - h * 0.08));

        const fill = cylinder(radius * 0.94, radius * 0.94, 1, content);   // Höhe 1, wird unten skaliert
        const stream = cylinder(0.008, 0.008, h * 0.4, content, 0, hopperY - h * 0.48);
        group.add(fill, stream);

        return ({ state }) => {
            const level = state?.level == null ? 0 : Math.min(1, state.level / station.capacity);
            fill.visible = level > 0.001;
            fill.scale.y = Math.max(0.001, level * hopperHeight * 0.96);
            fill.position.y = hopperY + fill.scale.y / 2;
            stream.visible = Boolean(state?.commandId);
        };
    },

    // Von hinten nach vorne: Leitung, Magnetventil (blau, leuchtet, wenn offen), Durchflussmesser (Zeiger dreht sich), Auslauf.
    Water(group, w, h, d) {
        const steel = material(0xb0b8be, STEEL);
        const valve = material(0x1565c0, { emissive: 0x4fc3f7, emissiveIntensity: 0 });
        const y = h * 0.8;
        group.add(box(w, 0.02, d, material(0x9aa3ab, STEEL)));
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
        group.add(box(w, 0.02, d, steel));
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

    Transporter(group, w, h, d) {
        group.add(box(w, h, d, material(0x5c6770, STEEL)));
    },

    Serving(group, w, h, d) {
        group.add(box(w, h, d, material(0x43a047)));
    },

    Counter(group, w, h, d) {
        const top = Math.min(0.04, h / 2);
        group.add(box(w, h - top, d * 0.95, material(0xe4e0d8)));
        group.add(box(w, top, d, material(0x8a6b4f), 0, h - top));
    },

    Cupboard(group, w, h, d) {
        group.add(box(w, h, d, material(0xe4e0d8)));
        group.add(box(0.015, h * 0.25, 0.02, material(0x6b747c, STEEL), w * 0.35, h * 0.1, d / 2 + 0.01));
    },

    Fridge(group, w, h, d) {
        group.add(box(w, h, d, material(0xcfd6db, STEEL)));
        group.add(box(w, 0.01, 0.005, material(0x6b747c), 0, h * 0.35, d / 2));
        group.add(box(0.02, h * 0.3, 0.03, material(0x6b747c, STEEL), -w * 0.4, h * 0.45, d / 2 + 0.015));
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

export function createModel(station) {
    const group = new THREE.Group();
    const { width, height, depth } = station.placement;
    const shape = SHAPES[station.kind] ?? SHAPES.Counter;   // neuere Api als Webseite: lieber ein Klotz als nichts
    const update = shape(group, width, height, depth, station) ?? (() => {});
    group.traverse(child => { child.castShadow = child.receiveShadow = child.isMesh && !child.material.transparent; });
    return { group, update };
}

export function createPot() {
    const pot = new THREE.Group();
    const steel = material(0xb9c2c9, { ...STEEL, side: THREE.DoubleSide });
    pot.add(cylinder(0.11, 0.11, 0.13, steel, 0, 0, 0, true));
    pot.add(cylinder(0.11, 0.11, 0.006, steel));
    pot.add(box(0.28, 0.012, 0.025, material(0x2b2f33), 0, 0.1));
    pot.traverse(child => { child.castShadow = child.isMesh; });
    return pot;
}

// Schild, das immer zur Kamera schaut. Der Text ist ein kleines Bild auf einer Canvas.
export function createLabel() {
    const canvas = document.createElement('canvas');
    canvas.width = 256;
    canvas.height = 112;
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.generateMipmaps = false;   // sonst wird die Schrift aus der Entfernung matschig
    texture.minFilter = THREE.LinearFilter;
    const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture, depthTest: false, transparent: true }));
    sprite.scale.set(0.38, 0.166, 1);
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
            g.clearRect(0, 0, canvas.width, canvas.height);
            g.fillStyle = 'rgba(20, 24, 28, .8)';
            g.beginPath();
            g.roundRect(0, 0, canvas.width, canvas.height, 16);
            g.fill();
            g.textAlign = 'center';
            g.fillStyle = '#ffffff';
            g.font = '600 46px system-ui, sans-serif';
            g.fillText(title, 128, text ? 48 : 72, 240);   // letzter Wert: höchstens so breit, sonst staucht er
            g.fillStyle = COLORS[tone];
            g.font = '38px system-ui, sans-serif';
            g.fillText(text, 128, 94, 240);
            texture.needsUpdate = true;
        },
        dispose() {
            texture.dispose();
            sprite.material.dispose();
        },
    };
}
