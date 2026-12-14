// Validates every rules/*.json against schema/rule-file.schema.json. Exits non-zero if any file is invalid.
//
//   node tools/validate.mjs

import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import Ajv2020 from 'ajv/dist/2020.js'

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const rulesDir = path.join(repo, 'rules')
const schema = JSON.parse(fs.readFileSync(path.join(repo, 'schema', 'rule-file.schema.json'), 'utf8'))

const ajv = new Ajv2020({ allErrors: true, strict: true })
const validate = ajv.compile(schema)

const files = fs.readdirSync(rulesDir).filter((f) => f.endsWith('.json')).sort()
let failed = 0
for (const file of files) {
  let data
  try {
    data = JSON.parse(fs.readFileSync(path.join(rulesDir, file), 'utf8'))
  } catch (e) {
    console.error(`${file}: not JSON: ${e.message}`)
    failed++
    continue
  }
  if (!validate(data)) {
    failed++
    console.error(`${file}: invalid`)
    for (const err of validate.errors.slice(0, 10)) console.error(`  ${err.instancePath || '/'} ${err.message}`)
  } else if (data.code + '.json' !== file) {
    failed++
    console.error(`${file}: code '${data.code}' does not match the file name`)
  }
}

console.log(`${files.length - failed} of ${files.length} rule files valid`)
process.exit(failed === 0 ? 0 : 1)
