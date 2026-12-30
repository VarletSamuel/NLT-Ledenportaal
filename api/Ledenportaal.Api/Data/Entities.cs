namespace Ledenportaal.Api.Data;

// One class per table in data/schema. The SQL files define the database; these classes only follow it.

/// <summary>Every change to these ends up in the audit log.</summary>
public interface IAudited
{
    int? AuditId { get; }
    int? AuditMemberId { get; }
}

public class Role
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool CanLogIn { get; set; }
    public bool RequiresTwoFactor { get; set; }
    public int SortOrder { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string SecurityStamp { get; set; } = "";
    public bool MustChangePassword { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public string? AuthenticatorKey { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<UserRole> Roles { get; set; } = [];
    public List<UserRecoveryCode> RecoveryCodes { get; set; } = [];
}

public class UserRole
{
    public int UserId { get; set; }
    public string RoleCode { get; set; } = "";
    public Role Role { get; set; } = null!;
}

public class UserRecoveryCode
{
    public int UserId { get; set; }
    public string CodeHash { get; set; } = "";
}

// ------------------------------------------------------------- fixed lists

public class Sport
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDiscipline { get; set; }
    public int SortOrder { get; set; }
}

public class TestType
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string SportCode { get; set; } = "";
    public int SortOrder { get; set; }
}

public abstract class ListItem
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

public class FtpProtocol : ListItem;
public class TrajectoryStage : ListItem;
public class TrajectoryDecision : ListItem;
public class GuardianRelation : ListItem;

// ------------------------------------------------------- members and parents

public class Member : IAudited
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public string? Gender { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public DateOnly JoinedOn { get; set; }
    public DateOnly? LeftOn { get; set; }
    public DateOnly? ConsentDate { get; set; }
    public string? ConsentGivenBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<MemberGuardian> Guardians { get; set; } = [];
    public List<GroupMembership> Memberships { get; set; } = [];
    public List<TrajectoryStep> Trajectory { get; set; } = [];
    public List<Test> Tests { get; set; } = [];
    public List<CompetitionResult> Results { get; set; } = [];
    public List<Feedback> Feedback { get; set; } = [];
    public List<Report> Reports { get; set; } = [];

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => Id;
}

public class Guardian : IAudited
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }

    public List<MemberGuardian> Members { get; set; } = [];

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => null;  // can belong to several members
}

public class MemberGuardian : IAudited
{
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int GuardianId { get; set; }
    public Guardian Guardian { get; set; } = null!;
    public string RelationCode { get; set; } = "";
    public bool ReceivesReports { get; set; }

    int? IAudited.AuditId => GuardianId;
    int? IAudited.AuditMemberId => MemberId;
}

// -------------------------------------------------------- seasons and groups

public class Season : IAudited
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => null;
}

public class Group : IAudited
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public List<GroupCoach> Coaches { get; set; } = [];
    public List<GroupMembership> Memberships { get; set; } = [];

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => null;
}

public class GroupCoach : IAudited
{
    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;
    public int SeasonId { get; set; }
    public Season Season { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    int? IAudited.AuditId => GroupId;
    int? IAudited.AuditMemberId => null;
}

public class GroupMembership : IAudited
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;
    public int SeasonId { get; set; }
    public Season Season { get; set; } = null!;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

// ---------------------------------------------------- tests and competitions

public class Test : IAudited
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string TestTypeCode { get; set; } = "";
    public DateOnly TestDate { get; set; }
    public string Location { get; set; } = "";
    public int CoachId { get; set; }
    public User Coach { get; set; } = null!;
    public string Weather { get; set; } = "";
    public string? Notes { get; set; }
    public decimal? DurationS { get; set; }
    public int? DistanceM { get; set; }
    public int? FtpWatts { get; set; }
    public string? FtpProtocolCode { get; set; }
    public string? FtpProtocolNote { get; set; }
    public decimal? WeightKg { get; set; }
    public int? AverageHeartRate { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<LactateStepRow> Steps { get; set; } = [];

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

public class LactateStepRow
{
    public int TestId { get; set; }
    public int StepNo { get; set; }
    public int PaceSPerKm { get; set; }
    public decimal LactateMmol { get; set; }
    public int? HeartRate { get; set; }
}

public class Competition : IAudited
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly CompetitionDate { get; set; }
    public string Location { get; set; } = "";
    public string SportCode { get; set; } = "";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<CompetitionResult> Results { get; set; } = [];

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => null;
}

public class CompetitionResult : IAudited
{
    public int Id { get; set; }
    public int CompetitionId { get; set; }
    public Competition Competition { get; set; } = null!;
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string Event { get; set; } = "";
    public string? Category { get; set; }
    public string Status { get; set; } = "";
    public decimal? TotalS { get; set; }
    public decimal? SwimS { get; set; }
    public decimal? T1S { get; set; }
    public decimal? BikeS { get; set; }
    public decimal? T2S { get; set; }
    public decimal? RunS { get; set; }
    public int? OverallRank { get; set; }
    public int? CategoryRank { get; set; }
    public string? Notes { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

// ------------------------------------------ trajectories, feedback, reports

public class TrajectoryStep : IAudited
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public string StageCode { get; set; } = "";
    public string DecisionCode { get; set; } = "";
    public DateOnly DecisionDate { get; set; }
    public string? Reason { get; set; }
    public int DecidedBy { get; set; }
    public User DecidedByUser { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

public class Feedback : IAudited
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public DateOnly FeedbackDate { get; set; }
    public string? SportCode { get; set; }
    public string Visibility { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

public class Report : IAudited
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string FileName { get; set; } = "";
    public byte[] Pdf { get; set; } = [];
    public string[] Recipients { get; set; } = [];
    public int CreatedBy { get; set; }
    public User CreatedByUser { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    int? IAudited.AuditId => Id;
    int? IAudited.AuditMemberId => MemberId;
}

public class Setting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public class AuditEntry
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public int? EntityId { get; set; }
    public int? MemberId { get; set; }
    public string? Details { get; set; }
}
