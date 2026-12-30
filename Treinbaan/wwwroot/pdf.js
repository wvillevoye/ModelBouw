// Tekent een pdf blad voor blad met pdf.js (zo werkt het ook op een telefoon) en print hem.
import * as pdfjs from './pdf/pdf.min.js';
pdfjs.GlobalWorkerOptions.workerSrc = new URL('./pdf/pdf.worker.min.js', import.meta.url).href;

/** Print de pdf zelf, niet de webpagina: alleen dan klopt de maat. */
function print(adres) {
    // Telefoons, tablets en browsers zonder pdf-lezer kunnen dit niet vanuit de pagina: open de pdf, daar zit een eigen printknop.
    if (matchMedia('(pointer:coarse)').matches || navigator.pdfViewerEnabled === false) { window.open(adres, '_blank'); return; }
    document.getElementById('printvel')?.remove();
    const vel = document.createElement('iframe'); vel.id = 'printvel'; vel.title = 'Printen';
    vel.style.cssText = 'position:fixed;right:0;bottom:0;width:1px;height:1px;border:0;opacity:0';
    vel.onload = () => setTimeout(() => {
        try { vel.contentWindow.focus(); vel.contentWindow.print(); } catch { window.open(adres, '_blank'); }
    }, 300);
    vel.src = adres; document.body.append(vel);
}

export async function toon(vak, adres, knop, naam) {
    knop.onclick = () => print(new URL(adres, document.baseURI).href);
    const taak = pdfjs.getDocument({ url: new URL(adres, document.baseURI).href, isEvalSupported: false });
    const boek = await taak.promise;
    const eerste = (await boek.getPage(1)).getViewport({ scale: 1 });
    // Alleen bladen tekenen die bijna in beeld zijn; een telefoon heeft weinig geheugen.
    const kijker = new IntersectionObserver(l => l.forEach(e => e.isIntersecting ? teken(e.target) : wis(e.target)), { rootMargin: '1200px' });

    async function teken(blad) {
        if (blad.bezig || blad.firstChild) return;
        blad.bezig = true;
        try {
            const pagina = await boek.getPage(+blad.dataset.nr);
            const een = pagina.getViewport({ scale: 1 });
            const breed = Math.min(blad.clientWidth * Math.max(devicePixelRatio, 1.5), 2400);
            const zicht = pagina.getViewport({ scale: breed / een.width });
            const doek = document.createElement('canvas');
            doek.width = zicht.width; doek.height = zicht.height;
            blad.style.aspectRatio = `${een.width} / ${een.height}`;
            await pagina.render({ canvasContext: doek.getContext('2d'), viewport: zicht }).promise;
            blad.replaceChildren(doek);
        } catch { /* blad is weg of de pagina is gesloten */ } finally { blad.bezig = false; }
    }
    function wis(blad) { if (!blad.bezig) blad.replaceChildren(); }

    for (let nr = 1; nr <= boek.numPages; nr++) {
        const blad = document.createElement('div');
        blad.className = 'blad'; blad.dataset.nr = nr;
        blad.setAttribute('role', 'img'); blad.setAttribute('aria-label', `${naam}, blad ${nr} van ${boek.numPages}`);
        blad.style.aspectRatio = `${eerste.width} / ${eerste.height}`;
        vak.append(blad); kijker.observe(blad);
    }
    return { stop() { kijker.disconnect(); taak.destroy(); document.getElementById('printvel')?.remove(); } };
}
