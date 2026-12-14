namespace HolidayRules;

/// <summary>A holiday's type, as date-holidays defines it.</summary>
public enum HolidayType
{
    /// <summary>A public holiday: the default when a rule file gives no type.</summary>
    Public,

    /// <summary>A bank holiday: banks and some offices close.</summary>
    Bank,

    /// <summary>A school holiday.</summary>
    School,

    /// <summary>An optional holiday: employees may choose to take it.</summary>
    Optional,

    /// <summary>An observance, not a day off.</summary>
    Observance,
}
