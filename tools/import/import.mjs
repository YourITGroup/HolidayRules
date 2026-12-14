// Imports date-holidays' data/holidays.json into one self-contained rule file per country (rules/<CC>.json).
//
//   node tools/import/import.mjs [--report]
//
// The output is deterministic: running it again on unchanged input rewrites byte-identical files, which is what
// makes a date-holidays update reviewable as a git diff. Ids already in rules/ are kept for the same path and rule.
// Exits non-zero, writing nothing, if the data holds something the importer would have to guess at.

import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { createRequire } from 'node:module'

const here = path.dirname(fileURLToPath(import.meta.url))
const repo = path.resolve(here, '..', '..')
const rulesDir = path.join(repo, 'rules')
const exceptionsFile = path.join(repo, 'conformance', 'exceptions.json')
const licenseDataFile = path.join(repo, 'LICENSE-DATA.md')
const report = process.argv.includes('--report')

const require = createRequire(import.meta.url)
const dhDir = path.dirname(require.resolve('date-holidays/package.json'))
const source = JSON.parse(fs.readFileSync(path.join(dhDir, 'data', 'holidays.json'), 'utf8'))
const dhVersion = JSON.parse(fs.readFileSync(path.join(dhDir, 'package.json'), 'utf8')).version

const SCHEMA_URL = 'https://youritgroup.github.io/HolidayRules/schema/rule-file.schema.json'
const TYPES = ['public', 'bank', 'school', 'optional', 'observance']
const TYPE_MISSPELLINGS = { observence: 'observance' }
const CORRECTION_REASON = 'type corrected at import; date-holidays drops the holiday'
const STRAY_NAME_KEYS = ['type']
const SUBSTITUTE_SUFFIX = '-substitute'

const errors = []
const corrections = []
const collisions = []
const refsResolved = []
const strayNames = []
const stats = { countries: 0, nodes: 0, days: 0 }

const isObject = (x) => x !== null && typeof x === 'object' && !Array.isArray(x)

/** Lower-case ASCII, diacritics removed, anything else turned into `-`. */
export function slug(text) {
  return text
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}

function correctType(type, where, rule) {
  if (type === undefined) return undefined
  const lower = typeof type === 'string' ? type.toLowerCase() : ''
  const fixed = TYPES.includes(lower) ? lower : TYPE_MISSPELLINGS[lower]
  if (!fixed) {
    errors.push(`unknown type ${JSON.stringify(type)} at ${where} (rule '${rule}')`)
    return type
  }
  if (fixed !== type) corrections.push({ region: where, rule, was: type, now: fixed })
  return fixed
}

/** Date values as strings: `2017` becomes `"2017"`. */
const asDates = (list) => list.map((x) => String(x))

function previousIds(code) {
  const file = path.join(rulesDir, `${code}.json`)
  const ids = new Map()
  if (!fs.existsSync(file)) return ids
  try {
    const walk = (node, p) => {
      for (const [rule, day] of Object.entries(node.days ?? {})) {
        if (isObject(day) && typeof day.id === 'string') ids.set(`${p}\u0000${rule}`, day.id)
      }
      for (const group of ['states', 'regions']) {
        for (const [c, child] of Object.entries(node[group] ?? {})) walk(child, `${p}/${c}`)
      }
    }
    const old = JSON.parse(fs.readFileSync(file, 'utf8'))
    walk(old, old.code ?? code)
  } catch {
    // an unreadable old file just means ids are generated afresh
  }
  return ids
}

function importCountry(code, country) {
  const old = previousIds(code)
  const rename = new Map() // English name -> id, for names that would otherwise share an id with a different name
  for (let attempt = 0; attempt < 100; attempt++) {
    const mark = { ...stats, errors: errors.length, corrections: corrections.length, refs: refsResolved.length, stray: strayNames.length }
    const ctx = { code, old, rename, byName: new Map() }
    const out = { $schema: SCHEMA_URL, schemaVersion: 1, code }
    Object.assign(out, importNode(country, code, undefined, new Map(), ctx))
    stats.countries++

    const conflict = findConflict(out)
    if (!conflict) return out

    // Two different English names share an id within one resolved region: the later one gets `-2` (or the next free).
    const taken = new Set(allIds(out))
    let id = conflict.id
    for (let n = 2; taken.has(id); n++) id = `${conflict.id}-${n}`
    if (rename.has(conflict.second)) {
      errors.push(`${code}: cannot disambiguate '${conflict.second}' at ${conflict.region}`)
      return out
    }
    rename.set(conflict.second, id)
    collisions.push({ country: code, id, base: conflict.id, name: conflict.second, region: conflict.region, other: conflict.first })
    // discard this attempt's side effects
    Object.assign(stats, { countries: mark.countries, nodes: mark.nodes, days: mark.days })
    errors.length = mark.errors
    corrections.length = mark.corrections
    refsResolved.length = mark.refs
    strayNames.length = mark.stray
  }
  errors.push(`${code}: id disambiguation did not settle`)
  return {}
}

