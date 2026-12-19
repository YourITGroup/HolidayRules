# HolidayRules

[![CI](https://github.com/YourITGroup/HolidayRules/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/YourITGroup/HolidayRules/actions/workflows/ci.yml)
[![Publish registry](https://github.com/YourITGroup/HolidayRules/actions/workflows/publish.yml/badge.svg?branch=main)](https://github.com/YourITGroup/HolidayRules/actions/workflows/publish.yml)
[![HolidayRules on NuGet](https://img.shields.io/nuget/vpre/HolidayRules?label=HolidayRules)](https://www.nuget.org/packages/HolidayRules)
[![HolidayRules.Data on NuGet](https://img.shields.io/nuget/vpre/HolidayRules.Data?label=HolidayRules.Data)](https://www.nuget.org/packages/HolidayRules.Data)

A C# port of the [date-holidays](https://github.com/commenthol/date-holidays) rule engine, plus the
country rule files imported from it.

- `src/HolidayRules` is the engine (`net10.0`, no dependencies outside the BCL).
- `rules/` holds the imported rule files (CC BY-SA 4.0, see `LICENSE-DATA.md`).
- `tools/` holds Node scripts that import the data and produce reference output from the pinned
  JavaScript packages. They are not part of the engine.
- `tests/HolidayRules.Tests` holds the xUnit tests.

## Packages

| Package | Contents | Licence |
| --- | --- | --- |
| `HolidayRules` | The engine: parses and evaluates date-holidays rule strings and resolves a region's holidays. | MIT |
| `HolidayRules.Data` | The rule files in `rules/`, embedded, with `RuleFiles.Open()`. | CC BY-SA 4.0 (attribution in `LICENSE-DATA.md`) |

The engine ships as `1.0.0-preview.1` until further notice. The data package is versioned
`YYYY.M.D.RUN` (the UTC date of the publish run and its run number), with `-preview` appended while the
repository variable `DATA_PRERELEASE` is `true`.

## Published registry

Every change to `rules/`, `schema/`, `src/` or the publisher on `main` publishes to GitHub Pages at
<https://youritgroup.github.io/HolidayRules/>:

- `index.json`, the registry index (version, regions, file locations);
- `rules/<CC>.json`, the rule files, stamped with the registry version;
- `dates/<path>.json`, one dates file per country and region path, covering 1 January last year to 31 December five years ahead, relative to the
  publish date;
- `schema/rule-file.schema.json`, the schema for rule files.

## Supported calendars

Gregorian (including nth weekdays, weekday shifts, substitutes, year conditions, `since` / `prior to`,
durations and times), Easter (including Orthodox, and Julian), Julian, Hijri (table 1970-2076), Hebrew
(table 1969-2099), Jalaali, Chinese, Korean and Vietnamese (dates and solar terms), plus
`every N weeks since YYYY-MM-DD` and `<nth> <weekday> in every month`.

Not supported in 1.0: the Bengali revised calendar and equinox/solstice rules (`march equinox` and so on).
A holiday with such a rule is reported as `UnsupportedRule` in `HolidayCatalog.Problems` and skipped; the
rest of the file loads. Tibetan is planned for 1.x. Outside the Hijri and Hebrew tables a year has no
occurrence.

## Maintainer setup (one-off)

Nothing is published until these are done.

1. **Pages:** Settings > Pages > Source: **GitHub Actions**.
2. **Repository variables** (Settings > Secrets and variables > Actions > Variables):
   - `DATA_PRERELEASE` = `true` while the registry is in preview (versions get `-preview`);
   - `NUGET_USER` = the nuget.org account that owns the packages. While it is empty the NuGet steps are
     skipped, so Pages can go live first.
3. **nuget.org trusted publishing policy** for the repository `YourITGroup/HolidayRules`, one policy per
   workflow: `publish.yml` (data package) and `release-engine.yml` (engine package).

Releasing the data package is automatic (the publish workflow tags `data-v<version>`). Release the engine by
pushing a tag such as `engine-v1.0.0-preview.1`; the package version is the tag without `engine-v`.

## Build and test

```
(cd tools && npm ci)
node tools/validate.mjs
node tools/conformance/generate.mjs --out artifacts/golden --from 2000 --to 2050
HOLIDAYRULES_GOLDEN=artifacts/golden dotnet test -c Release
```

Without `HOLIDAYRULES_GOLDEN` the conformance tests are skipped. CI runs all of the above.

## Data

`rules/<CC>.json` is one file per country, generated from date-holidays 4.0.1's `holidays.json`:

```
(cd tools && npm ci)
node tools/import/import.mjs [--report]   # rewrites rules/, conformance/exceptions.json, LICENSE-DATA.md
node tools/validate.mjs                   # checks rules/*.json against schema/rule-file.schema.json
```

The importer inlines shared `_name` and `_days` references, gives every holiday a stable `id` (the slug of
its English name; ids already in `rules/` are kept), and corrects invalid holiday types. Its output is
deterministic, so a date-holidays update shows up as a reviewable diff. `--report` lists the added, removed
and changed ids per file. `rules/` is the source of truth for contributions: correct a holiday by editing
the file (see `CONTRIBUTING.md`). Importing a newer date-holidays is a manual, reviewed step, not an authority
that overwrites; the maintainer restores local corrections the import reverts.

Licences: engine and tools MIT (`LICENSE`, `NOTICE`); rule data CC BY-SA 4.0 (`LICENSE-DATA.md`).
