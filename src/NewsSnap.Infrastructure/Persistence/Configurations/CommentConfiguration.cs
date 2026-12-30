using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using NewsSnap.Domain.Entities;

namespace NewsSnap.Infrastructure.Persistence.Configurations;

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("Comments");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .ValueGeneratedNever();

        builder.Property(c => c.StoryId)
            .IsRequired();

        builder.Property(c => c.ReaderId)
            .IsRequired();

        builder.Property(c => c.Text)
            .HasMaxLength(Comment.MaxLength)
            .IsRequired();

        builder.Property(c => c.CreatedAt)
            .IsRequired();

        builder.Property(c => c.IsRemoved)
            .IsRequired();

        builder.HasIndex(c => new { c.StoryId, c.CreatedAt });

        builder.HasOne<Reader>()
            .WithMany()
            .HasForeignKey(c => c.ReaderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Story>()
            .WithMany()
            .HasForeignKey(c => c.StoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}