namespace HolidayRules.Tests.Catalog;

// Expected dates were confirmed by running date-holidays 4.0.1 (tools/node_modules) over Files/XA.json, with
// `new Holidays('XA.ST.RG', { data: { holidays: { XA: … } }, timezone: 'UTC' }).getHolidays(year)`.
public class HolidayCatalogTests
{
    private static readonly string[] En = ["en"];

    private static readonly HolidayCatalog Catalog = LoadFiles();

    private static HolidayCatalog LoadFiles() =>
        HolidayCatalog.Load(new[] { "XA.json", "XB.json" }.Select(name => File.OpenRead(FilePath(name))));

    private static string FilePath(string name) => Path.Combine(AppContext.BaseDirectory, "Catalog", "Files", name);

    private static IReadOnlyList<HolidayOccurrence> Year(string region, int year, IReadOnlyList<string>? languages = null) =>
        Catalog.Holidays(region, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), languages ?? En);

    private static string[] Dates(IEnumerable<HolidayOccurrence> holidays, string id) =>
        holidays.Where(h => h.Id == id).Select(h => $"{h.Start:yyyy-MM-dd}/{h.End:yyyy-MM-dd}").ToArray();

    private static HolidayOccurrence Single(IEnumerable<HolidayOccurrence> holidays, string id) =>
        Assert.Single(holidays, h => h.Id == id);

    [Fact]
    public void Region_inherits_state_and_country_days()
    {
        var region = Year("XA/ST/RG", 2026);

        Assert.Equal(["2026-01-01/2026-01-01"], Dates(region, "new-years-day")); // country
        Assert.Equal(["2026-09-09/2026-09-09"], Dates(region, "state-day")); // state
        Assert.Equal(["2026-11-11/2026-11-11"], Dates(region, "region-day")); // region

        var country = Year("XA", 2026);
        Assert.Empty(Dates(country, "state-day"));
        Assert.Empty(Dates(country, "region-day"));
        Assert.Empty(Dates(Year("XA/ST", 2026), "region-day"));
    }

    [Fact]
    public void False_removes_an_inherited_day()
    {
        Assert.Equal(["2026-08-01/2026-08-01"], Dates(Year("XA", 2026), "summer-day"));
        Assert.Equal(["2026-08-01/2026-08-01"], Dates(Year("XA/S2", 2026), "summer-day"));
        Assert.Empty(Dates(Year("XA/ST", 2026), "summer-day"));
        Assert.Empty(Dates(Year("XA/ST/RG", 2026), "summer-day"));
    }

    [Fact]
    public void Active_ranges_enable_and_disable_apply()
    {
        // active [2025-01-01, 2028-01-01)
        Assert.Empty(Dates(Year("XA", 2024), "flag-day"));
        Assert.Equal(["2025-06-15/2025-06-15"], Dates(Year("XA", 2025), "flag-day"));
        Assert.Equal(["2027-06-15/2027-06-15"], Dates(Year("XA", 2027), "flag-day"));
        Assert.Empty(Dates(Year("XA", 2028), "flag-day"));

        // disable 2027-05-01, enable 2027-05-03
        Assert.Equal(["2026-05-01/2026-05-01"], Dates(Year("XA", 2026), "labour-day"));
        Assert.Equal(["2027-05-03/2027-05-03"], Dates(Year("XA", 2027), "labour-day"));
        Assert.Equal(["2028-05-01/2028-05-01"], Dates(Year("XA", 2028), "labour-day"));
    }

    [Fact]
    public void Substitute_occurrence_has_its_own_id()
    {
        var y2026 = Year("XA", 2026);
        var boxing = Single(y2026, "boxing-day");
        Assert.Equal(new DateOnly(2026, 12, 26), boxing.Start);
        Assert.False(boxing.Substitute);

        var substitute = Single(y2026, "boxing-day-substitute");
        Assert.Equal(new DateOnly(2026, 12, 28), substitute.Start);
        Assert.Equal(new DateOnly(2026, 12, 28), substitute.End);
        Assert.True(substitute.Substitute);
        Assert.Equal("Boxing Day", substitute.Name);

        // 2027-12-26 is a Sunday: no substitute.
        var y2027 = Year("XA", 2027);
        Assert.Equal(["2027-12-26/2027-12-26"], Dates(y2027, "boxing-day"));
        Assert.Empty(Dates(y2027, "boxing-day-substitute"));
    }

    [Fact]
    public void One_bad_rule_does_not_stop_the_file()
    {
        var invalid = Assert.Single(Catalog.Problems, p => p.Rule == "10-03 on sundy");
        Assert.Equal(new CatalogProblem("XA.json", "XA", "10-03 on sundy", CatalogProblemKind.InvalidRule, invalid.Reason), invalid);
        Assert.False(string.IsNullOrWhiteSpace(invalid.Reason));

        var unsupported = Assert.Single(Catalog.Problems, p => p.Rule == "tibetan 1-0-1");
        Assert.Equal("XA.json", unsupported.File);
        Assert.Equal("XA", unsupported.RegionPath);
        Assert.Equal(CatalogProblemKind.UnsupportedRule, unsupported.Kind);
        Assert.Contains("tibetan", unsupported.Reason);

        // Every other holiday resolves, in date-holidays' order.
        var ids = Year("XA", 2026).Select(h => $"{h.Start:MM-dd} {h.Id}").ToArray();
        Assert.Equal(
        [
            "12-30 year-end-break", // 2025-12-30 P4D overlaps 1 January
            "01-01 new-years-day",
            "03-01 leap-day",
            "03-20 end-of-ramadan",
            "04-06 easter-monday",
            "05-01 labour-day",
            "06-15 flag-day",
            "08-01 summer-day",
            "09-21 respect-day",
            "09-22 autumn-day",
            "12-24 christmas-eve",
            "12-26 boxing-day",
            "12-28 boxing-day-substitute",
            "12-30 year-end-break",
        ], ids);
    }

    [Fact]
    public void Newer_schema_file_is_skipped()
    {
        Assert.DoesNotContain(Catalog.Regions(null, En), r => r.Code == "XB");
        Assert.False(Catalog.HasRegion("XB"));
        var problem = Assert.Single(Catalog.Problems, p => p.Kind == CatalogProblemKind.NewerSchema);
        Assert.Equal("XB.json", problem.File);
        Assert.Null(problem.Rule);
        Assert.Contains("2", problem.Reason);
    }

    [Fact]
    public void Occurrence_overlapping_the_window_start_is_included()
    {
        var january = Catalog.Holidays("XA", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), En);

        var yearEnd = Single(january, "year-end-break");
        Assert.Equal(new DateOnly(2026, 12, 30), yearEnd.Start);
        Assert.Equal(new DateOnly(2027, 1, 2), yearEnd.End);
        Assert.Equal(HolidayType.School, yearEnd.Type);
        Assert.Equal(["2027-01-01/2027-01-01"], Dates(january, "new-years-day"));

        // Nothing that ended before the window.
        Assert.Empty(Dates(january, "boxing-day"));
    }

    [Fact]
    public void Names_fall_back_by_language()
    {
        string NewYear(params string[] languages) => Single(Year("XA", 2026, languages), "new-years-day").Name;

        Assert.Equal("Neujahrstag", NewYear("de-CH")); // case-insensitive exact match
        Assert.Equal("Neujahr", NewYear("de-AT")); // base language
        Assert.Equal("Neujahr", NewYear("fr")); // the country's own language (de), not the first in the map (en)
        Assert.Equal("New Year's Day", NewYear("fr", "EN")); // a later requested language beats the country's
        Assert.Equal("Neujahr", NewYear()); // no languages: the country's own

        // Neither requested nor the country's language: the first name in the map.
        Assert.Equal("Summer Day", Single(Year("XA", 2026, ["fr"]), "summer-day").Name);

        var names = Single(Year("XA", 2026, ["fr"]), "new-years-day").Names;
        Assert.Equal(3, names.Count);
        Assert.Equal("New Year's Day", names["en"]);
        Assert.Equal("Neujahr", names["de"]);
        Assert.Equal("Neujahrstag", names["de-ch"]);

        // Region names use the same rule.
        Assert.Equal("Beispiel A", Assert.Single(Catalog.Regions(null, ["de-AT"])).Name);
        Assert.Equal("Example A", Assert.Single(Catalog.Regions(null, En)).Name);
    }

    [Fact]
    public void Region_paths_are_case_insensitive()
    {
        Assert.True(Catalog.HasRegion("xa/st"));
        Assert.True(Catalog.HasRegion("Xa/St/rG"));
        Assert.Equal(["2026-09-09/2026-09-09"], Dates(Year("xa/st", 2026), "state-day"));
        Assert.Equal(["XA/ST", "XA/S2"], Catalog.Regions("xa", En).Select(r => r.Path));
        Assert.Equal(["XA/ST/RG"], Catalog.Regions("xA/sT", En).Select(r => r.Path));
    }

    [Fact]
    public void Unknown_region_throws()
    {
        var day = new DateOnly(2026, 1, 1);
        Assert.Throws<ArgumentException>(() => Catalog.Holidays("XA/NOPE", day, day, En));
        Assert.Throws<ArgumentException>(() => Catalog.Holidays("XB", day, day, En)); // skipped file
        Assert.Throws<ArgumentException>(() => Catalog.Holidays("", day, day, En));
        Assert.Throws<ArgumentException>(() => Catalog.Regions("XZ", En));
        Assert.False(Catalog.HasRegion("XA/NOPE"));
    }

    [Fact]
    public void Type_defaults_to_public()
    {
        var y2026 = Year("XA", 2026);
        Assert.Equal(HolidayType.Public, Single(y2026, "new-years-day").Type);
        Assert.Equal(HolidayType.Bank, Single(y2026, "labour-day").Type);
        Assert.Equal(HolidayType.Observance, Single(y2026, "flag-day").Type);
        Assert.Equal(HolidayType.Optional, Single(y2026, "leap-day").Type);
        Assert.All(y2026.Where(h => h.Id == "year-end-break"), h => Assert.Equal(HolidayType.School, h.Type));
    }

    [Fact]
    public void If_is_holiday_rules_see_the_regions_other_holidays()
    {
        // NZ/OTA's anniversary rule from date-holidays' data: in 2035 the Monday it moves to is Easter Monday
        // (2035-03-26), so it moves on to the next Monday. date-holidays gives NZ/OTA 2035-04-02 too.
        Assert.Equal(["2026-03-23/2026-03-23"], Dates(Year("XA/ST/RG", 2026), "anniversary-day"));
        Assert.Equal(["2027-03-22/2027-03-22"], Dates(Year("XA/ST/RG", 2027), "anniversary-day"));
        Assert.Equal(["2035-04-02/2035-04-02"], Dates(Year("XA/ST/RG", 2035), "anniversary-day"));
        Assert.Equal(["2035-03-26/2035-03-26"], Dates(Year("XA/ST/RG", 2035), "easter-monday"));

        // A bridge day: 09-21 only when 09-20 and 09-22 are both public holidays (2027: 09-20 is the 3rd Monday).
        Assert.Empty(Dates(Year("XA", 2026), "bridge-day"));
        Assert.Equal(["2027-09-21/2027-09-21"], Dates(Year("XA", 2027), "bridge-day"));

        // Standalone, the same rules still need a region.
        Assert.Equal(RuleStatus.Unsupported,
            RuleEvaluator.Evaluate("09-21 if 09-20 and 09-22 is public holiday", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)).Status);
    }

    [Fact]
    public void Regions_lists_children_with_has_children()
    {
        Assert.Equal([new RegionInfo("XA", "XA", "Example A", true)], Catalog.Regions(null, En));
        Assert.Equal(
            [new RegionInfo("XA/ST", "ST", "State", true), new RegionInfo("XA/S2", "S2", "Second State", false)],
            Catalog.Regions("XA", En));
        Assert.Equal([new RegionInfo("XA/ST/RG", "RG", "Region", false)], Catalog.Regions("XA/ST", En));
        Assert.Empty(Catalog.Regions("XA/ST/RG", En));

        // A country whose sub-regions sit directly under it (date-holidays' country-level "regions").
        var catalog = HolidayCatalog.LoadJson(
        [
            """
            { "schemaVersion": 1, "code": "XC", "names": { "en": "Example C" }, "langs": ["en"],
              "days": { "01-01": { "id": "new-years-day", "name": { "en": "New Year's Day" } } },
              "regions": { "R1": { "names": { "en": "Region One" },
                                   "days": { "02-02": { "id": "r1-day", "name": { "en": "R1 Day" } } } } } }
            """,
        ]);
        Assert.Empty(catalog.Problems);
        Assert.Equal([new RegionInfo("XC/R1", "R1", "Region One", false)], catalog.Regions("XC", En));
        var r1 = catalog.Holidays("XC/R1", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), En);
        Assert.Equal(["new-years-day", "r1-day"], r1.Select(h => h.Id));
    }

    [Fact]
    public void Hijri_and_part_day_holidays_report_their_main_day_and_times()
    {
        var y2026 = Year("XA", 2026);

        // Ruling 9: an eve holiday is reported on its main day, without times.
        var eid = Single(y2026, "end-of-ramadan");
        Assert.Equal((new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 20)), (eid.Start, eid.End));
        Assert.Null(eid.StartTime);
        Assert.Null(eid.EndTime);

        var eve = Single(y2026, "christmas-eve");
        Assert.Equal((new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 24)), (eve.Start, eve.End));
        Assert.Equal(new TimeOnly(14, 0), eve.StartTime);
        Assert.Null(eve.EndTime);

        // Ruling 7: 02-29 in a non-leap year is 1 March, as in date-holidays.
        Assert.Equal(["2027-03-01/2027-03-01"], Dates(Year("XA", 2027), "leap-day"));
        Assert.Equal(["2028-02-29/2028-02-29"], Dates(Year("XA", 2028), "leap-day"));
    }

    [Fact]
    public void A_broken_file_is_reported_and_the_others_load()
    {
        var catalog = HolidayCatalog.LoadJson(
        [
            "{ not json",
            """{ "code": "XD", "days": {} }""",
            """
            { "schemaVersion": 1, "code": "XE", "names": { "en": "Example E" },
              "days": {
                "01-01": { "id": "new-years-day", "name": { "en": "New Year's Day" } },
                "01-02": { "name": { "en": "No Id" } },
                "01-03": { "id": "bad-type", "name": { "en": "Bad Type" }, "type": "holiday" },
                "01-04": { "id": "bad-active", "name": { "en": "Bad Active" }, "active": [{}] },
                "01-05": true
              } }
            """,
        ]);

        Assert.Equal(2, catalog.Problems.Count(p => p.Kind == CatalogProblemKind.InvalidFile));
        Assert.Equal(["01-02", "01-03", "01-04", "01-05"],
            catalog.Problems.Where(p => p.Kind == CatalogProblemKind.InvalidRule).Select(p => p.Rule).Order());
        Assert.All(catalog.Problems.Where(p => p.Kind == CatalogProblemKind.InvalidRule), p => Assert.Equal("XE", p.RegionPath));
        Assert.Equal(["XE"], catalog.Regions(null, En).Select(r => r.Path));
        Assert.Equal(["new-years-day"],
            catalog.Holidays("XE", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), En).Select(h => h.Id));
    }

    [Fact]
    public void A_second_file_for_the_same_country_is_reported()
    {
        var json = """{ "schemaVersion": 1, "code": "XF", "names": { "en": "F" }, "days": {} }""";
        var catalog = HolidayCatalog.LoadJson([json, json.Replace("\"F\"", "\"F again\"")]);

        var problem = Assert.Single(catalog.Problems);
        Assert.Equal(CatalogProblemKind.InvalidFile, problem.Kind);
        Assert.Equal("F", Assert.Single(catalog.Regions(null, En)).Name);
    }

    [Fact]
    public void Load_disposes_the_streams_it_reads()
    {
        var stream = File.OpenRead(FilePath("XA.json"));
        HolidayCatalog.Load([stream]);
        Assert.False(stream.CanRead);
    }

    [Fact]
    public void A_loaded_catalog_can_be_shared_across_threads()
    {
        var expected = Year("XA/ST/RG", 2035).Select(h => $"{h.Id} {h.Start}").ToArray();
        var results = new string[64][];
        Parallel.For(0, results.Length, i => results[i] = Year("XA/ST/RG", 2035).Select(h => $"{h.Id} {h.Start}").ToArray());
        Assert.All(results, r => Assert.Equal(expected, r));
    }
}
