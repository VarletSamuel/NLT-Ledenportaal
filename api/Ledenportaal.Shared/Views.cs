namespace Ledenportaal.Shared;

// What the API sends to the app.

public record CodeName(string Code, string Name);
public record SportItem(string Code, string Name, bool IsDiscipline);
public record TestTypeItem(string Code, string Name, string SportCode);
public record SeasonItem(int Id, string Name, DateOnly StartDate, DateOnly EndDate);
public record PersonItem(int Id, string Name);

/// <summary>Lists for the dropdowns. A coach only gets their own groups.</summary>
public record Lookups(
    SportItem[] Sports,
    TestTypeItem[] TestTypes,
    CodeName[] FtpProtocols,
    CodeName[] TrajectoryStages,
    CodeName[] TrajectoryDecisions,
    CodeName[] GuardianRelations,
    SeasonItem[] Seasons,
    int? CurrentSeasonId,
    PersonItem[] Groups,
    PersonItem[] Coaches,
    string[] Locations,
    string[] Weather)
{
    public string SportName(string? code) => code is null ? "Algemeen" : Sports.FirstOrDefault(s => s.Code == code)?.Name ?? code;
    public string TestTypeName(string code) => TestTypes.FirstOrDefault(t => t.Code == code)?.Name ?? code;
    public string SportOfTest(string testTypeCode) => TestTypes.FirstOrDefault(t => t.Code == testTypeCode)?.SportCode ?? "other";
    public string StageName(string code) => Name(TrajectoryStages, code);
    public string DecisionName(string code) => Name(TrajectoryDecisions, code);
    public string ProtocolName(string code) => Name(FtpProtocols, code);
    public string RelationName(string code) => Name(GuardianRelations, code);
    public SeasonItem? CurrentSeason => Seasons.FirstOrDefault(s => s.Id == CurrentSeasonId);

    private static string Name(CodeName[] list, string code) => list.FirstOrDefault(i => i.Code == code)?.Name ?? code;
}

// ---------------------------------------------------------------- signing in

public enum LoginStep
{
    Done,
    /// <summary>The password was right; now the code from the authenticator app.</summary>
    TwoFactorCode,
    /// <summary>The password was right, but this role needs two-step login and it isn't set up yet.</summary>
    TwoFactorSetup,
}

public record LoginResult(LoginStep Step);

/// <summary>The link opens an authenticator app on the phone itself; the QR code is for logging in on another device.</summary>
public record TwoFactorSetup(string Key, string Link, string QrCodeSvg);
public record RecoveryCodes(string[] Codes);

public record Me(int Id, string Name, string Email, string[] Roles, bool MustChangePassword, bool TwoFactorEnabled, int RecoveryCodesLeft)
{
    public bool IsAdmin => Roles.Contains(RoleCodes.Admin);
    public bool IsManager => IsAdmin || Roles.Contains(RoleCodes.HeadCoach);
}

// ------------------------------------------------------------------- members

public record MemberListItem(
    int Id, string FirstName, string LastName, DateOnly BirthDate, DateOnly? LeftOn,
    PersonItem[] Groups, string? StageCode, bool HasConsent, DateOnly? LastReportOn)
{
    public string Name => $"{FirstName} {LastName}";
}

/// <summary>Everything about one member, limited to what the person asking may see.</summary>
public record MemberDossier(
    int Id, string FirstName, string LastName, DateOnly BirthDate, string? Gender, string? Email, string? Phone,
    DateOnly JoinedOn, DateOnly? LeftOn, DateOnly? ConsentDate, string? ConsentGivenBy,
    GuardianItem[] Guardians,
    MembershipItem[] Memberships,
    TrajectoryItem[] Trajectory,
    TestItem[] Tests,
    ResultItem[] Results,
    FeedbackItem[] Feedback,
    ReportItem[] Reports)
{
    public string Name => $"{FirstName} {LastName}";
}

public record GuardianItem(
    int Id, string FirstName, string LastName, string? Email, string? Phone, string RelationCode, bool ReceivesReports,
    string[] OtherChildren)
{
    public string Name => $"{FirstName} {LastName}";
}

