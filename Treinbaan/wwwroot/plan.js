// Toont het Excel-plan als tabbladen met tabellen (alleen lezen). ExcelJS leest het bestand; de bedragen zijn die van de laatste keer opslaan.
const kleur = k => k?.argb ? '#' + k.argb.slice(-6) : null;
const maak = (soort, klas) => Object.assign(document.createElement(soort), klas ? { className: klas } : {});

function laad() {
    if (window.ExcelJS) return Promise.resolve();
    return new Promise((klaar, mis) => {
        const s = maak('script'); s.src = new URL('./excel/exceljs.min.js', import.meta.url).href;
        s.onload = klaar; s.onerror = () => mis(new Error('ExcelJS ontbreekt')); document.head.append(s);
    });
}

function waarde(cel) {
    let w = cel.value;
    if (w && typeof w === 'object' && !(w instanceof Date)) {
        if ('result' in w || 'formula' in w || 'sharedFormula' in w) w = w.result ?? 0; // ExcelJS laat een uitkomst van 0 weg
        else if (w.richText) w = w.richText.map(d => d.text).join('');
        else if ('text' in w) w = w.text?.richText ? w.text.richText.map(d => d.text).join('') : w.text;
        if (w?.error) w = w.error;
    }
    return w ?? '';
}

function tekst(w, vorm) {
    if (w instanceof Date) return w.toLocaleDateString('nl-NL', { timeZone: 'UTC' });
    if (typeof w === 'boolean') return w ? 'Ja' : 'Nee';
    if (typeof w !== 'number') return String(w);
    const n = (/\.(0+)/.exec(vorm ?? '') ?? ['', ''])[1].length, vast = vorm && vorm !== 'General';
    const pct = vorm?.includes('%');
    const t = (pct ? w * 100 : w).toLocaleString('nl-NL', vast ? { minimumFractionDigits: n, maximumFractionDigits: n } : { maximumFractionDigits: 10, useGrouping: false });
    return (vorm?.includes('€') ? '€ ' : '') + t + (pct ? '%' : '');
}

// Voorwaardelijke kleur, alleen in de vorm $A6="Ja" (ook meer dan een, met OF).
function regels(blad) {
    return (blad.conditionalFormattings ?? []).flatMap(c => c.rules.filter(r => r.type === 'expression').map(r => {
        const [van, tot] = c.ref.split(' ')[0].split(':').map(a => blad.getCell(a)); const eind = tot ?? van;
        const eisen = [...(r.formulae?.[0] ?? '').matchAll(/\$?([A-Z]+)(\d+)="([^"]*)"/g)];
        const vulling = kleur(r.style?.fill?.bgColor) ?? kleur(r.style?.fill?.fgColor);
        return (rij, kol) => vulling && rij >= van.row && rij <= eind.row && kol >= van.col && kol <= eind.col
            && eisen.some(([, k, n, w]) => String(waarde(blad.getCell(k + (+n + rij - van.row)))) === w) ? vulling : null;
    }));
}

