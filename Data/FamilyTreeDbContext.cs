using System;
using System.Collections.Generic;
using LafadaluFamilyTree.Models;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Data;

public partial class FamilyTreeDbContext : DbContext
{
    public FamilyTreeDbContext(DbContextOptions<FamilyTreeDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<FamilyMember> FamilyMembers { get; set; }

    public virtual DbSet<FamilyTree> FamilyTrees { get; set; }

    public virtual DbSet<Invitation> Invitations { get; set; }

    public virtual DbSet<Marriage> Marriages { get; set; }

    public virtual DbSet<ParentChild> ParentChildren { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<UserFamilyTree> UserFamilyTrees { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("gender", new[] { "male", "female", "unspecified" })
            .HasPostgresEnum("invitation_status", new[] { "pending", "accepted", "revoked", "expired" })
            .HasPostgresEnum("member_visibility", new[] { "all_members", "admins_editors", "member_only" })
            .HasPostgresEnum("parent_child_type", new[] { "biological", "adoptive" })
            .HasPostgresEnum("tree_role", new[] { "viewer", "editor", "admin" });

        modelBuilder.Entity<FamilyMember>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("family_member_pkey");

            entity.ToTable("family_member");

            entity.HasIndex(e => new { e.FamilyTreeId, e.Id }, "family_member_tree_id_id_unique").IsUnique();

            entity.HasIndex(e => e.FamilyTreeId, "family_member_tree_idx");

            entity.HasIndex(e => e.UserId, "family_member_user_idx");

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.ArchivedAt).HasColumnName("archived_at");
            entity.Property(e => e.Biography).HasColumnName("biography");
            entity.Property(e => e.BirthDate).HasColumnName("birth_date");
            entity.Property(e => e.BirthVisibility)
                .HasColumnName("birth_visibility")
                .HasColumnType("member_visibility");
            entity.Property(e => e.DeathDate).HasColumnName("death_date");
            entity.Property(e => e.DeathVisibility)
                .HasColumnName("death_visibility")
                .HasColumnType("member_visibility");
            entity.Property(e => e.FamilyTreeId).HasColumnName("family_tree_id");
            entity.Property(e => e.FirstName).HasColumnName("first_name");
            entity.Property(e => e.Gender)
                .HasColumnName("gender")
                .HasColumnType("gender");
            entity.Property(e => e.IsArchived).HasColumnName("is_archived");
            entity.Property(e => e.LastName).HasColumnName("last_name");
            entity.Property(e => e.PhotoUrl).HasColumnName("photo_url");
            entity.Property(e => e.PhotoVisibility)
                .HasColumnName("photo_visibility")
                .HasColumnType("member_visibility");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.BiographyVisibility)
                .HasColumnName("biography_visibility")
                .HasColumnType("member_visibility");

            entity.HasOne(d => d.FamilyTree).WithMany(p => p.FamilyMembers)
                .HasForeignKey(d => d.FamilyTreeId)
                .HasConstraintName("family_member_family_tree_id_fkey");

            entity.HasOne(d => d.User).WithMany(p => p.FamilyMembers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("family_member_user_id_fkey");
        });

        modelBuilder.Entity<FamilyTree>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("family_tree_pkey");

            entity.ToTable("family_tree");

            entity.Ignore(e => e.Users);

