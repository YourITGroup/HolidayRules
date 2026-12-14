#!/usr/bin/env node
// Golden files for the conformance suite: date-holidays' own answer for every country, state and region.
//
//   node tools/conformance/generate.mjs --out <dir> --from <year> --to <year> [--jobs <n>]
//
// Runs date-holidays (the pinned 4.0.1) over its own data/holidays.json, not over rules/, so the suite checks the
// import as well as the engine. Writes one file per region path: <dir>/AU.json, <dir>/AU/VIC.json, <dir>/DE/BY/A.json,
// each a JSON array of { rule, start, end, substitute, type } sorted by start, end, rule, with YYYY-MM-DD dates and
// `end` inclusive. `rule` is date-holidays' rule key (with any "#n" suffix), for reporting and exceptions only.
//
// The window is 1 January <from> to 31 December <to>: every holiday that overlaps it, including one that began in
// <from> - 1, which is what HolidayCatalog.Holidays returns for the same window.
//
// Normalisation (as tools/reference/dh.mjs):
//   start = the date part of date-holidays' `date` field, the local calendar date (for an eve holiday, the main day).
//   end   = the local calendar date of the `end` instant minus one millisecond.
// Each region is evaluated in its own default time zone (the first of its `zones`), as date-holidays does when no
// zone is given (UTC for a region with no zones; none in 4.0.1). The catalogue is zone-free, but `date` is a local date, so that is the date to compare.
//
// Holidays are asked for in English. date-holidays drops a holiday that starts at the same instant as another with
// the same name in the asked language, so its set of holidays depends on the language; the engine drops by id (the
// English name's slug) whatever the language. English compares like with like. (In the region's own language CH/NE
// differs: French names its observance 12-26 and its public `12-26 on monday` differently, so date-holidays keeps
// both on a Monday; in English they are both Boxing Day and it keeps one, as the engine does in every language.)
//
// Countries are split across --jobs worker threads (default: the number of CPUs).

import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { Worker, isMainThread, parentPort, workerData } from 'node:worker_threads'
import Holidays from 'date-holidays'
import { momentTimezoneAdapter } from 'caldate/moment-timezone'

const holidaysPkgDir = path.dirname(fileURLToPath(import.meta.resolve('date-holidays/package.json')))
const data = JSON.parse(fs.readFileSync(path.join(holidaysPkgDir, 'data', 'holidays.json'), 'utf8'))

/** Every region path of a country: the country, its states (or country-level regions), and their regions. */
function regionPaths(country) {
  const paths = [[country]]
  const node = data.holidays[country]
  for (const group of ['states', 'regions']) {
    for (const [code, child] of Object.entries(node[group] ?? {})) {
      paths.push([country, code])
      for (const region of Object.keys(child.regions ?? {})) paths.push([country, code, region])
    }
  }
  return paths
}

/** Local YYYY-MM-DD of an instant in `zone`. */
function localDate(instant, zone) {
  const { year, month, day } = momentTimezoneAdapter.fromTimezone(instant, zone)
  return `${String(year).padStart(4, '0')}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`
}

function golden([country, state, region], from, to) {
  // Separate codes, not 'AU.VIC': Data.splitName would split a code that contains '-'.
  let hd = new Holidays({ country, state, region })
  let zone = hd.getTimezones()[0]
  if (!zone) {
    // Without a zone date-holidays computes in the process's zone, which would make the golden files depend on the
    // machine. Every region of date-holidays 4.0.1 has one; a region without one is evaluated in UTC.
    zone = 'UTC'
    hd = new Holidays({ country, state, region }, { timezone: zone })
  }
  const first = `${from}-01-01`
  const last = `${to}-12-31`
  const seen = new Set()
  const entries = []
  for (let year = from - 1; year <= to + 1; year++) {
    for (const h of hd.getHolidays(year, 'en')) {
      const entry = {
        rule: h.rule,
        start: h.date.slice(0, 10),
        end: localDate(new Date(+h.end - 1), zone),
        substitute: h.substitute === true,
        type: h.type
      }
      if (entry.end < first || entry.start > last) continue
      // The same holiday can come back from two neighbouring years' calls; it is one holiday.
      const key = JSON.stringify(entry)
      if (seen.has(key)) continue
      seen.add(key)
      entries.push(entry)
    }
  }
  const cmp = (a, b) => (a < b ? -1 : a > b ? 1 : 0)
  return entries.sort((a, b) => cmp(a.start, b.start) || cmp(a.end, b.end) || cmp(a.rule, b.rule))
}

