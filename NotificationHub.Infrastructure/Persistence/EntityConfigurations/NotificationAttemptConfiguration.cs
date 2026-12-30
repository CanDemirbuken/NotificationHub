using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationHub.Core.Entities;

namespace NotificationHub.Infrastructure.Persistence.EntityConfigurations
{
    public sealed class NotificationAttemptConfiguration : IEntityTypeConfiguration<NotificationAttempt>
    {
        public void Configure(EntityTypeBuilder<NotificationAttempt> builder)
        {
            builder.ToTable("NotificationAttempts");

            builder.HasKey(n => n.Id)
                .IsClustered();

            builder.Property(n => n.Id)
                .HasColumnType("bigint")
                .UseIdentityColumn(1, 1);

            builder.Property(n => n.NotificationId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();

            builder.Property(n => n.RetryCount)
                .HasColumnType("int")
                .IsRequired();

            builder.Property(n => n.IsSuccessful)
                .HasColumnType("bit")
                .IsRequired(false);

            builder.Property(n => n.ErrorMessage)
                .HasColumnType("nvarchar(max)")
                .IsRequired(false);

            builder.Property(n => n.StartedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            builder.Property(n => n.CompletedAt)
                .HasColumnType("datetime2")
                .IsRequired(false);

            builder.Property(n => n.CompletedBy)
                .HasMaxLength(100)
                .HasColumnType("nvarchar(100)")
                .IsRequired(false);

            builder.HasOne(n => n.Notification)
                .WithMany(n => n.Attempts)
                .HasForeignKey(n => n.NotificationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(na => new
            {
                na.NotificationId,
                na.RetryCycle,
                na.RetryCount
            })
            .IsUnique();

            builder.Property(na => na.RetryCycle)
                .HasColumnType("int")
                .IsRequired()
                .HasDefaultValue(0);
        }
    }
}