            entity.HasIndex(e => e.CreatedBy, "family_tree_created_by_idx");

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Name).HasColumnName("name");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.FamilyTrees)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("family_tree_created_by_fkey");
        });

        modelBuilder.Entity<Invitation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("invitations_pkey");

            entity.ToTable("invitations");

            entity.HasIndex(e => e.Email, "invitations_email_idx");

            entity.HasIndex(e => e.TokenHash, "invitations_token_hash_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.ExpiresAt)
                .HasDefaultValueSql("(CURRENT_TIMESTAMP + '14 days'::interval)")
                .HasColumnName("expires_at");
            entity.Property(e => e.MaxUses).HasColumnName("max_uses");
            entity.Property(e => e.TokenHash).HasColumnName("token_hash");
            entity.Property(e => e.TreeId).HasColumnName("tree_id");
            entity.Property(e => e.UseCount).HasColumnName("use_count");
            entity.Property(e => e.Role)
                .HasColumnName("role")
                .HasColumnType("tree_role");
            entity.Property(e => e.Status)
                .HasColumnName("status")
                .HasColumnType("invitation_status");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Invitations)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("invitations_created_by_fkey");

            entity.HasOne(d => d.Tree).WithMany(p => p.Invitations)
                .HasForeignKey(d => d.TreeId)
                .HasConstraintName("invitations_tree_id_fkey");
        });

        modelBuilder.Entity<Marriage>(entity =>
        {
            entity.HasKey(e => new { e.Spouse1Id, e.Spouse2Id }).HasName("marriages_pk");

            entity.ToTable("marriages");

            entity.HasIndex(e => e.Spouse2Id, "marriages_spouse2_idx");

            entity.Property(e => e.Spouse1Id).HasColumnName("spouse1_id");
            entity.Property(e => e.Spouse2Id).HasColumnName("spouse2_id");
            entity.Property(e => e.DateDivorced).HasColumnName("date_divorced");
            entity.Property(e => e.DateMarried).HasColumnName("date_married");
            entity.Property(e => e.FamilyTreeId).HasColumnName("family_tree_id");

            entity.HasOne(d => d.Spouse1).WithMany(p => p.MarriageSpouse1s)
                .HasPrincipalKey(p => new { p.FamilyTreeId, p.Id })
                .HasForeignKey(d => new { d.FamilyTreeId, d.Spouse1Id })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("marriages_spouse1_tree_fk");

            entity.HasOne(d => d.Spouse2).WithMany(p => p.MarriageSpouse2s)
                .HasPrincipalKey(p => new { p.FamilyTreeId, p.Id })
                .HasForeignKey(d => new { d.FamilyTreeId, d.Spouse2Id })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("marriages_spouse2_tree_fk");
        });

        modelBuilder.Entity<ParentChild>(entity =>
        {
            entity.HasKey(e => new { e.ParentId, e.ChildId }).HasName("parent_child_pkey");

            entity.ToTable("parent_child");

            entity.HasIndex(e => e.ChildId, "parent_child_child_idx");

            entity.HasIndex(e => new { e.ParentId, e.ChildId }, "uq_parent_child").IsUnique();

            entity.Property(e => e.ParentId).HasColumnName("parent_id");
            entity.Property(e => e.ChildId).HasColumnName("child_id");
            entity.Property(e => e.FamilyTreeId).HasColumnName("family_tree_id");
            entity.Property(e => e.Type)
                .HasColumnName("type")
                .HasColumnType("parent_child_type");

            entity.HasOne(d => d.Child).WithMany(p => p.Parents)
                .HasPrincipalKey(p => new { p.FamilyTreeId, p.Id })
                .HasForeignKey(d => new { d.FamilyTreeId, d.ChildId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("parent_child_child_tree_fk");

            entity.HasOne(d => d.Parent).WithMany(p => p.Children)
                .HasPrincipalKey(p => new { p.FamilyTreeId, p.Id })
                .HasForeignKey(d => new { d.FamilyTreeId, d.ParentId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("parent_child_parent_tree_fk");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.EmailVerifiedAt).HasColumnName("email_verified_at");
            entity.Property(e => e.FirstName).HasColumnName("first_name");
            entity.Property(e => e.LastName).HasColumnName("last_name");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");

            entity.Ignore(e => e.Trees);
        });

        modelBuilder.Entity<UserFamilyTree>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.TreeId }).HasName("user_family_tree_pkey");

            entity.ToTable("user_family_tree");
            
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TreeId).HasColumnName("tree_id");
            entity.Property(e => e.Role)
                .HasColumnName("role")
                .HasColumnType("tree_role");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("user_family_tree_user_id_fkey");

            entity.HasOne(d => d.Tree).WithMany()
                .HasForeignKey(d => d.TreeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("user_family_tree_tree_id_fkey");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
