using Prometheus;

namespace Sellevate.Analytics.Infrastructure.Metrics;

/// <summary>Stable, bounded Prometheus labels are shared with the existing dashboards. Never export tenant IDs.</summary>
public static class AppMetrics
{
    public static Gauge UsersOnline { get; } = Prometheus.Metrics.CreateGauge(
        "app_users_online",
        "Number of distinct users active within the presence window.");

    public static Counter AuthenticatedRequests { get; } = Prometheus.Metrics.CreateCounter(
        "app_authenticated_requests_total",
        "Total authenticated backend requests (excludes infra paths like /metrics).");

    public static Counter PageViews { get; } = Prometheus.Metrics.CreateCounter(
        "app_page_views_total",
        "Total frontend page views.",
        new CounterConfiguration { LabelNames = ["page"] });

    public static Counter Events { get; } = Prometheus.Metrics.CreateCounter(
        "app_events_total",
        "Total frontend UI events (clicks/actions).",
        new CounterConfiguration { LabelNames = ["event", "page"] });

    public static Counter Registrations { get; } = Prometheus.Metrics.CreateCounter(
        "app_registrations_total",
        "Total completed registrations (email verified).");

    public static Counter ExercisesCompleted { get; } = Prometheus.Metrics.CreateCounter(
        "app_exercises_completed_total",
        "Total exercises completed across all users.");

    public static Counter ExperiencePointsGranted { get; } = Prometheus.Metrics.CreateCounter(
        "app_experience_points_granted_total",
        "Total experience points granted across all users.");

    /// <summary>One issue per recipient. Team reports are calculated from progress records in Learning.</summary>
    public static Counter AssignmentsIssued { get; } = Prometheus.Metrics.CreateCounter(
        "app_assignments_issued_total",
        "Total assignment issues across all organizations (one per recipient).");

    /// <summary>Transitions labelled with one of the four supported target states.</summary>
    public static Counter AssignmentProgressTransitions { get; } = Prometheus.Metrics.CreateCounter(
        "app_assignment_progress_total",
        "Assignment progress state transitions across all organizations.",
        new CounterConfiguration { LabelNames = ["state"] });
}
