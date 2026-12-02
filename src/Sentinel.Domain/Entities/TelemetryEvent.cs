using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class TelemetryEvent : BaseEntity, ITenantScoped
{
    private TelemetryEvent()
    {
    }

    private TelemetryEvent(
        Guid tenantId,
        Guid deviceId,
        string clientEventId,
        TelemetryEventType eventType,
        string payloadJson,
        DateTimeOffset recordedAtUtc,
        DateTimeOffset ingestedAtUtc)
        : base(Guid.CreateVersion7(), ingestedAtUtc)
    {
        TenantId = tenantId;
        DeviceId = deviceId;
        ClientEventId = clientEventId;
        EventType = eventType;
        PayloadJson = payloadJson;
        RecordedAtUtc = recordedAtUtc;
        IngestedAtUtc = ingestedAtUtc;
    }

    public Guid TenantId { get; private set; }

    public Guid DeviceId { get; private set; }

    public string ClientEventId { get; private set; } = string.Empty;

    public TelemetryEventType EventType { get; private set; }

    public string PayloadJson { get; private set; } = "{}";

    public DateTimeOffset RecordedAtUtc { get; private set; }

    public DateTimeOffset IngestedAtUtc { get; private set; }

    public static Result<TelemetryEvent> Create(
        Guid tenantId,
        Guid deviceId,
        string clientEventId,
        TelemetryEventType eventType,
        string payloadJson,
        DateTimeOffset recordedAtUtc,
        DateTimeOffset ingestedAtUtc)
    {
        if (tenantId == Guid.Empty || deviceId == Guid.Empty)
        {
            return Result.Failure<TelemetryEvent>(
                Error.Validation("telemetry.identifiers_required", "TenantId and DeviceId must be non-empty."));
        }

        if (string.IsNullOrWhiteSpace(clientEventId))
        {
            return Result.Failure<TelemetryEvent>(
                Error.Validation("telemetry.client_event_id_required", "ClientEventId is required for idempotent ingestion."));
        }

        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return Result.Failure<TelemetryEvent>(
                Error.Validation("telemetry.payload_required", "Telemetry JSON payload cannot be empty."));
        }

        TelemetryEvent telemetryEvent = new(
            tenantId: tenantId,
            deviceId: deviceId,
            clientEventId: clientEventId.Trim(),
            eventType: eventType,
            payloadJson: payloadJson,
            recordedAtUtc: recordedAtUtc,
            ingestedAtUtc: ingestedAtUtc);

        return Result.Success(telemetryEvent);
    }
}
