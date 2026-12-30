using System.Text.RegularExpressions;
using Ledenportaal.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Data;

public partial class AppDb(DbContextOptions<AppDb> options, CurrentUser currentUser) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Sport> Sports => Set<Sport>();
    public DbSet<TestType> TestTypes => Set<TestType>();
    public DbSet<FtpProtocol> FtpProtocols => Set<FtpProtocol>();
    public DbSet<TrajectoryStage> TrajectoryStages => Set<TrajectoryStage>();
    public DbSet<TrajectoryDecision> TrajectoryDecisions => Set<TrajectoryDecision>();
    public DbSet<GuardianRelation> GuardianRelations => Set<GuardianRelation>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<MemberGuardian> MemberGuardians => Set<MemberGuardian>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupCoach> GroupCoaches => Set<GroupCoach>();
    public DbSet<GroupMembership> GroupMemberships => Set<GroupMembership>();
    public DbSet<Test> Tests => Set<Test>();
    public DbSet<Competition> Competitions => Set<Competition>();
    public DbSet<CompetitionResult> CompetitionResults => Set<CompetitionResult>();
    public DbSet<TrajectoryStep> TrajectorySteps => Set<TrajectoryStep>();
    public DbSet<Feedback> Feedback => Set<Feedback>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Role>().ToTable("roles").HasKey(r => r.Code);
        model.Entity<Sport>().ToTable("sports").HasKey(s => s.Code);
        model.Entity<TestType>().ToTable("test_types").HasKey(t => t.Code);
        model.Entity<FtpProtocol>().ToTable("ftp_protocols").HasKey(p => p.Code);
        model.Entity<TrajectoryStage>().ToTable("trajectory_stages").HasKey(s => s.Code);
        model.Entity<TrajectoryDecision>().ToTable("trajectory_decisions").HasKey(d => d.Code);
        model.Entity<GuardianRelation>().ToTable("guardian_relations").HasKey(r => r.Code);
        model.Entity<Setting>().ToTable("settings").HasKey(s => s.Key);

        model.Entity<User>(user =>
        {
            user.ToTable("users");
            user.HasMany(u => u.Roles).WithOne().HasForeignKey(r => r.UserId);
            user.HasMany(u => u.RecoveryCodes).WithOne().HasForeignKey(c => c.UserId);
        });
        model.Entity<UserRole>(role =>
        {
            role.ToTable("user_roles").HasKey(r => new { r.UserId, r.RoleCode });
            role.HasOne(r => r.Role).WithMany().HasForeignKey(r => r.RoleCode);
        });
        model.Entity<UserRecoveryCode>().ToTable("user_recovery_codes").HasKey(c => new { c.UserId, c.CodeHash });

        model.Entity<Member>().ToTable("members");
        model.Entity<Guardian>().ToTable("guardians");
        model.Entity<MemberGuardian>().ToTable("member_guardians").HasKey(g => new { g.MemberId, g.GuardianId });

        model.Entity<Season>().ToTable("seasons");
        model.Entity<Group>().ToTable("groups");
        model.Entity<GroupCoach>().ToTable("group_coaches").HasKey(c => new { c.GroupId, c.SeasonId, c.UserId });
        model.Entity<GroupMembership>().ToTable("group_memberships");

        model.Entity<Test>(test =>
        {
            test.ToTable("tests");
            test.HasOne(t => t.Coach).WithMany().HasForeignKey(t => t.CoachId);
            test.HasMany(t => t.Steps).WithOne().HasForeignKey(s => s.TestId);
        });
        model.Entity<LactateStepRow>(step =>
        {
            step.ToTable("lactate_steps").HasKey(s => new { s.TestId, s.StepNo });
            step.Property(s => s.StepNo).ValueGeneratedNever();
        });

        model.Entity<Competition>().ToTable("competitions");
        model.Entity<CompetitionResult>().ToTable("competition_results");
        model.Entity<TrajectoryStep>().ToTable("trajectory_steps").HasOne(s => s.DecidedByUser).WithMany().HasForeignKey(s => s.DecidedBy);
        model.Entity<Feedback>().ToTable("feedback").HasOne(f => f.Author).WithMany().HasForeignKey(f => f.AuthorId);
        model.Entity<Report>().ToTable("reports").HasOne(r => r.CreatedByUser).WithMany().HasForeignKey(r => r.CreatedBy);
        model.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("audit_log");
            entry.Property(e => e.Details).HasColumnType("jsonb");
            entry.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
        });

        foreach (var entity in model.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase(property.Name));
                // The database fills these in itself.
                if (property.Name is nameof(Member.CreatedAt) or nameof(AuditEntry.OccurredAt))
                    property.SetDefaultValueSql("now()");
            }
        }
    }

    /// <summary>"PaceSPerKm" becomes "pace_s_per_km" and "T1S" becomes "t1_s".</summary>
    internal static string SnakeCase(string name) => WordStart().Replace(name, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordStart();
}
