using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Testinium.DevicePark.Internal;

namespace Testinium.DevicePark.Models;

public enum ReservationStatus
{
    SCHEDULED,
    COMPLETED,
    CANCELLED,
    UNKNOWN
}

public enum ReservationUsage
{
    NOT_USED,
    USED,
    UNKNOWN
}

public enum ReservationFilter
{
    SERIAL,
    RESERVATION_CODE,
    STATUS,
    USAGE,
    STARTS_AT,
    ENDS_AT
}

public sealed class ReservationFilterRequest : FilterRequest
{
    public ReservationFilter Key { get; set; }

    internal override string KeyName => Key.ToString();

    public static ReservationFilterRequest Of(ReservationFilter key, object? value, SearchOperation operation) =>
        new ReservationFilterRequest { Key = key, Value = value, Operation = operation };
}

[DataContract]
public sealed class Reservation
{
    [DataMember(Name = "reservationCode")]
    public string? ReservationCode { get; private set; }

    [DataMember(Name = "deviceSerial")]
    public string? DeviceSerial { get; private set; }

    [DataMember(Name = "clientId")]
    public string? ClientId { get; private set; }

    [DataMember(Name = "devicePoolId")]
    public string? DevicePoolId { get; private set; }

    [DataMember(Name = "startsAt")]
    public string? StartsAt { get; private set; }

    [DataMember(Name = "endsAt")]
    public string? EndsAt { get; private set; }

    [DataMember(Name = "status")]
    private string? StatusValue { get; set; }

    [DataMember(Name = "usage")]
    private string? UsageValue { get; set; }

    [DataMember(Name = "deviceReserved")]
    public bool? DeviceReserved { get; private set; }

    [DataMember(Name = "createdAt")]
    public string? CreatedAt { get; private set; }

    [DataMember(Name = "updatedAt")]
    public string? UpdatedAt { get; private set; }

    public ReservationStatus? Status => Parse<ReservationStatus>(StatusValue, ReservationStatus.UNKNOWN);

    public ReservationUsage? Usage => Parse<ReservationUsage>(UsageValue, ReservationUsage.UNKNOWN);

    private static TEnum? Parse<TEnum>(string? value, TEnum unknown)
        where TEnum : struct
    {
        if (value is null)
        {
            return null;
        }

        return Enum.TryParse(value, ignoreCase: true, out TEnum parsed) && Enum.IsDefined(typeof(TEnum), parsed)
            ? parsed
            : unknown;
    }
}

[DataContract]
public sealed class DeviceReservationRequest
{
    [DataMember(Name = "deviceSerial", EmitDefaultValue = false, Order = 0)]
    private string? DeviceSerialValue { get; set; }

    [DataMember(Name = "devicePoolId", EmitDefaultValue = false, Order = 1)]
    private string? DevicePoolIdValue { get; set; }

    [DataMember(Name = "startsAt", EmitDefaultValue = false, Order = 2)]
    private string? StartsAtValue { get; set; }

    [DataMember(Name = "endsAt", EmitDefaultValue = false, Order = 3)]
    private string? EndsAtValue { get; set; }

    public string? DeviceSerial => DeviceSerialValue;

    public string? DevicePoolId => DevicePoolIdValue;

    public DateTimeOffset? StartsAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public sealed class Builder
    {
        private string? _deviceSerial;
        private string? _devicePoolId;
        private DateTimeOffset? _startsAt;
        private DateTimeOffset? _endsAt;

        public Builder DeviceSerial(string deviceSerial)
        {
            _deviceSerial = deviceSerial;
            return this;
        }

        public Builder DevicePoolId(string devicePoolId)
        {
            _devicePoolId = devicePoolId;
            return this;
        }

        public Builder StartsAt(DateTimeOffset startsAt)
        {
            _startsAt = startsAt;
            return this;
        }

        public Builder EndsAt(DateTimeOffset endsAt)
        {
            _endsAt = endsAt;
            return this;
        }

        public DeviceReservationRequest Build() => new DeviceReservationRequest
        {
            DeviceSerialValue = _deviceSerial,
            DevicePoolIdValue = _devicePoolId,
            StartsAt = _startsAt,
            EndsAt = _endsAt,
            StartsAtValue = _startsAt is { } startsAt ? Timestamps.Iso8601(startsAt) : null,
            EndsAtValue = _endsAt is { } endsAt ? Timestamps.Iso8601(endsAt) : null
        };
    }
}

public sealed class ReservationSearchRequest
{
    private readonly List<ReservationFilterRequest> _filters = new List<ReservationFilterRequest>();

    public IReadOnlyList<ReservationFilterRequest> Filters => _filters;

    public Sorting Sorting { get; private set; } = new Sorting();

    public sealed class Builder
    {
        private readonly ReservationSearchRequest _request = new ReservationSearchRequest();

        public Builder Page(int page)
        {
            _request.Sorting.Page = page;
            return this;
        }

        public Builder Size(int size)
        {
            _request.Sorting.Size = size;
            return this;
        }

        public Builder SortBy(string sortBy)
        {
            _request.Sorting.SortBy = sortBy;
            return this;
        }

        public Builder Direction(SortDirection direction)
        {
            _request.Sorting.Direction = direction;
            return this;
        }

        public Builder AddFilter(ReservationFilter key, object? value, SearchOperation operation)
        {
            _request._filters.Add(ReservationFilterRequest.Of(key, value, operation));
            return this;
        }

        public Builder Filters(IEnumerable<ReservationFilterRequest> filters)
        {
            _request._filters.Clear();
            _request._filters.AddRange(filters);
            return this;
        }

        public ReservationSearchRequest Build()
        {
            var built = new ReservationSearchRequest { Sorting = _request.Sorting.Copy() };
            built._filters.AddRange(_request._filters);
            return built;
        }
    }
}
