// Exporte les données d'Ashgrid (navigateur, ../Ashgrid/src/data.js) en JSON pour Unity.
// Usage : node outils/exporter_donnees.mjs ../Ashgrid/src/data.js Assets/Ashgrid/Data/Source/ashgrid_data.json
import { writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { resolve } from 'node:path';

const [src, out] = process.argv.slice(2);
const D = await import(pathToFileURL(resolve(src)).href);

const items = Object.entries(D.ITEMS).filter(([id]) => id !== 'note').map(([id, it]) => ({
	id, name: it.name, desc: it.desc, stack: it.stack, glyph: it.icon || '', key: !!it.key,
}));
const documents = Object.entries(D.ITEMS.note.notes).map(([cell, n]) => ({ id: 'doc_' + cell.replace(',', '_'), title: n.title, text: n.text }));
const recipes = D.RECIPES.map(([a, b, result, message]) => ({ a, b, result, message }));
const nearMisses = D.NEAR_MISS.map(([a, b, message]) => ({ a, b, message }));
const heroes = Object.entries(D.HEROES).map(([id, h]) => ({ id, name: h.name, title: h.title, e: h.e, il: h.il, pitch: h.pitch, desc: h.desc }));
const T = D.TUNING;
const tuning = {
	walk: T.walk, run: T.run, aimWalk: T.aimWalk, noiseWalk: T.noiseWalk, noiseRun: T.noiseRun, noiseShot: T.noiseShot,
	mag: T.mag, dmg: T.dmg, headMul: T.headMul, knife: T.knife, focusTime: T.focusTime, battery: T.battery,
	slots: D.SLOTS, startMag: D.START_MAG,
};
const enemies = ['husk', 'skitter', 'lineman'].map((id) => ({ id, hp: 0, speed: 0, chase: 0, sight: 0, sightLit: 0, dmg: 0, ...T[id] }));
const stores = Object.entries(D.STORES).map(([id, s]) => ({ id, name: s.name, cap: s.cap }));
const start = {
	inventory: D.START_INV.map((q) => ({ item: q.type, count: q.n })),
	coffre: D.START_COFFRE.map((q) => ({ item: q.type, count: q.n })),
};
writeFileSync(out, JSON.stringify({ tuning, heroes, items, recipes, nearMisses, documents, enemies, stores, start }, null, '\t') + '\n');
console.log(`objets ${items.length}, recettes ${recipes.length}, fausses pistes ${nearMisses.length}, documents ${documents.length}, héros ${heroes.length}, ennemis ${enemies.length}`);
