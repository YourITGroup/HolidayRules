# HolidayRules

A C# port of the [date-holidays](https://github.com/commenthol/date-holidays) rule engine, plus the
country rule files imported from it.

- `src/HolidayRules` is the engine (`net10.0`, no dependencies outside the BCL).
- `rules/` holds the imported rule files (CC BY-SA 4.0, see `LICENSE-DATA.md`).
- `tools/` holds Node scripts that import the data and produce reference output from the pinned
  JavaScript packages. They are not part of the engine.
- `tests/HolidayRules.Tests` holds the xUnit tests.

## Build and test

```
dotnet test
cd tools && npm ci
```

## Data

`rules/<CC>.json` is one file per country, generated from date-holidays 4.0.1's `holidays.json`:

```
cd tools && npm ci
node tools/import/import.mjs [--report]   # rewrites rules/, conformance/exceptions.json, LICENSE-DATA.md
node tools/validate.mjs                   # checks rules/*.json against schema/rule-file.schema.json
```

The importer inlines shared `_name` and `_days` references, gives every holiday a stable `id` (the slug of
its English name; ids already in `rules/` are kept), and corrects invalid holiday types. Its output is
deterministic, so a date-holidays update shows up as a reviewable diff. `--report` lists the added, removed
and changed ids per file. Do not edit `rules/` by hand; change the importer.

Licences: engine and tools MIT (`LICENSE`, `NOTICE`); rule data CC BY-SA 4.0 (`LICENSE-DATA.md`).
