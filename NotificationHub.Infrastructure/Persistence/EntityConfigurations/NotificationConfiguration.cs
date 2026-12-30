using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationHub.Core.Entities;
using NotificationHub.Core.Enums;

namespace NotificationHub.Infrastructure.Persistence.EntityConfigurations
{
    public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
    {
        public void Configure(EntityTypeBuilder<Notification> builder)
        {
            builder.ToTable("Notifications");

            builder.HasKey(n => n.Id)
                .IsClustered();

            builder.Property(n => n.Id)
                .HasColumnType("uniqueidentifier")
                .ValueGeneratedNever();

            builder.Property(n => n.Type)
                .HasColumnType("tinyint")
                .IsRequired();

            builder.Property(n => n.Recipient)
                .HasMaxLength(500)
                .HasColumnType("nvarchar(500)")
                .IsRequired();

            builder.Property(n => n.Subject)
                .HasMaxLength(255)
                .HasColumnType("nvarchar(255)")
                .IsRequired(false);

            builder.Property(n => n.Content)
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(n => n.Status)
                .HasColumnType("tinyint")
                .HasDefaultValue(NotificationStatus.Pending)
                .IsRequired();

            builder.Property(n => n.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            builder.HasIndex(n => new
            {
                n.Status,
                n.CreatedAt
            })
                .IsClustered(false);

            builder.Property(n => n.CreatedBy)
                .HasMaxLength(100)
                .HasColumnType("nvarchar(100)")
                .IsRequired();

            builder.Property(n => n.CurrentRetryCycle)
                .HasColumnType("int")
                .IsRequired()
                .HasDefaultValue(0);
        }
    }
}
