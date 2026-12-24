// el('button', { className: 'primary', onclick: … }, 'Start') – kurze Schreibweise für document.createElement.
// Texte landen immer als Text im Dokument, nie als HTML. Ein Produkt namens "<script>" ist deshalb harmlos.
export function el(tag, props = {}, ...children) {
    const element = Object.assign(document.createElement(tag), props);
    element.append(...children.filter(child => child !== null && child !== undefined));
    return element;
}
