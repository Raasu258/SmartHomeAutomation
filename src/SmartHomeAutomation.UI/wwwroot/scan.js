// Kamera-Scan über die native BarcodeDetector-API des Browsers (Chrome/Edge/Android-Chrome).
// Firefox und Safari kennen sie nicht -- dort meldet start() "unsupported", ScanDialog.razor
// fällt dann auf die Texteingabe zurück. Keine externe JS-Bibliothek nötig.
let stream = null;
let rafId = null;

export async function start(videoElement, dotnetHelper) {
    if (!('BarcodeDetector' in window)) {
        await dotnetHelper.invokeMethodAsync('OnUnsupported');
        return;
    }

    try {
        const detector = new BarcodeDetector({ formats: ['ean_13', 'ean_8', 'upc_a', 'upc_e', 'code_128'] });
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
