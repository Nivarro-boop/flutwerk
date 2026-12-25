import { grow } from './town';
const t = Date.now();
grow(+(process.argv[2] ?? 60), (s, d) => { if (d % 10 === 9 && Date.now() - t < 50000) console.log(d + 1, 'pop', s.pop, 'geld', Math.round(s.c.money), 'netto', Math.round(s.net), 'glück', s.happy.toFixed(0), 'edu', s.edu.toFixed(0), 'arbeitslos', s.unemployed, 'D', JSON.stringify(s.demand, (_, v) => typeof v === 'number' ? +v.toFixed(2) : v), 'geb', s.c.buildings.size, 'stufe', s.c.stage, s.problems().map(p => p.key + ':' + p.n).join(' ')); });
console.log('ms', Date.now() - t);
