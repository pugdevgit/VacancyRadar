// Load test of GET /vacancies (TZ §9). Start: docker compose -f docker-compose.load.yml run --rm k6
// Settings: -e RATE=50 (requests per second), -e DURATION=30 (seconds), -e ONLY=newest (one scenario).
import http from 'k6/http';
import { check } from 'k6';
import exec from 'k6/execution';

const api = 'http://api:8080';
const vacancies = 1000000;
const rate = Number(__ENV.RATE || 20);
const duration = Number(__ENV.DURATION || 20);
const pause = 12; // Requests of one scenario must not slow down the next one.

const common = ['.NET', 'PostgreSQL', 'Docker', 'Azure', 'React'];
// Names of companies: each is in about 150 texts of a million.
const rare = ['Arbelcor', 'Dexfingal', 'Kosluminer', 'Novostpri', 'Rossoltek', 'Vinzenar', 'Belcordex', 'Merlumkos'];

// The number of the request chooses the parameters, so every run asks for the same.
const paths = {
  newest: () => '/vacancies',
  source: (i) => `/vacancies?source=${i % 2 ? 'djinni' : 'dou'}`,
  // A page in the middle: the ids follow the dates, so there are about 500 000 newer vacancies.
  deep: (i) => `/vacancies?after=${500000 + (i * 7919) % 1000}`,
  one: (i) => `/vacancies/${1 + (i * 7919) % vacancies}`,
  common: (i) => `/vacancies?search=${encodeURIComponent(common[i % common.length])}`,
  rare: (i) => `/vacancies?search=${rare[i % rare.length]}`,
};

const chosen = Object.keys(paths).filter((name) => !__ENV.ONLY || __ENV.ONLY.split(',').includes(name));

export const options = {
  scenarios: Object.fromEntries([
    // The first requests of .NET are slow, because the code is compiled then. They are not in the table.
    ['warmup', { executor: 'constant-vus', vus: 2, duration: '5s', exec: 'one' }],
    ...chosen.map((name, i) => [name, {
      // A fixed number of requests per second, also when the answers are slow.
      executor: 'constant-arrival-rate',
      exec: name === 'common' || name === 'rare' ? `${name}_` : name,
      rate,
      duration: `${duration}s`,
      startTime: `${6 + i * (duration + pause)}s`,
      preAllocatedVUs: 200,
      gracefulStop: '10s',
    }]),
  ]),
  // k6 keeps numbers for one scenario only if there is a threshold for them; these are always true.
  thresholds: Object.fromEntries(chosen.flatMap((name) => [
    [`http_req_duration{scenario:${name}}`, ['max>=0']],
    [`http_reqs{scenario:${name}}`, ['count>=0']],
    [`checks{scenario:${name}}`, ['rate>=0']],
    [`dropped_iterations{scenario:${name}}`, ['count>=0']],
  ])),
  summaryTrendStats: ['med', 'p(95)', 'max'],
};

function ask(name) {
  const response = http.get(api + paths[name](exec.scenario.iterationInTest), {
    timeout: '10s',
    tags: { name }, // Otherwise every address would be counted apart.
  });
  check(response, { 'has an answer': (r) => r.status === 200 && r.body.includes('"title"') });
}

export const newest = () => ask('newest');
export const source = () => ask('source');
export const deep = () => ask('deep');
export const one = () => ask('one');
export const common_ = () => ask('common');
export const rare_ = () => ask('rare');

export function handleSummary(data) {
  const value = (metric, name, stat) => data.metrics[`${metric}{scenario:${name}}`]?.values[stat] ?? 0;
  const ms = (number) => `${Math.round(number)} ms`;
  const rows = chosen.map((name) => {
    const sent = value('http_reqs', name, 'count');
    // Dropped: 200 earlier requests still wait for an answer, so k6 has nobody to send the next one.
    const asked = sent + value('dropped_iterations', name, 'count');
    const right = Math.round(sent * value('checks', name, 'rate'));
    return `| ${name} | ${asked} | ${right} (${Math.round(100 * right / asked)}%) `
      + `| ${ms(value('http_req_duration', name, 'med'))} | ${ms(value('http_req_duration', name, 'p(95)'))} |`;
  });
  return {
    stdout: [
      '', `${rate} requests per second for ${duration} s`, '',
      '| Scenario | Asked | Right answers within 10 s | Median | 95% faster than |', '|---|---|---|---|---|', ...rows, '', '',
    ].join('\n'),
  };
}
