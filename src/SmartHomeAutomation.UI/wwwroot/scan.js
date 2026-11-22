// Kamera-Scan über die BarcodeDetector-API. Nativ gibt es sie nur in Chrome auf Android/macOS/ChromeOS --
// nicht in Chrome/Edge unter Linux/Windows, nicht in Firefox/Safari. Fehlt sie, wird ein Ponyfill
// (gleiche API, ZXing als WebAssembly) nachgeladen. Kamera und Detector brauchen einen sicheren Kontext
// (HTTPS oder localhost) -- über http://<LAN-IP> gibt der Browser beides gar nicht erst heraus.
const PONYFILL_URL = 'https://cdn.jsdelivr.net/npm/barcode-detector@3.2.4/ponyfill/+esm';
const FORMATS = ['ean_13', 'ean_8', 'upc_a', 'upc_e', 'code_128'];

let stream = null;
let rafId = null;

async function createDetector() {
    if ('BarcodeDetector' in window) {
        const supported = await window.BarcodeDetector.getSupportedFormats();
        if (FORMATS.some(f => supported.includes(f)))
            return new window.BarcodeDetector({ formats: FORMATS });
    }
    const { BarcodeDetector } = await import(PONYFILL_URL);
    return new BarcodeDetector({ formats: FORMATS });
}

export async function start(videoElement, dotnetHelper) {
    if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
        await dotnetHelper.invokeMethodAsync('OnError',
            'Kamera nur über HTTPS (oder localhost) verfügbar. Aktuelle Adresse: ' + location.origin);
        return;
    }

    let detector;
    try {
        detector = await createDetector();
    } catch {
        await dotnetHelper.invokeMethodAsync('OnUnsupported');
        return;
    }

    try {
        stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
        videoElement.srcObject = stream;
        await videoElement.play();
        scanFrame(videoElement, detector, dotnetHelper);
    } catch (err) {
        await dotnetHelper.invokeMethodAsync('OnError', err.message ?? String(err));
    }
}

function scanFrame(videoElement, detector, dotnetHelper) {
    rafId = requestAnimationFrame(async () => {
        try {
            const codes = await detector.detect(videoElement);
            if (codes.length > 0) {
                await dotnetHelper.invokeMethodAsync('OnDetected', codes[0].rawValue);
                return; // .NET-Seite ruft danach stop() auf.
            }
        } catch {
            // Einzelner Frame kann scheitern (z. B. kurz kein Bild) -- einfach weiter versuchen.
        }
        scanFrame(videoElement, detector, dotnetHelper);
    });
}

export function stop() {
    if (rafId !== null) {
        cancelAnimationFrame(rafId);
        rafId = null;
    }
    if (stream !== null) {
        stream.getTracks().forEach(track => track.stop());
        stream = null;
    }
}
