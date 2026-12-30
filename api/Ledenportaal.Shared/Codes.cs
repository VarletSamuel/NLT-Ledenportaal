namespace Ledenportaal.Shared;

// The codes match the fixed lists in data/reference/001_lists.sql.

public static class RoleCodes
{
    public const string Admin = "admin";
    public const string HeadCoach = "head_coach";
    public const string Coach = "coach";
    public const string Member = "member";
    public const string Parent = "parent";

    /// <summary>For [Authorize(Roles = ...)] on what only the head coach and admins may do.</summary>
    public const string Managers = $"{Admin},{HeadCoach}";

    public static string Label(string code) => code switch
    {
        Admin => "Beheerder",
        HeadCoach => "Hoofdtrainer",
        Coach => "Trainer",
        Member => "Lid",
        Parent => "Ouder",
        _ => code,
    };
}

public static class TestTypeCodes
{
    public const string Swim20Min = "swim_20min";
    public const string Run3Km = "run_3km";
    public const string RunLactate = "run_lactate";
    public const string BikeFtp = "bike_ftp";
}

public static class FtpProtocolCodes
{
    public const string TwentyMinutes = "20min";
    public const string Other = "other";
}

public static class DecisionCodes
{
    public const string Start = "start";
    public const string Stop = "stop";
}

public static class FeedbackVisibility
{
    public const string HeadCoach = "head_coach";
    public const string Coaches = "coaches";
    public const string Shared = "shared";

    public static readonly string[] All = [Shared, Coaches, HeadCoach];

    public static string Label(string code) => code switch
    {
        Shared => "Gedeeld met lid en ouders",
        Coaches => "Alleen trainers",
        HeadCoach => "Alleen hoofdtrainer",
        _ => code,
    };
}

public static class ResultStatus
{
    public const string Finished = "finished";
    public const string DidNotFinish = "dnf";
    public const string DidNotStart = "dns";
    public const string Disqualified = "dsq";

    public static readonly string[] All = [Finished, DidNotFinish, DidNotStart, Disqualified];

    public static string Label(string code) => code switch
    {
        Finished => "Uitgelopen",
        DidNotFinish => "Opgegeven (DNF)",
        DidNotStart => "Niet gestart (DNS)",
        Disqualified => "Gediskwalificeerd (DSQ)",
        _ => code,
    };
}

public static class ApiHeaders
{
    /// <summary>The app adds this to every request that changes something. Another website can't.</summary>
    public const string Csrf = "X-Ledenportaal";
}
