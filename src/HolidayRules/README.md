# HolidayRules

A C# port of the [date-holidays](https://github.com/commenthol/date-holidays) rule engine. It parses and
evaluates date-holidays rule strings and resolves a region's holidays through country, state and region
inheritance. No dependencies outside the BCL, no network or file access: you pass rule files in as streams
or strings. Pair it with the `HolidayRules.Data` package for the country rule files.

```csharp
using HolidayRules;
using HolidayRules.Data;

var catalog = HolidayCatalog.Load(RuleFiles.Open());

var holidays = catalog.Holidays(
    "AU/VIC", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), ["en"]);

foreach (var holiday in holidays)
    Console.WriteLine($"{holiday.Start}: {holiday.Name}");
```

`catalog.Problems` lists any rule or file that was skipped (for example a rule the engine does not support).

## Supported calendars

Gregorian, Easter and Orthodox Easter, Julian, Chinese, Korean and Vietnamese (dates and solar terms),
Hijri, Hebrew and Jalaali, plus nth weekdays, weekday shifts, substitutes, year conditions, durations and
times. Not supported: `bengali-revised`, `tibetan` and equinox/solstice rules.

## Licence

The engine is MIT licensed. It ports date-holidays-parser and related libraries; their notices are in
`NOTICE`.

Source: <https://github.com/YourITGroup/HolidayRules>
