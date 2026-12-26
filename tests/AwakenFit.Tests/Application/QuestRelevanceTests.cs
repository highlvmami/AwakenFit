using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Tests.Application;

public class QuestRelevanceTests
{
    private static readonly DateOnly Day = new(2026, 12, 5);

    private static Content<QuestSpec> Quest(string key, MetricFilter filter, bool alwaysOffered = false) =>
        new(Guid.NewGuid(), key, new QuestSpec { Name = new(key), Description = new(key), Filter = filter, AlwaysOffered = alwaysOffered }, 0);

    [Fact]
    public void Exercise_quest_needs_recent_training_unless_always_offered()
    {
        var specs = new[]
        {
            Quest("generic", new()),
            Quest("pull-ups", new() { ExerciseId = Guid.NewGuid() }),
            Quest("push-ups", new() { ExerciseId = Guid.NewGuid() }, alwaysOffered: true),
        };

        var keys = MotivationEngine.Relevant(specs, [], Day).Select(s => s.Key).ToList();

        Assert.Equal(["generic", "push-ups"], keys);
    }
}