const nameKeyOf = (names) => names.en ?? names[Object.keys(names)[0]]

function allIds(file) {
  const ids = []
  const walk = (node) => {
    for (const day of Object.values(node.days ?? {})) if (isObject(day) && day.id) ids.push(day.id)
    for (const group of ['states', 'regions']) for (const child of Object.values(node[group] ?? {})) walk(child)
  }
  walk(file)
  return ids
}

/** The first resolved region in which two different English names share an id, or null. */
function findConflict(file) {
  const check = (node, where, inherited) => {
    const days = new Map(inherited)
    for (const [rule, day] of Object.entries(node.days ?? {})) {
      if (!isObject(day)) days.delete(rule)
      else {
        const before = days.get(rule)
        days.set(rule, { id: day.id ?? before?.id, name: day.name ? nameKeyOf(day.name) : before?.name })
      }
    }
    const byId = new Map()
    for (const { id, name } of days.values()) {
      if (byId.has(id) && byId.get(id) !== name) return { region: where, id, first: byId.get(id), second: name }
      byId.set(id, name)
    }
    for (const group of ['states', 'regions']) {
      for (const [c, child] of Object.entries(node[group] ?? {})) {
        const found = check(child, `${where}/${c}`, days)
        if (found) return found
      }
    }
    return null
  }
  return check(file, file.code, new Map())
}

/**
 * @param node       the node in holidays.json
 * @param where      its region path (`AU`, `AU/VIC`)
 * @param parentLangs effective langs of the parent
 * @param accum      Data.js' accumulated raw rules (key -> merged entry) of the ancestors
 */
function importNode(node, where, parentLangs, accum, ctx) {
  stats.nodes++
  const langs = Array.isArray(node.langs) ? node.langs : parentLangs
  const out = {}

  if (isObject(node.names)) out.names = node.names
  else if (typeof node.name === 'string') out.names = { [langs?.[0] ?? 'en']: node.name }
  else errors.push(`${where} has neither names nor name`)
  if (node.langs !== undefined) out.langs = node.langs
  if (node.zones !== undefined) out.zones = node.zones
  if (node.dayoff !== undefined) out.dayoff = node.dayoff
  if (node.weekend !== undefined) out.weekend = node.weekend

  const own = resolveDays(node, where)
  const next = new Map(accum)
  const days = {}
  for (const [rule, entry] of Object.entries(own)) {
    if (entry === false) {
      days[rule] = false
      next.delete(rule)
      continue
    }
    stats.days++
    days[rule] = importDay(rule, entry, next, where, langs, ctx)
  }
  out.days = days

  for (const group of ['states', 'regions']) {
    if (!isObject(node[group])) continue
    out[group] = {}
    for (const [c, child] of Object.entries(node[group])) {
      out[group][c] = importNode(child, `${where}/${c}`, langs, next, ctx)
    }
  }
  return out
}

/** Data.js `_assign`: a `_days` reference first, this node's own days over it (same key keeps its place). */
function resolveDays(node, where) {
  let days = {}
  if (node._days) {
    const ref = ['holidays', ...[].concat(node._days), 'days']
    let target = source
    for (const key of ref) target = target?.[key]
    if (!target) {
      errors.push(`unknown path for _days at ${where}: ${ref.join('.')}`)
    } else {
      days = { ...target }
      refsResolved.push(`${where} <- ${[].concat(node._days).join('/')} (${Object.keys(target).length} days)`)
    }
  }
  return Object.assign(days, node.days)
}

function importDay(rule, entry, accum, where, langs, ctx) {
  if (!isObject(entry)) {
    errors.push(`${where} '${rule}' is neither an object nor false`)
    return entry
  }
  const merged = { ...accum.get(rule), ...entry }
  accum.set(rule, merged)

  const day = {}
  if (entry._name !== undefined || entry.name !== undefined) {
    const name = effectiveName(merged, where, rule, langs)
    day.id = idFor(ctx, name, where, rule)
    day.name = name
  } else if (merged._name === undefined && merged.name === undefined) {
    errors.push(`${where} '${rule}' has no name at any level`)
  }

  const type = correctType(entry.type, where, rule)
  if (type !== undefined) day.type = type
  if (entry.substitute !== undefined) day.substitute = entry.substitute
  if (entry.active !== undefined) {
    day.active = entry.active.map((a) => {
      const range = {}
      if (a.from !== undefined) range.from = String(a.from)
      if (a.to !== undefined) range.to = String(a.to)
      return range
    })
  }
  if (entry.disable !== undefined) day.disable = asDates(entry.disable)
  if (entry.enable !== undefined) day.enable = asDates(entry.enable)
  if (entry.note !== undefined) day.note = entry.note
  return day
}

