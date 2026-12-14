# HolidayRules.Data

The HolidayRules registry: public holiday rule files for 200+ countries, imported from
[date-holidays](https://github.com/commenthol/date-holidays) 4.0.1 and embedded in this assembly. It pairs
with the [`HolidayRules`](https://www.nuget.org/packages/HolidayRules) engine package, which evaluates them.

```csharp
using HolidayRules;
using HolidayRules.Data;

var catalog = HolidayCatalog.Load(RuleFiles.Open());
Console.WriteLine(RuleFiles.Version);
```

- `RuleFiles.Open()` returns one stream per country rule file, ready for `HolidayCatalog.Load`.
- `RuleFiles.Version` is the registry version the files were stamped with, which is this package's version
  (`YYYY.M.D.RUN`, with `-preview` while the registry is in preview).

## Licence

The rule data is licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), the licence
date-holidays publishes its data under. It is derived from date-holidays, Copyright (c) 2015-present
commenthol and its contributors. The attribution list is in `LICENSE-DATA.md`, included in this package.

Source: <https://github.com/YourITGroup/HolidayRules>
