using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Sentium.Core.Common;
using Sentium.Infrastructure.Security;
using Sentium.Praxis.Entities;
using Sentium.Praxis.Features.CodeExecution;
using Sentium.Praxis.Features.Conversations;
using Sentium.Praxis.Features.Memories;

namespace Sentium.Praxis.Data;

internal sealed class PraxisDbContext : DbContext
{
    public const string Schema = "praxis";

    private Guid ScopeUserId { get; }
    private bool BypassUserScope { get; }
    private bool SystemScope { get; }

    public PraxisDbContext(DbContextOptions<PraxisDbContext> options, ICurrentUser currentUser) : base(options)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        ScopeUserId = currentUser.UserId ?? Guid.Empty;
        BypassUserScope = currentUser.IsSovereign || currentUser.IsSystem;
        SystemScope = currentUser.IsSystem;
    }

    public DbSet<Agent> Agents { get; set; }
    public DbSet<AgentToolOverride> AgentToolOverrides { get; set; }
    public DbSet<Conversation> Conversations { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Workflow> Workflows { get; set; }
    public DbSet<WorkflowAgent> WorkflowAgents { get; set; }
    public DbSet<WorkflowRun> WorkflowRuns { get; set; }
    public DbSet<ProjectFile> ProjectFiles { get; set; }
    public DbSet<Workspace> Workspaces { get; set; }
    public DbSet<AgentLearning> AgentLearnings { get; set; }
    public DbSet<AgentSkill> AgentSkills { get; set; }

    /// <summary>
    /// Sandbox run history. The Sandbox service is stateless, so Praxis records every run it dispatches. Each run
    /// belongs to the user it acted for; runs without one (system work, or recorded before ownership existed) are Sovereign-only.
    /// </summary>
    public DbSet<ExecutionLogEntry> ExecutionLogs { get; set; }

    public DbSet<PendingApprovalRecord> PendingApprovals { get; set; }
    public DbSet<UserMemory> UserMemories { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);

        builder.Entity<Agent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255);
            entity.Property(e => e.Description)
                .HasMaxLength(1000);
            entity.Property(e => e.Model)
                .HasMaxLength(255)
                .HasDefaultValue(string.Empty);
            entity.HasIndex(e => new { e.UserId, e.Name })
                .IsUnique();
            entity.HasQueryFilter(e => BypassUserScope || e.UserId == ScopeUserId);
        });

        builder.Entity<AgentToolOverride>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AgentName)
                .IsRequired()
                .HasMaxLength(255);
            entity.HasIndex(e => new { e.UserId, e.AgentName })
                .IsUnique();
            entity.HasQueryFilter(e => BypassUserScope || e.UserId == ScopeUserId);
        });

        builder.Entity<Conversation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(255);
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasIndex(e => new { e.UserId, e.IsArchived, e.LastActivityAt });
            entity.Property(e => e.HistorySummary).HasMaxLength(HistorySummaryGenerator.MaxSummaryLength);
            entity.Property(e => e.Model)
                .IsRequired()
                .HasMaxLength(255);
            entity.Property(e => e.AgentName)
                .HasMaxLength(255);
            entity.HasOne(e => e.Workspace)
                .WithMany()
                .HasForeignKey(e => e.WorkspaceId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
            entity.HasMany(c => c.Messages)
                .WithOne(m => m.Conversation)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            // A conversation is private even from a Sovereign, like a memory: only its owner and system work see it.
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId);
        });

        builder.Entity<Message>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Role)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(e => e.Content)
                .IsRequired();
            entity.Property(e => e.Steps)
                .HasColumnType("jsonb");
            entity.Property(e => e.Attachments)
                .HasColumnType("jsonb");
            entity.HasOne(e => e.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e => SystemScope || e.Conversation.UserId == ScopeUserId);
        });

        builder.Entity<Workflow>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255);
            entity.Property(e => e.Description)
                .HasMaxLength(4000);
            entity.HasIndex(e => new { e.UserId, e.Name })
                .IsUnique();
            entity.HasQueryFilter(e => BypassUserScope || e.UserId == ScopeUserId);
        });

        builder.Entity<WorkflowAgent>(entity =>
        {
            entity.HasKey(e => new { e.WorkflowId, e.AgentId });
            entity.Property(e => e.Order).IsRequired();
            entity.HasOne(e => e.Workflow)
                .WithMany(w => w.WorkflowAgents)
                .HasForeignKey(e => e.WorkflowId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Agent)
                .WithMany()
                .HasForeignKey(e => e.AgentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e => BypassUserScope || e.Workflow.UserId == ScopeUserId);
        });

        builder.Entity<WorkflowRun>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TriggerType).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Title).HasMaxLength(ConversationTitles.MaxLength);
            entity.Property(e => e.TriggerPayload).IsRequired();
            entity.Property(e => e.Explanation).IsRequired();
            entity.Property(e => e.Risk).IsRequired();
            entity.Property(e => e.Recommendation).IsRequired();
            entity.OwnsMany(e => e.Logs, b => b.ToJson("LogJson"));
            entity.HasIndex(e => e.StartedAt);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.WorkflowId);
            entity.HasOne(e => e.Workflow)
                .WithMany()
                .HasForeignKey(e => e.WorkflowId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
            // A run holds its user's prompt and results, so it is private even from a Sovereign. Ownerless runs (system
            // schedules) belong to nobody and stay visible to Sovereigns.
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId || (BypassUserScope && e.UserId == null));
        });

        builder.Entity<ProjectFile>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(512);
            entity.Property(e => e.BlobName).IsRequired();
            entity.Property(e => e.Extension).IsRequired().HasMaxLength(32);
            entity.Property(e => e.SizeBytes).IsRequired();
            entity.Property(e => e.ProcessingStatus).IsRequired();
            entity.Property(e => e.ProcessingError).HasMaxLength(1000);
            entity.HasIndex(e => e.WorkspaceId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.UserId);
            entity.HasOne(e => e.Workspace)
                .WithMany(w => w.Files)
                .HasForeignKey(e => e.WorkspaceId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
            // Uploaded documents (chat attachments included) are private even from a Sovereign.
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId);
        });

        builder.Entity<Workspace>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasIndex(e => new { e.UserId, e.Name }).IsUnique();
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId);
        });

        builder.Entity<AgentLearning>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AgentName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Content).IsRequired();
            entity.Property(e => e.Tags).HasMaxLength(1000);
            entity.HasIndex(e => e.AgentName);
            entity.HasIndex(e => e.CapturedAt);
            entity.HasIndex(e => e.IsIngested);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.IsGlobal);
            // A private learning can carry personal details from its conversation, so it is private even from a Sovereign.
            // Ownerless private learnings (system runs) stay visible to Sovereigns.
            entity.HasQueryFilter(e => SystemScope || e.IsGlobal || e.UserId == ScopeUserId || (BypassUserScope && e.UserId == null));
        });

        builder.Entity<UserMemory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Content).IsRequired().HasMaxLength(UserMemoryService.MaxContentLength);
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });

            // No Sovereign bypass: memories are private. The service filters on the user explicitly as well.
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId);
        });

        builder.Entity<AgentSkill>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(1024);
            entity.Property(e => e.Instructions).IsRequired();
            entity.Property(e => e.SkillType).IsRequired();
            entity.Property(e => e.FileName).HasMaxLength(512);
            entity.HasIndex(e => new { e.UserId, e.Name }).IsUnique();
            entity.HasIndex(e => e.CreatedAt);
            entity.HasQueryFilter(e => BypassUserScope || e.UserId == ScopeUserId);
        });

        builder.Entity<PendingApprovalRecord>(entity =>
        {
            entity.ToTable("PendingApprovals");
            entity.HasKey(e => e.RequestId);
            entity.Property(e => e.RequestId).HasMaxLength(200);
            // text, not jsonb: jsonb reorders keys, and the serializer needs its "$type" discriminators first.
            entity.Property(e => e.Payload).IsRequired();
            entity.HasIndex(e => e.UserId);
        });

        builder.Entity<ExecutionLogEntry>(entity =>
        {
            entity.ToTable("ExecutionLogs");
            entity.HasKey(e => e.JobId);

            entity.Property(e => e.AgentId)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(e => e.CorrelationId)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(e => e.Language)
                .HasConversion<string>()
                .HasMaxLength(50);

            entity.Property(e => e.Code).IsRequired();
            entity.Property(e => e.Output).IsRequired();
            entity.Property(e => e.Error).IsRequired();

            entity.HasIndex(e => e.ExecutedAt);
            entity.HasIndex(e => new { e.UserId, e.ExecutedAt });
            // Sandbox code and output often contain the user's data, so a run is private even from a Sovereign. Runs without
            // an owner stay visible to Sovereigns.
            entity.HasQueryFilter(e => SystemScope || e.UserId == ScopeUserId || (BypassUserScope && e.UserId == null));

            entity.OwnsMany(e => e.FileContext, owned =>
            {
                owned.ToJson();
            });

            entity.OwnsMany(e => e.Artifacts, owned =>
            {
                owned.ToJson();
                owned.Property(a => a.BlobUri)
                    .HasConversion(
                        v => v.AbsoluteUri,
                        v => new Uri(v));
            });
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampUserOwnership();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampUserOwnership();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampUserOwnership()
    {
        if (ScopeUserId == Guid.Empty)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<IUserOwned>())
        {
            if (entry.State == EntityState.Added && entry.Entity.UserId == Guid.Empty)
            {
                entry.Entity.UserId = ScopeUserId;
            }
        }

        foreach (var entry in ChangeTracker.Entries<AgentLearning>())
        {
            if (entry.State == EntityState.Added && entry.Entity.UserId is null && !BypassUserScope)
            {
                entry.Entity.UserId = ScopeUserId;
            }
        }
    }
}
