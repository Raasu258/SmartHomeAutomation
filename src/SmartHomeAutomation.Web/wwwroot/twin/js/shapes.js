// Grundformen, aus denen alles in der 3D-Ansicht gebaut ist. Ursprung ist die Mitte der Unterseite.
import * as THREE from 'three';

export const material = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.6, metalness: 0.1, ...options });
export const STEEL = { roughness: 0.35, metalness: 0.6 };

export function box(w, h, d, mat, x = 0, y = 0, z = 0) {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
    mesh.position.set(x, y + h / 2, z);
    return mesh;
}

export function cylinder(rTop, rBottom, h, mat, x = 0, y = 0, z = 0, open = false) {
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(rTop, rBottom, h, 32, 1, open), mat);
    mesh.position.set(x, y + h / 2, z);
    return mesh;
}