/** Data.js: `_.merge({}, names[_name], rule)` - the shared name map, with the rule's own `name` winning per language. */
function effectiveName(merged, where, rule, langs) {
  let shared = {}
  if (merged._name !== undefined) {
    const ref = source.names[merged._name]
    if (!ref) errors.push(`${where} '${rule}': unknown _name ${JSON.stringify(merged._name)}`)
    else shared = ref.name ?? {}
  }
  let own = merged.name
  if (typeof own === 'string') own = { [langs?.[0] ?? 'en']: own } // a bare string is the name in every language
  const names = { ...shared, ...(own ?? {}) }
  // date-holidays has a few days with `type` written inside `name` (so `type` reads as a language); the day stays
  // public, as it does in date-holidays. The stray key is dropped and reported.
  for (const key of Object.keys(names)) {
    if (STRAY_NAME_KEYS.includes(key)) {
      if (!strayNames.some((x) => x.region === where && x.rule === rule)) {
        strayNames.push({ region: where, rule, key, value: names[key] })
      }
      delete names[key]
    }
  }
  return names
}

function idFor(ctx, names, where, rule) {
  const nameKey = nameKeyOf(names)
  if (nameKey === undefined) {
    errors.push(`${where} '${rule}' has an empty name`)
    return 'unnamed'
  }
  const kept = ctx.old.get(`${where}\u0000${rule}`)
  if (kept) {
    if (!ctx.byName.has(nameKey)) ctx.byName.set(nameKey, kept)
    return kept
  }
  // One holiday under different rules and at different levels shares an id, and so do spellings that slug alike.
  if (ctx.byName.has(nameKey)) return ctx.byName.get(nameKey)
  if (ctx.rename.has(nameKey)) {
    ctx.byName.set(nameKey, ctx.rename.get(nameKey))
    return ctx.rename.get(nameKey)
  }

  const id = slug(nameKey)
  if (!id) {
    errors.push(`${where} '${rule}': the name ${JSON.stringify(nameKey)} has no ASCII letters or digits to slug`)
    return 'unnamed'
  }
  if (id.endsWith(SUBSTITUTE_SUFFIX)) {
    errors.push(`${where} '${rule}': the id '${id}' ends in '${SUBSTITUTE_SUFFIX}', which is reserved for substitute days`)
  }
  ctx.byName.set(nameKey, id)
  return id
}

// ---- run --------------------------------------------------------------------------------------------------------

const results = new Map()
for (const [code, country] of Object.entries(source.holidays)) {
  results.set(code, importCountry(code, country))
}

if (errors.length > 0) {
  console.error(`Import failed, nothing written. ${errors.length} problem(s):`)
  for (const e of errors) console.error('  ' + e)
  process.exit(1)
}

/** `path|rule -> id` of a rule file, for the report. */
function idMap(file) {
  const map = new Map()
  const walk = (node, p) => {
    for (const [rule, day] of Object.entries(node.days ?? {})) {
      if (isObject(day) && day.id) map.set(`${p} | ${rule}`, day.id)
    }
    for (const group of ['states', 'regions']) {
      for (const [c, child] of Object.entries(node[group] ?? {})) walk(child, `${p}/${c}`)
    }
  }
  walk(file, file.code)
  return map
}

fs.mkdirSync(rulesDir, { recursive: true })
const existing = new Set(fs.readdirSync(rulesDir).filter((f) => f.endsWith('.json')))
let changedFiles = 0
let totals = { added: 0, removed: 0, changed: 0 }
const lines = []
for (const [code, file] of results) {
  const target = path.join(rulesDir, `${code}.json`)
  const text = JSON.stringify(file, null, 2) + '\n'
  const before = fs.existsSync(target) ? fs.readFileSync(target, 'utf8') : null
  existing.delete(`${code}.json`)
  if (before === text) continue
  changedFiles++
  const oldIds = before ? idMap(JSON.parse(before)) : new Map()
  const newIds = idMap(file)
  const added = [...newIds].filter(([k]) => !oldIds.has(k))
  const removed = [...oldIds].filter(([k]) => !newIds.has(k))
  const changed = [...newIds].filter(([k, v]) => oldIds.has(k) && oldIds.get(k) !== v)
  totals.added += added.length
  totals.removed += removed.length
  totals.changed += changed.length
  lines.push(`${code}.json: ${before ? 'updated' : 'new'}: +${added.length} -${removed.length} ~${changed.length}`)
  if (report) {
    for (const [k, v] of added) lines.push(`    added    ${k} -> ${v}`)
    for (const [k, v] of removed) lines.push(`    removed  ${k} -> ${v}`)
    for (const [k, v] of changed) lines.push(`    changed  ${k}: ${oldIds.get(k)} -> ${v}`)
  }
  fs.writeFileSync(target, text)
}
for (const stale of existing) {
  lines.push(`${stale}: removed (no longer in date-holidays)`)
  fs.rmSync(path.join(rulesDir, stale))
  changedFiles++
}

