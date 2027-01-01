namespace Sentinel.Listeners.Caretaker;

using System.Globalization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StatusFeed(DateTimeOffset GeneratedAt, FeedHealth Health, IReadOnlyList<FeedCheck> Checks)
{
    internal static StatusFeed Of(IReadOnlyList<CaretakerEvent> events, bool workerSilent, TextOptions text, DateTimeOffset now)
    {
        FeedCheck[] checks =
        [
            new(text.WorkerCheck, workerSilent ? FeedHealth.Unhealthy : FeedHealth.Healthy, workerSilent ? text.WorkerSilent : null, now),
            .. events.Select(item => EventCheck(item, text, now)).OfType<FeedCheck>(),
        ];
        return new StatusFeed(now, checks.Max(check => check.Health), checks);
    }

    private static FeedCheck? EventCheck(CaretakerEvent item, TextOptions text, DateTimeOffset now)
    {
        var name = string.Format(CultureInfo.InvariantCulture, text.EventCheck, item.Id, item.Source);
        return item.State switch
        {
            EventState.Failed => new FeedCheck(name, FeedHealth.Degraded, item.Failure, now),
            EventState.Pending when item.Failure is not null => new FeedCheck(name, FeedHealth.Degraded, item.Failure, now),
            EventState.Waiting => new FeedCheck(name, FeedHealth.Healthy, string.Format(CultureInfo.InvariantCulture, text.Waiting, item.QuestionId), now),
            _ => null,
        };
    }
}