function tabel(boek, blad, opruimen) {
    const veld = maak('div', 'rekenblad'), t = maak('table'), groep = maak('colgroup'), lijf = maak('tbody');
    const breed = blad.columnCount, hoog = blad.rowCount, kleuren = regels(blad); let totaal = 0;
    for (let k = 1; k <= breed; k++) {
        const c = maak('col'), kolom = blad.getColumn(k), px = kolom.hidden ? 0 : Math.round((kolom.width ?? 8.43) * 7 + 5);
        c.style.width = px + 'px'; totaal += px; groep.append(c);
    }
    t.style.width = totaal + 'px'; t.append(groep, lijf);
    const samen = new Map((blad.model.merges ?? []).map(m => { const [a, b] = m.split(':').map(x => blad.getCell(x)); return [a.address, [b.row - a.row + 1, b.col - a.col + 1]]; }));
    for (let r = 1; r <= hoog; r++) {
        const rij = blad.getRow(r), tr = maak('tr'); tr.style.height = (rij.height ?? 15) * 4 / 3 + 'px'; if (rij.hidden) tr.hidden = true;
        for (let k = 1; k <= breed; k++) {
            const cel = blad.getCell(r, k);
            if (cel.isMerged && cel.master.address !== cel.address) continue;
            const td = maak('td'), w = waarde(cel), s = td.style, [rs, cs] = samen.get(cel.address) ?? [1, 1];
            td.rowSpan = rs; td.colSpan = cs;
            const l = cel.alignment ?? {}, f = cel.font ?? {};
            s.textAlign = { left: 'left', center: 'center', centerContinuous: 'center', right: 'right' }[l.horizontal] ?? (typeof w === 'number' ? 'right' : 'left');
            s.verticalAlign = { top: 'top', middle: 'middle' }[l.vertical] ?? 'bottom';
            if (l.indent) s.paddingLeft = 4 + l.indent * 9 + 'px';
            s.fontSize = (f.size ?? 11) + 'pt'; if (f.bold) s.fontWeight = '600'; if (f.italic) s.fontStyle = 'italic';
            s.color = kleur(f.color) ?? '';
            const vul = kleuren.map(q => q(r, k)).find(Boolean) ?? (cel.fill?.type === 'pattern' && cel.fill.pattern === 'solid' ? kleur(cel.fill.fgColor) : null);
            if (vul) s.background = vul;
            for (const [kant, naam] of [['top', 'Top'], ['bottom', 'Bottom'], ['left', 'Left'], ['right', 'Right']])
                if (cel.border?.[kant]?.style) s['border' + naam] = `${/medium|thick/.test(cel.border[kant].style) ? 2 : 1}px solid ${kleur(cel.border[kant].color) ?? '#999'}`;
            // Lange tekst loopt door over lege buurcellen, net als in Excel.
            if (l.wrapText) s.whiteSpace = 'pre-line';
            else if (k + cs <= breed && waarde(blad.getCell(r, k + cs)) !== '') s.overflow = 'hidden';
            if (/^https?:/.test(cel.hyperlink ?? '')) {
                const a = maak('a'); a.href = cel.hyperlink; a.target = '_blank'; a.rel = 'noopener'; a.textContent = tekst(w, cel.numFmt); a.style.color = 'inherit'; td.append(a);
            } else td.textContent = tekst(w, cel.numFmt);
            tr.append(td);
        }
        lijf.append(tr);
    }
    veld.append(t);
    for (const { imageId, range } of blad.getImages()) {
        const b = boek.getImage(+imageId), adres = URL.createObjectURL(new Blob([b.buffer], { type: 'image/' + b.extension })); opruimen.push(adres);
        const i = maak('img'); i.src = adres; i.alt = `Tekening bij ${blad.name}`; i.style.width = Math.min(range.ext?.width ?? 900, 1100) + 'px'; veld.append(i);
    }
    return veld;
}

export async function toon(vak, adres) {
    const [antwoord] = await Promise.all([fetch(new URL(adres, document.baseURI)), laad()]);
    if (!antwoord.ok) throw new Error('Plan niet gevonden');
    const boek = new window.ExcelJS.Workbook(); await boek.xlsx.load(await antwoord.arrayBuffer());
    const bladen = boek.worksheets.filter(b => b.state === 'visible'), knoppen = maak('div', 'tabs'), plek = maak('div', 'blad rol'); let afbeeldingen = [];
    knoppen.setAttribute('role', 'group'); knoppen.setAttribute('aria-label', 'Tabbladen');
    plek.tabIndex = 0;
    function kies(blad) {
        afbeeldingen.forEach(URL.revokeObjectURL); afbeeldingen = [];
        [...knoppen.children].forEach(k => { const aan = k.textContent === blad.name; k.classList.toggle('gekozen', aan); k.setAttribute('aria-pressed', aan); });
        plek.setAttribute('aria-label', blad.name); plek.replaceChildren(tabel(boek, blad, afbeeldingen)); plek.scrollTo(0, 0);
    }
    for (const b of bladen) { const k = maak('button'); k.textContent = b.name; k.onclick = () => kies(b); knoppen.append(k); }
    vak.append(knoppen, plek); kies(bladen[0]);
    return { stop() { afbeeldingen.forEach(URL.revokeObjectURL); } };
}