// conformance/exceptions.json: keep entries that are not import corrections, replace the corrections.
let kept = []
if (fs.existsSync(exceptionsFile)) {
  kept = JSON.parse(fs.readFileSync(exceptionsFile, 'utf8')).filter((e) => e.reason !== CORRECTION_REASON)
}
const exceptions = [
  ...corrections.map((c) => ({ region: c.region, rule: c.rule, reason: CORRECTION_REASON })),
  ...kept,
]
fs.mkdirSync(path.dirname(exceptionsFile), { recursive: true })
fs.writeFileSync(exceptionsFile, JSON.stringify(exceptions, null, 2) + '\n')

// LICENSE-DATA.md: the attribution list is copied from date-holidays' LICENSE.
const dhLicense = fs.readFileSync(path.join(dhDir, 'LICENSE'), 'utf8')
const start = dhLicense.indexOf('CC BY-SA 3.0 Attributions')
const end = dhLicense.indexOf('</attribution>')
if (start < 0 || end < 0) {
  console.error("could not find the attribution list in date-holidays' LICENSE")
  process.exit(1)
}
const attribution = dhLicense.slice(start, end + '</attribution>'.length).trim()
const header = `# Rule data licence

The rule files in \`rules/\` are imported from [date-holidays](https://github.com/commenthol/date-holidays)
${dhVersion} by commenthol (data version ${source.version}) and are licensed under the
[Creative Commons Attribution-ShareAlike 4.0 International licence](https://creativecommons.org/licenses/by-sa/4.0/)
(CC BY-SA 4.0), the licence date-holidays publishes its data under.

You may share and adapt the data, including commercially, if you give attribution, indicate changes
and distribute your adaptations under the same licence.

The same licence and attribution cover the other files in this repository that carry date-holidays rule
strings or data: \`tests/HolidayRules.Tests/Fixtures/parse.json\`, \`tests/HolidayRules.Tests/Fixtures/rules-2000-2050.json\`
and \`conformance/exceptions.json\`. Any golden output generated from date-holidays (\`artifacts/golden/\`, git-ignored)
is covered too.

Changes: the files restructure date-holidays' \`holidays.json\` into one self-contained file per country
(shared \`_name\` references and \`_days\` references are inlined, every holiday has a stable \`id\`) and correct
a few invalid holiday types; see \`conformance/exceptions.json\`.

Attribution: the holiday data is derived from date-holidays, Copyright (c) 2015-present commenthol and
its contributors. The importer (\`tools/import/import.mjs\`) copies the attribution list from date-holidays'
own \`LICENSE\` below. It is licensed there under CC BY-SA 3.0 and the data under CC BY-SA 4.0.

The engine and tools in this repository are MIT licensed; see \`LICENSE\` and \`NOTICE\`.

----

`
fs.writeFileSync(licenseDataFile, header + attribution + '\n')

// ---- report -----------------------------------------------------------------------------------------------------

console.log(`date-holidays ${dhVersion} (data ${source.version}): ${stats.countries} countries, ${stats.nodes} nodes, ${stats.days} day entries`)
console.log(`${changedFiles} file(s) written; ids +${totals.added} -${totals.removed} ~${totals.changed}`)
for (const l of lines) console.log(l)
console.log(`\n_days resolved: ${refsResolved.length}`)
if (report) for (const r of refsResolved) console.log('  ' + r)
console.log(`type corrections: ${corrections.length}`)
for (const c of corrections) console.log(`  ${c.region} '${c.rule}': ${JSON.stringify(c.was)} -> ${c.now}`)
console.log(`stray name keys dropped: ${strayNames.length}`)
for (const x of strayNames) console.log(`  ${x.region} '${x.rule}': name.${x.key} = ${JSON.stringify(x.value)} (day stays public, as in date-holidays)`)
console.log(`id collisions disambiguated: ${collisions.length}`)
for (const c of collisions) {
  console.log(`  ${c.country}: '${c.name}' and '${c.other}' share '${c.base}' in ${c.region}; '${c.name}' now '${c.id}'`)
}
