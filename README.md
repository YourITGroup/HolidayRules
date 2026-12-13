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

Licences: engine and tools MIT (`LICENSE`, `NOTICE`); rule data CC BY-SA 4.0 (`LICENSE-DATA.md`).