/// <summary>Without an end date, someone stays in the group until the end of the season.</summary>
public record MembershipItem(
    int Id, int GroupId, string GroupName, int SeasonId, string SeasonName, DateOnly SeasonEnd, DateOnly StartDate, DateOnly? EndDate, string[] Coaches)
{
    public DateOnly LastDay => EndDate ?? SeasonEnd;
}

public record TrajectoryItem(int Id, string StageCode, string DecisionCode, DateOnly Date, string? Reason, string DecidedBy);

public record LactateStep(int PaceSPerKm, decimal LactateMmol, int? HeartRate);

public record TestItem(
    int Id, int MemberId, string MemberName, string TestTypeCode, DateOnly Date, string Location, int CoachId, string CoachName,
    string Weather, string? Notes, decimal? DurationS, int? DistanceM, int? FtpWatts, string? FtpProtocolCode,
    string? FtpProtocolNote, decimal? WeightKg, int? AverageHeartRate, LactateStep[] Steps)
{
    /// <summary>Whether the person asking may change this.</summary>
    public bool CanEdit { get; init; }
}

public record ResultItem(
    int Id, int CompetitionId, string CompetitionName, DateOnly Date, string Location, string SportCode,
    int MemberId, string MemberName, string Event, string? Category, string Status,
    decimal? TotalS, decimal? SwimS, decimal? T1S, decimal? BikeS, decimal? T2S, decimal? RunS,
    int? OverallRank, int? CategoryRank, string? Notes)
{
    /// <summary>Whether the person asking may change this.</summary>
    public bool CanEdit { get; init; }
}

public record FeedbackItem(int Id, int AuthorId, string AuthorName, DateOnly Date, string? SportCode, string Visibility, string Body)
{
    /// <summary>Whether the person asking may change this.</summary>
    public bool CanEdit { get; init; }
}

public record ReportItem(int Id, DateOnly PeriodStart, DateOnly PeriodEnd, string FileName, string[] Recipients, string CreatedBy, DateTime CreatedAt);

// -------------------------------------------------- groups, competitions, home

public record GroupItem(int Id, string Name, string? Description, int SortOrder, bool IsActive, PersonItem[] Coaches, GroupMemberItem[] Members);
public record GroupMemberItem(int MembershipId, int MemberId, string Name, DateOnly BirthDate, DateOnly StartDate, DateOnly? EndDate);

public record CompetitionItem(int Id, string Name, DateOnly Date, string Location, string SportCode, int ResultCount)
{
    /// <summary>Whether the person asking may change this.</summary>
    public bool CanEdit { get; init; }
}
public record CompetitionDetail(CompetitionItem Competition, ResultItem[] Results);

public record HomePage(HomeGroup[] Groups, TestItem[] RecentTests, HomeAttention? Attention);
public record HomeGroup(int Id, string Name, int MemberCount, string[] Coaches);

/// <summary>What still needs work. Only for the head coach and admins.</summary>
public record HomeAttention(PersonItem[] WithoutGroup, PersonItem[] WithoutConsent, PersonItem[] WithoutEmail, string? LastBackupAt);

// ------------------------------------------------------------------- reports

public record PreparedReport(int Id, string FileName);

/// <summary>The standard text of the mail. {voornaam}, {naam}, {periode} and {afzender} are filled in by the app.</summary>
public record MailTemplate(string Subject, string Body);

// ---------------------------------------------------------------- management

public record UserItem(int Id, string FirstName, string LastName, string Email, string[] Roles, bool IsActive, bool TwoFactorEnabled, bool IsLocked, DateTime? LastLoginAt)
{
    public string Name => $"{FirstName} {LastName}";
}

/// <summary>Shown once to the admin, who passes it on. It has to be changed at the first login.</summary>
public record TemporaryPassword(string Email, string Password);

public record AuditItem(long Id, DateTime At, string? UserName, string Action, string Entity, int? EntityId, int? MemberId, string? MemberName, string? Details);

public enum ImportStatus { New, Exists, Error }
public record ImportRow(int LineNo, ImportStatus Status, string[] Messages, ImportMember Member);
public record ImportPreview(ImportRow[] Rows, string[] IgnoredColumns);
public record ImportResult(int Imported, int Skipped);
