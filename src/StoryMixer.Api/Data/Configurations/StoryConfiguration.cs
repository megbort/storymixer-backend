using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StoryMixer.Api.Entities;

namespace StoryMixer.Api.Data.Configurations;

public class StoryConfiguration : IEntityTypeConfiguration<Story>
{
    public void Configure(EntityTypeBuilder<Story> builder)
    {
        builder.HasOne(story => story.User)
            .WithMany(user => user.Stories)
            .HasForeignKey(story => story.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(story => story.TemplateId).HasMaxLength(50);
        builder.Property(story => story.Title).HasMaxLength(200);

        builder.Property(story => story.Answers)
            .HasColumnType("jsonb")
            .HasConversion(
                answers => JsonSerializer.Serialize(answers, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default) ?? new(),
                new ValueComparer<Dictionary<string, string>>(
                    (left, right) => left!.Count == right!.Count && !left.Except(right).Any(),
                    answers => answers.Aggregate(0, (hash, pair) => HashCode.Combine(hash, pair.Key, pair.Value)),
                    answers => new Dictionary<string, string>(answers)));

        builder.Property(story => story.CreatedAt).HasDefaultValueSql("now()");

        builder.HasIndex(story => new { story.UserId, story.CreatedAt }).IsDescending(false, true);
    }
}
