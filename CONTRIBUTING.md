# Contributing

- Run `dotnet test` before sending a change. Warnings are errors.
- Test fixtures under `tests/HolidayRules.Tests/Fixtures/` are generated from the pinned JavaScript
  packages by the scripts in `tools/`; regenerate them rather than editing by hand.
- Rule data in `rules/` is imported from date-holidays. Fix data upstream where possible.