function writeCountry(country, out, from, to) {
  let files = 0
  let entries = 0
  for (const codes of regionPaths(country)) {
    const result = golden(codes, from, to)
    const file = path.join(out, ...codes.slice(0, -1), codes.at(-1) + '.json')
    fs.mkdirSync(path.dirname(file), { recursive: true })
    fs.writeFileSync(file, '[\n' + result.map((e) => JSON.stringify(e)).join(',\n') + (result.length ? '\n' : '') + ']\n')
    files++
    entries += result.length
  }
  return { files, entries }
}

function silenced(fn) {
  const log = console.error
  console.error = () => {} // date-holidays logs every rule it cannot parse (bengali-revised, tibetan, ...)
  try {
    return fn()
  } finally {
    console.error = log
  }
}

if (!isMainThread) {
  const { countries, out, from, to } = workerData
  const total = { files: 0, entries: 0 }
  silenced(() => {
    for (const country of countries) {
      const { files, entries } = writeCountry(country, out, from, to)
      total.files += files
      total.entries += entries
    }
  })
  parentPort.postMessage(total)
} else {
  const args = process.argv.slice(2)
  const arg = (name) => {
    const i = args.indexOf(name)
    return i >= 0 ? args[i + 1] : undefined
  }
  const out = arg('--out')
  const from = Number(arg('--from'))
  const to = Number(arg('--to'))
  const jobs = Number(arg('--jobs') ?? os.availableParallelism())
  if (!out || !Number.isInteger(from) || !Number.isInteger(to) || from > to || !(jobs >= 1)) {
    console.error('usage: generate.mjs --out <dir> --from <year> --to <year> [--jobs <n>]')
    process.exit(2)
  }

  const started = Date.now()
  // The output directory is replaced, so a region date-holidays drops leaves no stale file. Only a directory this
  // script wrote (it has the marker file) or an empty one is replaced; anything else is refused.
  const dir = path.resolve(out)
  const marker = path.join(dir, '.holidayrules-golden')
  if (fs.existsSync(dir) && fs.readdirSync(dir).length > 0 && !fs.existsSync(marker)) {
    console.error(`${out} is not empty and was not written by generate.mjs; give an empty or new directory`)
    process.exit(2)
  }
  fs.rmSync(dir, { recursive: true, force: true })
  fs.mkdirSync(dir, { recursive: true })
  fs.writeFileSync(marker, '')

  // Largest countries first, dealt round-robin, so the workers finish at about the same time.
  const countries = Object.keys(data.holidays).sort(
    (a, b) => regionPaths(b).length - regionPaths(a).length || a.localeCompare(b)
  )
  const n = Math.min(jobs, countries.length)
  const shares = Array.from({ length: n }, (_, i) => countries.filter((_, j) => j % n === i))
  const results = await Promise.all(
    shares.map(
      (share) =>
        new Promise((resolve, reject) => {
          const worker = new Worker(fileURLToPath(import.meta.url), {
            workerData: { countries: share, out: dir, from, to }
          })
          worker.once('message', resolve)
          worker.once('error', reject)
          worker.once('exit', (code) => code !== 0 && reject(new Error(`worker exited with ${code}`)))
        })
    )
  )
  const files = results.reduce((s, r) => s + r.files, 0)
  const entries = results.reduce((s, r) => s + r.entries, 0)
  const seconds = ((Date.now() - started) / 1000).toFixed(1)
  console.log(
    `date-holidays golden ${from}-${to}: ${countries.length} countries, ${files} region files, ${entries} holidays -> ${out} (${n} jobs, ${seconds}s)`
  )
}
