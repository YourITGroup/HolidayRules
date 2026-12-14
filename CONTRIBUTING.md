# Contributing

- Run `dotnet test` before sending a change. Warnings are errors.
- Test fixtures under `tests/HolidayRules.Tests/Fixtures/` are generated from the pinned JavaScript
  packages by the scripts in `tools/`; regenerate them rather than editing by hand.

## Add or correct a holiday

1. Edit `rules/<CC>.json` (the country's file). A holiday is an entry under `days`, keyed by its rule string; the file's
   structure is described by `schema/rule-file.schema.json`.
2. Keep `id` stable. It is a lower-case ASCII slug of the English name (`christmas-day`) and consumers
   store it. Do not rename an existing id; give a new holiday a new, unique id within its country.
3. Run the checks:

   ```
   (cd tools && npm ci)
   node tools/validate.mjs
   dotnet test
   ```

   To include the conformance comparison with date-holidays, generate the golden files first and set
   `HOLIDAYRULES_GOLDEN=artifacts/golden`, as in the README.

`rules/` is the source of truth for contributions. Please also send a correction that is right for everyone to
[date-holidays](https://github.com/commenthol/date-holidays), so the next import brings it back by itself.

If your change makes a holiday differ from date-holidays on any date in 2000-2050 (a different rule,
a removed or added day, a different type), the conformance tests fail until you record the difference as an
exception (below). Changes that do not affect dates, such as a name, are not compared and need no exception.

## Rule language

Rules are date-holidays rule strings (`12-25`, `easter -2`, `1st monday in September`,
`04-30 if sunday then next monday`, and so on). The language is defined in the
[date-holidays specification](https://github.com/commenthol/date-holidays/blob/master/docs/specification.md).
`RuleEvaluator.Evaluate(rule, from, to)` evaluates one rule on its own, which is the quickest way to try one.

## Record a conformance exception

The conformance tests compare every region's holidays for 2000-2050 with date-holidays' own answer and fail
on any difference that is not listed in `conformance/exceptions.json`. Holidays whose rule the engine reports
as unsupported are skipped automatically and need no exception.

Add an entry for a difference you have understood and accept:

```json
{
  "region": "JP",
  "rule": "09-22 if 09-21 and 09-23 is public holiday",
  "years": [2009, 2015],
  "reason": "depends on an equinox holiday, unsupported in 1.0"
}
```

- `region` is the region path (`AU`, `AU/VIC`). It also covers the states and regions below it.
- `rule` is the holiday's rule string exactly as in the rule file. Rules with the same English name share an
  id, so keep exceptions to a rule whose name no other rule of the region shares.
- `years` is optional; without it the exception covers every year. Use it, so that an unrelated future
  difference is not hidden.
- `reason` is required and says why the difference is accepted.

An exception accepts both sides of a difference: a date-holidays day the engine lacks, and an engine day
date-holidays lacks. The `Every_exception_is_needed` test fails if the region or rule does not exist, there
is no reason, or the exception no longer accepts anything, so remove entries once they stop being needed.
Run `HOLIDAYRULES_GOLDEN=artifacts/golden dotnet test --filter ConformanceTests` to check.

## Update date-holidays (manual, maintainer)

The import is a reviewed step; it does not overwrite the repository's decisions silently. The importer
rewrites every `rules/<CC>.json` from date-holidays and only carries ids over for the same path and rule, so
local corrections can be reverted by it.

1. In `tools/`, install the new pinned versions: `npm i --save-exact date-holidays@<new>
   date-holidays-parser@<new>` (and the calendar libraries if they changed), then commit
   `package.json` and `package-lock.json`.
2. Run `node tools/import/import.mjs --report` from the repository root and read the report: added, removed
   and changed ids per file, and any id collisions.
3. Review the `git diff` of `rules/`. Restore any local correction the import reverted (`git checkout -p
   rules/`, or re-apply it by hand). Date-affecting local deviations are listed in
   `conformance/exceptions.json`, and `Every_exception_is_needed` fails when an import has reverted one,
   because the exception then accepts nothing. Deviations that do not change dates (names, ids) are not in
   that file and are not caught by any test, so check the diff for them. A rule string you changed becomes a
   new key, so the import adds it back as a new day and drops yours.
4. Regenerate the fixtures (`tools/reference`) and the golden files, run `node tools/validate.mjs` and
   `HOLIDAYRULES_GOLDEN=artifacts/golden dotnet test -c Release`, and add or remove conformance exceptions as
   the differences require.
5. A removed or renamed id is a breaking change for consumers; do not accept one without a reason.
