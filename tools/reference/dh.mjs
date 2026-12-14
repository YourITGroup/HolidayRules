#!/usr/bin/env node
// Reference output from the pinned date-holidays packages, used to generate test fixtures.
//
//   node tools/reference/dh.mjs parse <out.json>
//   node tools/reference/dh.mjs rules <out.json> --from <year> --to <year>
//
// parse: every distinct rule key in date-holidays' data (the "#n" suffix stripped), as
//        [{ rule, ast }] where ast is Parser.js's token list, or null when the parser rejects the rule.
//        Calendar tokens (hijri, hebrew, chinese, ...) carry the calendar plugin's parsed value in
//        `calendar`, because Parser.js keeps it on a non-enumerable property.
// rules: for each rule that does not need other holidays (no "if is holiday", no "bridge"), the
//        occurrences of a one-holiday country built from that rule, as
//        [{ rule, occurrences: [{ start, end }] }] with YYYY-MM-DD dates, end inclusive.
//
// Normalisation (shared by every reference tool):
//   start = the date part of date-holidays' `date` field. For Hijri and Hebrew rules that start at a
//           time of day (an eve, offsetMinutes -360) `date` already names the main day, which is the
//           day HolidayRules reports; `start` (the instant) would be the evening before.
//   end   = the date part of the `end` instant minus one millisecond, in the holiday's zone. An eve
//           holiday runs eve 18:00 to main-day 18:00, so this is already the main day, not the next.
// All rules are evaluated in the fixed zone UTC so results do not depend on any source country.

import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import Holidays from 'date-holidays'
import { plugins } from 'date-holidays-parser/plugins'

const ZONE = 'UTC'
const here = path.dirname(fileURLToPath(import.meta.url))
const toolsDir = path.resolve(here, '..')

const holidaysPkgDir = path.dirname(fileURLToPath(import.meta.resolve('date-holidays/package.json')))
const parserPkgDir = path.dirname(fileURLToPath(import.meta.resolve('date-holidays-parser/package.json')))
const data = JSON.parse(fs.readFileSync(path.join(holidaysPkgDir, 'data', 'holidays.json'), 'utf8'))

// The package exports map hides Parser.js and CalendarPluginRegistry.js, so load them by file.
const Parser = (await import(pathToFileURL(path.join(parserPkgDir, 'src', 'Parser.js')))).default
const CalendarPluginRegistry = (
  await import(pathToFileURL(path.join(parserPkgDir, 'src', 'CalendarPluginRegistry.js')))
).default

/** Every distinct rule key in the data, `#n` stripped, in first-seen order. */
function distinctRules() {
  const seen = new Set()
  const walk = (node) => {
    if (node.days && typeof node.days === 'object') {
      for (const key of Object.keys(node.days)) seen.add(key.replace(/\s+#\d+$/, ''))
    }
    for (const group of [node.states, node.regions]) {
      if (group) for (const child of Object.values(group)) walk(child)
    }
  }
  for (const country of Object.values(data.holidays)) walk(country)
  return [...seen]
}

function parseRule(rule) {
  const parser = new Parser(undefined, new CalendarPluginRegistry(plugins))
  const tokens = parser.parse(rule)
  if (parser.error) return null
  return tokens.map((token) => (token.calendar ? { ...token, calendar: token.calendar.value } : { ...token }))
}

const ymd = (date) => date.toISOString().slice(0, 10)

function occurrencesOf(rule, from, to) {
  const holidays = {
    XX: { names: { en: 'Test' }, langs: ['en'], zones: [ZONE], days: { [rule]: { name: { en: 'Test' } } } }
  }
  const hd = new Holidays('XX', { data: { holidays, names: {} }, timezone: ZONE })
  const found = new Map()
  for (let year = from; year <= to; year++) {
    for (const h of hd.getHolidays(year)) {
      const start = h.date.slice(0, 10)
      const end = ymd(new Date(+h.end - 1))
      found.set(start + '/' + end, { start, end })
    }
  }
  return [...found.values()].sort((a, b) => a.start.localeCompare(b.start) || a.end.localeCompare(b.end))
}

function main() {
  const [command, out, ...rest] = process.argv.slice(2)
  if (!out || !['parse', 'rules'].includes(command)) {
    console.error('usage: dh.mjs parse <out.json> | dh.mjs rules <out.json> --from <year> --to <year>')
    process.exit(2)
  }
  const arg = (name) => {
    const i = rest.indexOf(name)
    return i >= 0 ? Number(rest[i + 1]) : undefined
  }

  let result
  if (command === 'parse') {
    result = distinctRules().map((rule) => ({ rule, ast: parseRule(rule) }))
  } else {
    const from = arg('--from')
    const to = arg('--to')
    if (!Number.isInteger(from) || !Number.isInteger(to) || from > to) {
      console.error('rules needs --from <year> --to <year>')
      process.exit(2)
    }
    const log = console.error
    console.error = () => {} // date-holidays logs every rule it cannot parse
    try {
      result = distinctRules()
        .filter((rule) => !/if is holiday|bridge/.test(rule))
        .map((rule) => ({ rule, occurrences: occurrencesOf(rule, from, to) }))
    } finally {
      console.error = log
    }
  }
  fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true })
  // One compact JSON value per array element, one per line: same data, a fraction of the size.
  fs.writeFileSync(out, '[\n' + result.map((item) => JSON.stringify(item)).join(',\n') + '\n]\n')
  console.log(`${command}: ${result.length} rules -> ${out}`)
}

main()
