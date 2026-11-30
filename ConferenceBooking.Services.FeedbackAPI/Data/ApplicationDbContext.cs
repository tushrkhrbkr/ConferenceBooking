
using ConferenceBooking.Services.FeedbackAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<FeedbackApplication> FeedbackApplications =>
        Set<FeedbackApplication>();

    public DbSet<FeedbackModule> FeedbackModules =>
        Set<FeedbackModule>();

    public DbSet<FeedbackApplicationMonitorAllocation>
        FeedbackApplicationMonitorAllocations =>
        Set<FeedbackApplicationMonitorAllocation>();

    public DbSet<FeedbackSubmission> FeedbackSubmissions =>
        Set<FeedbackSubmission>();

    public DbSet<FeedbackDocument> FeedbackDocuments =>
        Set<FeedbackDocument>();

    public DbSet<FeedbackStatusHistory> FeedbackStatusHistories =>
        Set<FeedbackStatusHistory>();

    public DbSet<FeedbackAuditLog> FeedbackAuditLogs =>
        Set<FeedbackAuditLog>();

    public DbSet<UserProfile> UserProfiles =>
    Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<FeedbackApplication>(entity =>
        {
            entity.ToTable("Tbl_Feedback_Application");
            entity.HasKey(x => x.FeedbackApplicationId);

            entity.Property(x => x.FeedbackApplicationId)
                .UseIdentityColumn();

            entity.Property(x => x.ApplicationCode)
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.ApplicationName)
                .HasMaxLength(150).IsRequired();

            entity.Property(x => x.Description)
                .HasMaxLength(1000);

            entity.Property(x => x.CreatedByUserId).HasMaxLength(450);
            entity.Property(x => x.UpdatedByUserId).HasMaxLength(450);

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnType("datetime2(0)");

            entity.Property(x => x.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<FeedbackModule>(entity =>
        {
            entity.ToTable("Tbl_Feedback_Module");
            entity.HasKey(x => x.FeedbackModuleId);

            entity.Property(x => x.FeedbackModuleId)
                .UseIdentityColumn();

            entity.Property(x => x.ModuleCode)
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.ModuleName)
                .HasMaxLength(150).IsRequired();

            entity.Property(x => x.Description)
                .HasMaxLength(1000);

            entity.Property(x => x.CreatedByUserId).HasMaxLength(450);
            entity.Property(x => x.UpdatedByUserId).HasMaxLength(450);

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnType("datetime2(0)");

            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new
            {
                x.FeedbackApplicationId,
                x.ModuleCode
            }).IsUnique()
              .HasDatabaseName("UQ_Tbl_Feedback_Module_App_Code");

            entity.HasIndex(x => new
            {
                x.FeedbackApplicationId,
                x.IsActive
            }).HasDatabaseName("IX_Feedback_Module_App_Active");
        });

        modelBuilder.Entity<FeedbackApplicationMonitorAllocation>(entity =>
        {
            entity.ToTable("Tbl_Feedback_ApplicationMonitorAllocation");
            entity.HasKey(x => x.ApplicationMonitorAllocationId);

            entity.Property(x => x.ApplicationMonitorAllocationId)
                .UseIdentityColumn();

            entity.Property(x => x.SubAdminUserId)
                .HasMaxLength(450).IsRequired();

            entity.Property(x => x.CreatedByUserId).HasMaxLength(450);

            entity.Property(x => x.EffectiveFromUtc)
                .HasColumnType("datetime2(0)");

            entity.Property(x => x.EffectiveToUtc)
                .HasColumnType("datetime2(0)");

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new
            {
                x.FeedbackApplicationId,
                x.SubAdminUserId
            })
            .IsUnique()
            .HasFilter("[IsActive] = 1 AND [EffectiveToUtc] IS NULL")
            .HasDatabaseName("UX_Feedback_MonitorAllocation_Active");

            entity.HasIndex(x => new
            {
                x.SubAdminUserId,
                x.IsActive
            }).HasDatabaseName("IX_Feedback_MonitorAllocation_User");
        });

        modelBuilder.Entity<FeedbackSubmission>(entity =>
        {
            entity.ToTable("Tbl_Feedback_Submission");
            entity.HasKey(x => x.FeedbackSubmissionId);

            entity.Property(x => x.FeedbackSubmissionId)
                .UseIdentityColumn();

            entity.Property(x => x.FeedbackNumber)
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.Subject)
                .HasMaxLength(250).IsRequired();

            entity.Property(x => x.Description)
                .HasColumnType("nvarchar(max)").IsRequired();

            entity.Property(x => x.SubmittedByUserId)
                .HasMaxLength(450).IsRequired();

            entity.Property(x => x.CurrentStatus)
                .HasMaxLength(20)
                .HasDefaultValue("Open")
                .IsRequired();

            entity.Property(x => x.FeedbackCategory)
                .HasMaxLength(30);

            entity.Property(x => x.ResolvedByUserId)
                .HasMaxLength(450);

            entity.Property(x => x.SubmittedAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(x => x.ResolvedAtUtc)
                .HasColumnType("datetime2(0)");

            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => x.FeedbackNumber)
                .IsUnique()
                .HasDatabaseName("UQ_Tbl_Feedback_Submission_Number");

            entity.HasIndex(x => new
            {
                x.FeedbackApplicationId,
                x.CurrentStatus,
                x.SubmittedAtUtc
            }).HasDatabaseName("IX_Feedback_Submission_App_Status_Date");

            entity.HasIndex(x => new
            {
                x.FeedbackModuleId,
                x.CurrentStatus
            }).HasDatabaseName("IX_Feedback_Submission_Module_Status");

            entity.HasIndex(x => new
            {
                x.SubmittedByUserId,
                x.SubmittedAtUtc
            }).HasDatabaseName("IX_Feedback_Submission_Submitter_Date");
        });

        modelBuilder.Entity<FeedbackDocument>(entity =>
        {
            entity.ToTable("Tbl_Feedback_DocumentRepository");
            entity.HasKey(x => x.DocumentID);

            entity.Property(x => x.DocumentID)
                .HasDefaultValueSql("NEWID()");

            entity.Property(x => x.DocumentAutoID)
                .UseIdentityColumn(1000, 1);

            entity.Property(x => x.ReferenceTable)
                .HasMaxLength(128);

            entity.Property(x => x.ReferenceID)
                .HasColumnType("bigint");

            entity.Property(x => x.DocumentType)
                .HasMaxLength(100);

            entity.Property(x => x.UploadedBy)
                .HasMaxLength(450);

            entity.Property(x => x.UploadedOn)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(x => x.DocumentName)
                .HasMaxLength(260);

            entity.Property(x => x.DocumentData)
                .HasColumnType("varbinary(max)");

            entity.HasIndex(x => new
            {
                x.ReferenceTable,
                x.ReferenceID
            }).HasDatabaseName("IX_Feedback_DocumentRepository_Reference");
        });

        modelBuilder.Entity<FeedbackStatusHistory>(entity =>
        {
            entity.ToTable("Tbl_Feedback_StatusHistory");
            entity.HasKey(x => x.FeedbackStatusHistoryId);

            entity.Property(x => x.FeedbackStatusHistoryId)
                .UseIdentityColumn();

            entity.Property(x => x.PreviousStatus).HasMaxLength(20);
            entity.Property(x => x.NewStatus).HasMaxLength(20).IsRequired();
            entity.Property(x => x.ActionRemarks).HasMaxLength(1000);
            entity.Property(x => x.ActionByUserId).HasMaxLength(450).IsRequired();

            entity.Property(x => x.ActionAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasIndex(x => new
            {
                x.FeedbackSubmissionId,
                x.ActionAtUtc
            }).HasDatabaseName("IX_Feedback_StatusHistory_Submission_Date");
        });

        modelBuilder.Entity<FeedbackAuditLog>(entity =>
        {
            entity.ToTable("Tbl_Feedback_AuditLog");
            entity.HasKey(x => x.FeedbackAuditLogId);

            entity.Property(x => x.FeedbackAuditLogId)
                .UseIdentityColumn();

            entity.Property(x => x.EntityName)
                .HasMaxLength(150).IsRequired();

            entity.Property(x => x.EntityId)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.ActionType)
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.OldValuesJson)
                .HasColumnType("nvarchar(max)");

            entity.Property(x => x.NewValuesJson)
                .HasColumnType("nvarchar(max)");

            entity.Property(x => x.ActionByUserId)
                .HasMaxLength(450);

            entity.Property(x => x.ActionAtUtc)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasIndex(x => new
            {
                x.EntityName,
                x.EntityId,
                x.ActionAtUtc
            }).HasDatabaseName("IX_Feedback_AuditLog_Entity");

            entity.HasIndex(x => new
            {
                x.ActionByUserId,
                x.ActionAtUtc
            }).HasDatabaseName("IX_Feedback_AuditLog_User");
        });

        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.ToTable("Tbl_UserProfile");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.RowVersion)
                .IsRowVersion();
        });
    }
}
